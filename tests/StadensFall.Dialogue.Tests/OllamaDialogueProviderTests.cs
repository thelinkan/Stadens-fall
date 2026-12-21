using System.Net;
using System.Text;
using System.Text.Json;
using StadensFall.Application.Dialogue;
using Xunit;

namespace StadensFall.Dialogue.Tests;

/// <summary>Adapter behaviour against a fake HTTP handler. No network is used.</summary>
public class OllamaDialogueProviderTests
{
    private sealed class FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        public int Calls { get; private set; }

        public string? LastBody { get; private set; }

        public Uri? LastUri { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            LastUri = request.RequestUri;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return await respond(request, ct);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode code, string json) =>
        new(code) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static OllamaDialogueProvider Make(FakeHandler handler, TimeSpan? timeout = null) =>
        OllamaDialogueProvider.Create(
            new OllamaOptions("http://localhost:11434", "test-model", timeout ?? TimeSpan.FromSeconds(5)),
            new HttpClient(handler)).Value!;

    private static readonly GenerateRequest Hello = new("Hej");

    [Fact]
    public async Task Success_maps_response_text()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"Hej själv","done":true}""")));
        var result = await Make(handler).GenerateAsync(Hello, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Hej själv", result.Value!.Text);
        Assert.Equal("http://localhost:11434/api/generate", handler.LastUri!.ToString());
    }

    [Fact]
    public async Task Request_body_contains_only_passed_values()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"x"}""")));
        await Make(handler).GenerateAsync(new GenerateRequest("P", "S", 7), CancellationToken.None);

        using var doc = JsonDocument.Parse(handler.LastBody!);
        var names = doc.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray();
        Assert.Equal(["model", "options", "prompt", "stream", "system"], names);
        Assert.Equal("test-model", doc.RootElement.GetProperty("model").GetString());
        Assert.Equal("P", doc.RootElement.GetProperty("prompt").GetString());
        Assert.Equal("S", doc.RootElement.GetProperty("system").GetString());
        Assert.False(doc.RootElement.GetProperty("stream").GetBoolean());
        Assert.Equal(7, doc.RootElement.GetProperty("options").GetProperty("num_predict").GetInt32());
    }

    [Fact]
    public async Task Optional_values_are_omitted_when_absent()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"x"}""")));
        await Make(handler).GenerateAsync(Hello, CancellationToken.None);

        using var doc = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal(["model", "prompt", "stream"], doc.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray());
    }

    [Fact]
    public async Task Connection_failure_is_Unavailable()
    {
        var handler = new FakeHandler((_, _) => throw new HttpRequestException("Connection refused"));
        var result = await Make(handler).GenerateAsync(Hello, CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Unavailable, result.Failure!.Kind);
    }

    [Fact]
    public async Task Timeout_is_Timeout()
    {
        var handler = new FakeHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage();
        });
        var result = await Make(handler, TimeSpan.FromMilliseconds(50)).GenerateAsync(Hello, CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Timeout, result.Failure!.Kind);
    }

    [Fact]
    public async Task Caller_cancellation_is_Cancelled()
    {
        using var cts = new CancellationTokenSource();
        var handler = new FakeHandler(async (_, ct) =>
        {
            await cts.CancelAsync();
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage();
        });
        var result = await Make(handler).GenerateAsync(Hello, cts.Token);

        Assert.Equal(ProviderFailureKind.Cancelled, result.Failure!.Kind);
    }

    [Fact]
    public async Task Already_cancelled_token_sends_nothing()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"x"}""")));
        var result = await Make(handler).GenerateAsync(Hello, new CancellationToken(canceled: true));

        Assert.Equal(ProviderFailureKind.Cancelled, result.Failure!.Kind);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"response":42}""")]
    [InlineData("[]")]
    public async Task Bad_body_is_Malformed(string body)
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, body)));
        var result = await Make(handler).GenerateAsync(Hello, CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Malformed, result.Failure!.Kind);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, ProviderFailureKind.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, ProviderFailureKind.Unavailable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, ProviderFailureKind.Unavailable)]
    [InlineData(HttpStatusCode.TooManyRequests, ProviderFailureKind.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, ProviderFailureKind.Rejected)]
    [InlineData(HttpStatusCode.Unauthorized, ProviderFailureKind.Rejected)]
    public async Task Non_success_status_maps_to_failure(HttpStatusCode status, ProviderFailureKind expected)
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(status, """{"error":"x"}""")));
        var result = await Make(handler).GenerateAsync(Hello, CancellationToken.None);

        Assert.Equal(expected, result.Failure!.Kind);
    }

    [Fact]
    public void Non_local_endpoint_is_rejected_before_any_client_use()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, "{}")));
        var result = OllamaDialogueProvider.Create(
            new OllamaOptions("http://192.168.1.10:11434", "m", TimeSpan.FromSeconds(1)), new HttpClient(handler));

        Assert.Equal(ProviderFailureKind.Rejected, result.Failure!.Kind);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("", 5)]
    [InlineData("m", 0)]
    public void Invalid_model_or_timeout_is_rejected(string model, int seconds)
    {
        var result = OllamaDialogueProvider.Create(
            new OllamaOptions("http://localhost:11434", model, TimeSpan.FromSeconds(seconds)));

        Assert.Equal(ProviderFailureKind.Rejected, result.Failure!.Kind);
    }

    [Fact]
    public void Info_reports_endpoint_and_model()
    {
        var provider = Make(new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, "{}"))));

        Assert.Equal("test-model", provider.Info.ModelId);
        Assert.Equal("localhost", provider.Info.Endpoint.Host);
    }

    [Fact]
    public async Task Default_client_refuses_connection_when_nothing_listens_on_loopback()
    {
        // Real loopback socket, no outbound traffic: port 1 is almost certainly closed.
        var provider = OllamaDialogueProvider.Create(
            new OllamaOptions("http://127.0.0.1:1", "m", TimeSpan.FromSeconds(5))).Value!;
        var result = await provider.GenerateAsync(Hello, CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Unavailable, result.Failure!.Kind);
    }
}
