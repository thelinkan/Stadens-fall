using System.Net;
using System.Net.Sockets;
using System.Text;

namespace StadensFall.Dialogue.Tests;

/// <summary>
/// A minimal HTTP/1.1 test server on the IPv4 loopback address, built on <see cref="TcpListener"/> (no package, no administrator rights, no fixed port).
/// It reads one request per connection and hands the open stream to a scripted behaviour, so a test can send a redirect, an oversize or a stalled response with exact
/// control over the bytes. It never makes an outbound connection.
/// </summary>
internal sealed class LoopbackTestServer : IDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stop = new();
    private readonly Func<LoopbackTestServer, Stream, CancellationToken, Task> _behaviour;
    private readonly Task _loop;
    private int _requests;
    private long _bytesWritten;

    public LoopbackTestServer(Func<LoopbackTestServer, Stream, CancellationToken, Task> behaviour)
    {
        _behaviour = behaviour;
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _loop = Task.Run(AcceptLoopAsync);
    }

    public int Port { get; }

    /// <summary>For example http://127.0.0.1:50000 .</summary>
    public string BaseUrl => $"http://127.0.0.1:{Port}";

    /// <summary>Number of complete requests received.</summary>
    public int Requests => Volatile.Read(ref _requests);

    /// <summary>Bytes the behaviour wrote through <see cref="WriteAsync"/>.</summary>
    public long BytesWritten => Interlocked.Read(ref _bytesWritten);

    public Task WriteAsync(Stream stream, byte[] bytes, CancellationToken ct)
    {
        Interlocked.Add(ref _bytesWritten, bytes.Length);
        return stream.WriteAsync(bytes, ct).AsTask();
    }

    public static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    /// <summary>A complete response with a body. <paramref name="headers"/> is zero or more lines, each ending in CRLF.</summary>
    public static Func<LoopbackTestServer, Stream, CancellationToken, Task> Respond(string status, string headers, string body) =>
        (server, stream, ct) =>
        {
            var payload = Encoding.UTF8.GetBytes(body);
            var head = $"HTTP/1.1 {status}\r\n{headers}Content-Length: {payload.Length}\r\nConnection: close\r\n\r\n";
            return server.WriteAsync(stream, [.. Ascii(head), .. payload], ct);
        };

    private async Task AcceptLoopAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token).ConfigureAwait(false);
                _ = Task.Run(() => ServeAsync(client));
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
        {
            // Stopped.
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                if (!await ReadRequestAsync(stream, _stop.Token).ConfigureAwait(false))
                {
                    return;
                }

                Interlocked.Increment(ref _requests);
                await _behaviour(this, stream, _stop.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or SocketException or ObjectDisposedException)
            {
                // The client went away, which is the expected end of an oversize or cancelled exchange.
            }
        }
    }

    /// <summary>Reads the request head and the declared body. Returns false when the client closed first.</summary>
    private static async Task<bool> ReadRequestAsync(NetworkStream stream, CancellationToken ct)
    {
        var buffer = new byte[16384];
        var length = 0;
        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length), ct).ConfigureAwait(false);
            if (read == 0)
            {
                return false;
            }

            length += read;
            var text = Encoding.ASCII.GetString(buffer, 0, length);
            var end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (end < 0)
            {
                continue;
            }

            var remaining = 0;
            foreach (var line in text[..end].Split("\r\n"))
            {
                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                {
                    remaining = int.Parse(line["Content-Length:".Length..].Trim(), System.Globalization.CultureInfo.InvariantCulture) - (length - (end + 4));
                }
            }

            while (remaining > 0)
            {
                var read2 = await stream.ReadAsync(buffer, ct).ConfigureAwait(false);
                if (read2 == 0)
                {
                    return false;
                }

                remaining -= read2;
            }

            return true;
        }

        return false;
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        try
        {
            _loop.Wait(TimeSpan.FromSeconds(5));
        }
        catch (AggregateException)
        {
            // Already stopped.
        }

        _stop.Dispose();
    }
}
