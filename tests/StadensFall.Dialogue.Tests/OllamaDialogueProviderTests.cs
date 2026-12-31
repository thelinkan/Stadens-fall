using System.Net;
using System.Text;
using System.Text.Json;
using StadensFall.Application.Dialogue;
using Xunit;

namespace StadensFall.Dialogue.Tests;

/// <summary>Adapter behaviour against a fake transport behind the provider's own guard. No network is used.</summary>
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

    private static OllamaDialogueProvider Make(FakeHandler handler, TimeSpan? timeout = null, long? maxBytes = null) =>
        OllamaDialogueProvider.Create(
            new OllamaOptions("http://localhost:11434", "test-model", timeout ?? TimeSpan.FromSeconds(5), maxBytes ?? OllamaOptions.DefaultMaxResponseBytes),
            handler).Value!;

    private static readonly InterpretRequest Hello = new("Hej");

    [Fact]
    public async Task Interpret_success_maps_the_model_output_unparsed()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"Hej själv","done":true}""")));
        var result = await Make(handler).InterpretAsync(Hello, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Hej själv", result.Value!.ModelOutput);
        Assert.Equal("http://localhost:11434/api/generate", handler.LastUri!.ToString());
    }

    [Fact]
    public async Task Realise_success_maps_the_model_output_to_wording()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"Jag var hemma."}""")));
        var result = await Make(handler).RealiseAsync(new RealiseRequest("Meaning"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Jag var hemma.", result.Value!.Text);
    }

    [Fact]
    public async Task Request_body_contains_only_passed_values_for_both_operations()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"x"}""")));
        var provider = Make(handler);

        await provider.InterpretAsync(new InterpretRequest("P", "S", 7), CancellationToken.None);
        AssertBody(handler.LastBody!);
        await provider.RealiseAsync(new RealiseRequest("P", "S", 7), CancellationToken.None);
        AssertBody(handler.LastBody!);

        static void AssertBody(string body)
        {
            using var doc = JsonDocument.Parse(body);
            var names = doc.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray();
            Assert.Equal(["model", "options", "prompt", "stream", "system"], names);
            Assert.Equal("test-model", doc.RootElement.GetProperty("model").GetString());
            Assert.Equal("P", doc.RootElement.GetProperty("prompt").GetString());
            Assert.Equal("S", doc.RootElement.GetProperty("system").GetString());
            Assert.False(doc.RootElement.GetProperty("stream").GetBoolean());
            Assert.Equal(7, doc.RootElement.GetProperty("options").GetProperty("num_predict").GetInt32());
        }
    }

    [Fact]
    public async Task Optional_values_are_omitted_when_absent()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"x"}""")));
        await Make(handler).InterpretAsync(Hello, CancellationToken.None);

        using var doc = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal(["model", "prompt", "stream"], doc.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray());
    }

    [Fact]
    public async Task No_options_member_is_sent_when_no_sampling_and_no_token_bound_is_configured()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"x"}""")));
        var provider = OllamaDialogueProvider.Create(new OllamaOptions("http://localhost:11434", "test-model", TimeSpan.FromSeconds(5), Sampling: new SamplingOptions()), handler).Value!;

        await provider.RealiseAsync(new RealiseRequest("M"), CancellationToken.None);

        Assert.DoesNotContain("options", handler.LastBody!, StringComparison.Ordinal);
        Assert.DoesNotContain("temperature", provider.Info.Configuration!.Keys);
        Assert.DoesNotContain("seed", provider.Info.Configuration!.Keys);
    }

    [Fact]
    public async Task Configured_sampling_options_are_passed_through_in_the_request_options_and_reported_in_the_configuration()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"x"}""")));
        var sampling = new SamplingOptions(Temperature: 0.4, TopP: 0.9, TopK: 40, Seed: 1234);
        var provider = OllamaDialogueProvider.Create(new OllamaOptions("http://localhost:11434", "test-model", TimeSpan.FromSeconds(5), Sampling: sampling), handler).Value!;

        await provider.RealiseAsync(new RealiseRequest("M", MaxTokens: 50), CancellationToken.None);

        using var doc = JsonDocument.Parse(handler.LastBody!);
        var options = doc.RootElement.GetProperty("options");
        Assert.Equal(["num_predict", "seed", "temperature", "top_k", "top_p"], options.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(0.4, options.GetProperty("temperature").GetDouble());
        Assert.Equal(0.9, options.GetProperty("top_p").GetDouble());
        Assert.Equal(40, options.GetProperty("top_k").GetInt32());
        Assert.Equal(1234, options.GetProperty("seed").GetInt32());
        Assert.Equal("0.4", provider.Info.Configuration!["temperature"]);
        Assert.Equal("1234", provider.Info.Configuration["seed"]);
    }

    [Fact]
    public async Task A_request_seed_wins_over_the_configured_seed_and_a_lone_seed_is_sent_without_other_options()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"x"}""")));
        var provider = OllamaDialogueProvider.Create(new OllamaOptions("http://localhost:11434", "test-model", TimeSpan.FromSeconds(5), Sampling: new SamplingOptions(Seed: 1)), handler).Value!;

        await provider.RealiseAsync(new RealiseRequest("M", Seed: 99), CancellationToken.None);
        using (var doc = JsonDocument.Parse(handler.LastBody!))
        {
            var options = doc.RootElement.GetProperty("options");
            Assert.Equal(["seed"], options.EnumerateObject().Select(p => p.Name).ToArray());
            Assert.Equal(99, options.GetProperty("seed").GetInt32());
        }

        await provider.InterpretAsync(new InterpretRequest("P"), CancellationToken.None);
        using var second = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal(1, second.RootElement.GetProperty("options").GetProperty("seed").GetInt32());
    }

    [Theory]
    [InlineData(-0.1, null, null)]
    [InlineData(2.5, null, null)]
    [InlineData(null, 0.0, null)]
    [InlineData(null, 1.5, null)]
    [InlineData(null, null, 0)]
    public void Invalid_sampling_options_are_rejected_at_creation(double? temperature, double? topP, int? topK)
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, "{}")));

        var result = OllamaDialogueProvider.Create(
            new OllamaOptions("http://localhost:11434", "m", TimeSpan.FromSeconds(1), Sampling: new SamplingOptions(temperature, topP, topK)),
            handler);

        Assert.Equal(ProviderFailureKind.Rejected, result.Failure!.Kind);
    }

    [Fact]
    public async Task Connection_failure_is_Unavailable()
    {
        var handler = new FakeHandler((_, _) => throw new HttpRequestException("Connection refused"));
        var result = await Make(handler).InterpretAsync(Hello, CancellationToken.None);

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
        var result = await Make(handler, TimeSpan.FromMilliseconds(50)).RealiseAsync(new RealiseRequest("M"), CancellationToken.None);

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
        var result = await Make(handler).InterpretAsync(Hello, cts.Token);

        Assert.Equal(ProviderFailureKind.Cancelled, result.Failure!.Kind);
    }

    [Fact]
    public async Task Already_cancelled_token_sends_nothing()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"x"}""")));
        var provider = Make(handler);
        var interpreted = await provider.InterpretAsync(Hello, new CancellationToken(canceled: true));
        var realised = await provider.RealiseAsync(new RealiseRequest("M"), new CancellationToken(canceled: true));

        Assert.Equal(ProviderFailureKind.Cancelled, interpreted.Failure!.Kind);
        Assert.Equal(ProviderFailureKind.Cancelled, realised.Failure!.Kind);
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
        var result = await Make(handler).InterpretAsync(Hello, CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Malformed, result.Failure!.Kind);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, ProviderFailureKind.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, ProviderFailureKind.Unavailable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, ProviderFailureKind.Unavailable)]
    [InlineData(HttpStatusCode.TooManyRequests, ProviderFailureKind.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, ProviderFailureKind.Rejected)]
    [InlineData(HttpStatusCode.Unauthorized, ProviderFailureKind.Rejected)]
    [InlineData(HttpStatusCode.Found, ProviderFailureKind.Rejected)]
    public async Task Non_success_status_maps_to_failure(HttpStatusCode status, ProviderFailureKind expected)
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(status, """{"error":"x"}""")));
        var result = await Make(handler).InterpretAsync(Hello, CancellationToken.None);

        Assert.Equal(expected, result.Failure!.Kind);
    }

    [Fact]
    public async Task A_body_over_the_limit_is_Malformed()
    {
        var big = $$"""{"response":"{{new string('x', 200)}}"}""";
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, big)));

        var result = await Make(handler, maxBytes: 100).RealiseAsync(new RealiseRequest("M"), CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Malformed, result.Failure!.Kind);
        Assert.Contains("limit", result.Failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Non_local_endpoint_is_rejected_before_any_transport_use()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, "{}")));
        var result = OllamaDialogueProvider.Create(new OllamaOptions("http://192.168.1.10:11434", "m", TimeSpan.FromSeconds(1)), handler);

        Assert.Equal(ProviderFailureKind.Rejected, result.Failure!.Kind);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("", 5, 1024)]
    [InlineData("m", 0, 1024)]
    [InlineData("m", 5, 0)]
    public void Invalid_model_timeout_or_size_limit_is_rejected(string model, int seconds, long maxBytes)
    {
        var result = OllamaDialogueProvider.Create(
            new OllamaOptions("http://localhost:11434", model, TimeSpan.FromSeconds(seconds), maxBytes));

        Assert.Equal(ProviderFailureKind.Rejected, result.Failure!.Kind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Blank_request_text_is_rejected_without_a_call(string text)
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, """{"response":"x"}""")));
        var result = await Make(handler).InterpretAsync(new InterpretRequest(text), CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Rejected, result.Failure!.Kind);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public void Info_reports_endpoint_model_runtime_and_limits()
    {
        var provider = Make(new FakeHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, "{}"))), TimeSpan.FromSeconds(30));

        Assert.Equal("test-model", provider.Info.ModelId);
        Assert.Equal("localhost", provider.Info.Endpoint.Host);
        Assert.Equal("ollama", provider.Info.Runtime);
        Assert.Equal("30", provider.Info.Configuration!["timeoutSeconds"]);
        Assert.Equal("1048576", provider.Info.Configuration["maxResponseBytes"]);
        Assert.Equal("never", provider.Info.Configuration["redirects"]);
    }

    [Fact]
    public async Task Default_transport_refuses_connection_when_nothing_listens_on_loopback()
    {
        // Real loopback socket, no outbound traffic: port 1 is almost certainly closed.
        using var provider = OllamaDialogueProvider.Create(new OllamaOptions("http://127.0.0.1:1", "m", TimeSpan.FromSeconds(5))).Value!;
        var result = await provider.InterpretAsync(Hello, CancellationToken.None);

        Assert.Equal(ProviderFailureKind.Unavailable, result.Failure!.Kind);
    }
}
