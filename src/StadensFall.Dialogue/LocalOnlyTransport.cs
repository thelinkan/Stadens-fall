using System.Net;
using System.Net.Sockets;
using StadensFall.Application.Dialogue;

namespace StadensFall.Dialogue;

// Transport-level local-only enforcement (task 3.1, R36.2, R36.3; M01 post-gate review integration risk).
//
// Two independent layers, both owned by the provider and neither reachable from outside the assembly:
//   1. LocalOnlyGuardHandler (outermost): every request URI must be the configured origin and pass LocalEndpointPolicy before anything is sent.
//   2. The transport (SocketsHttpHandler): redirects are never followed, no proxy, and the connect callback resolves nothing but literal loopback
//      addresses and the name "localhost" (mapped to the loopback addresses without a DNS query), so no socket is ever opened to a non-local address.
// The public API accepts no HttpClient and no HttpMessageHandler, so a caller cannot replace either layer.

/// <summary>Raised when a request or connection would leave the local machine. A rejection, never a connection attempt.</summary>
internal sealed class NonLocalRequestException(string message) : HttpRequestException(message)
{
    /// <summary>True when the exception, or any exception wrapped by it, is a <see cref="NonLocalRequestException"/>.</summary>
    internal static bool IsCausedBy(Exception? exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
        {
            if (e is NonLocalRequestException)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Outermost handler. Checks the target of every request against the configured origin and the allow-list before the request reaches the transport.</summary>
internal sealed class LocalOnlyGuardHandler : DelegatingHandler
{
    private readonly Uri _origin;

    public LocalOnlyGuardHandler(HttpMessageHandler inner, Uri origin)
        : base(inner)
    {
        _origin = origin;
    }

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Check(request.RequestUri);
        return base.Send(request, cancellationToken);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Check(request.RequestUri);
        return base.SendAsync(request, cancellationToken);
    }

    private void Check(Uri? target)
    {
        if (target is null || !target.IsAbsoluteUri)
        {
            throw new NonLocalRequestException("The request has no absolute target.");
        }

        var allowed = LocalEndpointPolicy.Validate(target.AbsoluteUri);
        if (!allowed.IsSuccess)
        {
            throw new NonLocalRequestException(allowed.Failure!.Message);
        }

        if (!string.Equals(target.Scheme, _origin.Scheme, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(target.Host, _origin.Host, StringComparison.OrdinalIgnoreCase)
            || target.Port != _origin.Port)
        {
            throw new NonLocalRequestException("The request target is not the configured endpoint.");
        }
    }
}

/// <summary>Builds the provider's own transport.</summary>
internal static class LocalOnlyTransport
{
    /// <summary>Upper bound for establishing a connection. A loopback connection that takes longer is not a healthy runtime.</summary>
    internal static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Response header size limit in KiB. Ollama sends a few hundred bytes of headers.</summary>
    internal const int MaxResponseHeadersKiB = 16;

    /// <summary>
    /// A <see cref="SocketsHttpHandler"/> that never follows a redirect, never uses a proxy or cookies, never decompresses (so the size limit applies to the bytes
    /// that are read), and connects to loopback addresses only.
    /// </summary>
    internal static SocketsHttpHandler CreateTransport() =>
        new()
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = ConnectTimeout,
            MaxResponseHeadersLength = MaxResponseHeadersKiB,
            ConnectCallback = ConnectToLoopbackAsync,
        };

    /// <summary>
    /// Resolves the connect target without any name resolution: a literal IP address must be a loopback address, the name "localhost" means both loopback
    /// addresses, and any other name or address is refused before a socket exists.
    /// </summary>
    internal static IReadOnlyList<IPAddress> ResolveLoopback(string host)
    {
        var literal = host.TrimStart('[').TrimEnd(']');
        if (IPAddress.TryParse(literal, out var ip))
        {
            if (IPAddress.IsLoopback(ip))
            {
                return [ip];
            }
        }
        else if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return [IPAddress.Loopback, IPAddress.IPv6Loopback];
        }

        throw new NonLocalRequestException($"Host '{host}' is not a loopback address. No connection was attempted.");
    }

    private static async ValueTask<Stream> ConnectToLoopbackAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var addresses = ResolveLoopback(context.DnsEndPoint.Host);
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses.ToArray(), context.DnsEndPoint.Port, cancellationToken).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
