using System.Diagnostics;
using System.Net;
using StadensFall.Application.Dialogue;
using Xunit;

namespace StadensFall.Dialogue.Tests;

/// <summary>
/// Acceptance tests for the local-only transport (task 3.1, R36.2, R36.3, M01 post-gate review). The server is a real socket on the IPv4 loopback address. Non-local
/// targets are reserved, non-routable names and addresses (TEST-NET-1 192.0.2.0/24, the IPv6 documentation range 2001:db8::/32 and the .invalid top-level domain),
/// and every one of them is refused before a socket is created, so no test sends a packet off the machine and none performs a DNS lookup.
/// </summary>
public class LocalOnlyTransportTests
{
    private const string NonLocalUrl = "http://192.0.2.1:9/api/generate";

    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(20);

    private static OllamaDialogueProvider Provider(string endpoint, TimeSpan? timeout = null, long? maxBytes = null) =>
        OllamaDialogueProvider.Create(
            new OllamaOptions(endpoint, "test-model", timeout ?? Generous, maxBytes ?? OllamaOptions.DefaultMaxResponseBytes)).Value!;

    private static readonly InterpretRequest Hello = new("Hej");

    // ----- Redirects -----

    [Fact]
    public async Task A_redirect_to_a_non_local_host_is_not_followed()
    {
        using var server = new LoopbackTestServer(LoopbackTestServer.Respond("302 Found", $"Location: {NonLocalUrl}\r\n", string.Empty));
        using var provider = Provider(server.BaseUrl);

        var watch = Stopwatch.StartNew();
        var result = await provider.InterpretAsync(Hello, CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Rejected, result.Failure!.Kind);
        Assert.Contains("redirect", result.Failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, server.Requests);
        Assert.True(watch.Elapsed < Generous, "The call must end at the first answer. Following the redirect would have tried to connect to a non-routable address.");
    }

    [Fact]
    public async Task A_redirect_to_another_local_endpoint_is_not_followed_either()
    {
        using var target = new LoopbackTestServer(LoopbackTestServer.Respond("200 OK", string.Empty, """{"response":"must not be read"}"""));
        using var server = new LoopbackTestServer(LoopbackTestServer.Respond("307 Temporary Redirect", $"Location: {target.BaseUrl}/api/generate\r\n", string.Empty));
        using var provider = Provider(server.BaseUrl);

        var result = await provider.RealiseAsync(new RealiseRequest("M"), CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Rejected, result.Failure!.Kind);
        Assert.Equal(1, server.Requests);
        Assert.Equal(0, target.Requests);
    }

    // ----- Injected clients and handlers -----

    [Fact]
    public void The_public_API_accepts_no_HttpClient_and_no_HttpMessageHandler()
    {
        var blocked = new[] { typeof(HttpClient), typeof(HttpMessageHandler), typeof(DelegatingHandler), typeof(SocketsHttpHandler) };
        var offenders = typeof(OllamaDialogueProvider).Assembly.GetExportedTypes()
            .SelectMany(t => t.GetConstructors().Cast<System.Reflection.MethodBase>().Concat(t.GetMethods()))
            .Where(m => m.GetParameters().Any(p => blocked.Any(b => b.IsAssignableFrom(p.ParameterType))))
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}")
            .ToArray();

        Assert.Empty(offenders);
    }

    [Theory]
    [InlineData("http://192.0.2.1:11434")]
    [InlineData("http://example.invalid:11434")]
    [InlineData("http://[2001:db8::1]:11434")]
    public void A_transport_cannot_be_combined_with_a_non_local_endpoint(string endpoint)
    {
        var inner = new CountingHandler();
        var result = OllamaDialogueProvider.Create(new OllamaOptions(endpoint, "m", TimeSpan.FromSeconds(1)), inner);

        Assert.Equal(ProviderFailureKind.Rejected, result.Failure!.Kind);
        Assert.Equal(0, inner.Calls);
    }

    [Theory]
    [InlineData("http://192.0.2.1:9/")]
    [InlineData("http://example.invalid:9/")]
    [InlineData("http://[2001:db8::1]:9/")]
    [InlineData("http://127.0.0.1:12345/")]
    [InlineData("http://127.0.0.2:11434/")]
    [InlineData("https://127.0.0.1:11434/")]
    public async Task The_guard_refuses_any_target_but_the_configured_origin_before_the_transport_is_reached(string target)
    {
        var inner = new CountingHandler();
        using var client = new HttpClient(new LocalOnlyGuardHandler(inner, new Uri("http://127.0.0.1:11434")));

        var ex = await Assert.ThrowsAnyAsync<HttpRequestException>(() => client.GetAsync(target, TestContext.Current.CancellationToken));

        Assert.True(NonLocalRequestException.IsCausedBy(ex));
        Assert.Equal(0, inner.Calls);
    }

    [Fact]
    public async Task The_guard_lets_the_configured_origin_through()
    {
        var inner = new CountingHandler();
        using var client = new HttpClient(new LocalOnlyGuardHandler(inner, new Uri("http://127.0.0.1:11434")));

        using var response = await client.GetAsync("http://127.0.0.1:11434/api/generate", TestContext.Current.CancellationToken);

        Assert.Equal(1, inner.Calls);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ----- Connect level: the transport itself never connects to a non-local address -----

    [Theory]
    [InlineData("http://192.0.2.1:9/")]
    [InlineData("http://example.invalid:9/")]
    [InlineData("http://[2001:db8::1]:9/")]
    public async Task The_default_transport_refuses_a_non_local_target_before_any_socket_or_name_lookup(string target)
    {
        using var transport = LocalOnlyTransport.CreateTransport();
        using var client = new HttpClient(transport);
        using var limit = new CancellationTokenSource(Generous);
        var watch = Stopwatch.StartNew();

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(target, limit.Token));

        Assert.True(NonLocalRequestException.IsCausedBy(ex), ex.ToString());
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), "A refusal is immediate. A connection attempt to a non-routable address would take until the connect timeout.");
    }

    [Fact]
    public void Loopback_resolution_never_uses_name_lookup_and_accepts_loopback_forms_only()
    {
        Assert.Equal([IPAddress.Loopback, IPAddress.IPv6Loopback], LocalOnlyTransport.ResolveLoopback("localhost"));
        Assert.Equal([IPAddress.Loopback, IPAddress.IPv6Loopback], LocalOnlyTransport.ResolveLoopback("LOCALHOST"));
        Assert.Equal([IPAddress.Parse("127.0.0.2")], LocalOnlyTransport.ResolveLoopback("127.0.0.2"));
        Assert.Equal([IPAddress.IPv6Loopback], LocalOnlyTransport.ResolveLoopback("[::1]"));
        Assert.Equal([IPAddress.IPv6Loopback], LocalOnlyTransport.ResolveLoopback("::1"));
        foreach (var host in new[] { "192.0.2.1", "10.0.0.1", "2001:db8::1", "example.invalid", "localhost.example.invalid", "127.0.0.1.example.invalid" })
        {
            Assert.Throws<NonLocalRequestException>(() => LocalOnlyTransport.ResolveLoopback(host));
        }
    }

    [Fact]
    public void The_default_transport_never_follows_redirects_uses_no_proxy_and_has_a_header_limit()
    {
        using var transport = LocalOnlyTransport.CreateTransport();

        Assert.False(transport.AllowAutoRedirect);
        Assert.False(transport.UseProxy);
        Assert.False(transport.UseCookies);
        Assert.Equal(DecompressionMethods.None, transport.AutomaticDecompression);
        Assert.Equal(LocalOnlyTransport.MaxResponseHeadersKiB, transport.MaxResponseHeadersLength);
        Assert.NotNull(transport.ConnectCallback);
    }

    // ----- Size limit -----

    [Fact]
    public async Task A_declared_oversize_response_is_refused_without_reading_the_body()
    {
        using var server = new LoopbackTestServer(async (s, stream, ct) =>
        {
            await s.WriteAsync(stream, LoopbackTestServer.Ascii("HTTP/1.1 200 OK\r\nContent-Length: 104857600\r\nConnection: close\r\n\r\n"), ct);
            await Task.Delay(Timeout.Infinite, ct);
        });
        using var provider = Provider(server.BaseUrl, maxBytes: 1024);

        var result = await provider.InterpretAsync(Hello, CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Malformed, result.Failure!.Kind);
        Assert.Contains("limit", result.Failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_undeclared_endless_response_is_cut_off_at_the_limit()
    {
        const int ChunkSize = 64 * 1024;
        var chunk = LoopbackTestServer.Ascii($"{ChunkSize:x}\r\n" + new string('a', ChunkSize) + "\r\n");
        using var server = new LoopbackTestServer(async (s, stream, ct) =>
        {
            await s.WriteAsync(stream, LoopbackTestServer.Ascii("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n"), ct);
            for (var i = 0; i < 1024; i++)
            {
                await s.WriteAsync(stream, chunk, ct);
            }
        });
        using var provider = Provider(server.BaseUrl, maxBytes: 100 * 1024);
        var watch = Stopwatch.StartNew();

        var result = await provider.RealiseAsync(new RealiseRequest("M"), CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Malformed, result.Failure!.Kind);
        Assert.True(watch.Elapsed < Generous);
    }

    // ----- Time limit and cancellation -----

    [Fact]
    public async Task A_response_that_never_starts_ends_at_the_time_limit()
    {
        using var server = new LoopbackTestServer((_, _, ct) => Task.Delay(Timeout.Infinite, ct));
        using var provider = Provider(server.BaseUrl, TimeSpan.FromMilliseconds(300));
        var watch = Stopwatch.StartNew();

        var result = await provider.InterpretAsync(Hello, CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Timeout, result.Failure!.Kind);
        Assert.True(watch.Elapsed < Generous);
    }

    [Fact]
    public async Task A_response_that_stalls_in_the_body_ends_at_the_time_limit()
    {
        using var server = new LoopbackTestServer(async (s, stream, ct) =>
        {
            await s.WriteAsync(stream, LoopbackTestServer.Ascii("HTTP/1.1 200 OK\r\nContent-Length: 1000\r\nConnection: close\r\n\r\n{\"response\":"), ct);
            await Task.Delay(Timeout.Infinite, ct);
        });
        using var provider = Provider(server.BaseUrl, TimeSpan.FromMilliseconds(300));

        var result = await provider.InterpretAsync(Hello, CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Timeout, result.Failure!.Kind);
    }

    [Fact]
    public async Task Caller_cancellation_ends_a_pending_call_as_Cancelled()
    {
        using var server = new LoopbackTestServer((_, _, ct) => Task.Delay(Timeout.Infinite, ct));
        using var provider = Provider(server.BaseUrl);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        var watch = Stopwatch.StartNew();

        var result = await provider.InterpretAsync(Hello, cts.Token);

        Assert.Equal(ProviderFailureKind.Cancelled, result.Failure!.Kind);
        Assert.True(watch.Elapsed < Generous);
    }

    // ----- Responses over the real transport -----

    [Fact]
    public async Task A_malformed_body_over_the_real_transport_is_Malformed_and_a_valid_one_succeeds()
    {
        using var bad = new LoopbackTestServer(LoopbackTestServer.Respond("200 OK", string.Empty, "this is not json"));
        using var good = new LoopbackTestServer(LoopbackTestServer.Respond("200 OK", string.Empty, """{"response":"Jag var hemma.","done":true}"""));
        using var badProvider = Provider(bad.BaseUrl);
        using var goodProvider = Provider(good.BaseUrl);

        var malformed = await badProvider.InterpretAsync(Hello, CancellationToken.None);
        var ok = await goodProvider.RealiseAsync(new RealiseRequest("M"), CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Malformed, malformed.Failure!.Kind);
        Assert.Equal("Jag var hemma.", ok.Value!.Text);
    }

    [Fact]
    public async Task The_name_localhost_connects_over_loopback()
    {
        using var server = new LoopbackTestServer(LoopbackTestServer.Respond("200 OK", string.Empty, """{"response":"ok"}"""));
        using var provider = Provider($"http://localhost:{server.Port}");

        var result = await provider.InterpretAsync(Hello, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Failure?.Message);
        Assert.Equal(1, server.Requests);
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
