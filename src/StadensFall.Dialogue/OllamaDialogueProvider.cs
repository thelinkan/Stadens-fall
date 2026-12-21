using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using StadensFall.Application.Dialogue;

namespace StadensFall.Dialogue;

// SPIKE (task 1.5, M00-W03, OD-07 direction). Connectivity adapter for Ollama's /api/generate (stream=false).
// Ollama is a candidate runtime only. The model choice stays open until M02.

/// <summary>Configuration for <see cref="OllamaDialogueProvider"/>.</summary>
/// <param name="Endpoint">Base URL, for example http://localhost:11434. Must pass <see cref="LocalEndpointPolicy"/>.</param>
/// <param name="ModelId">Model tag as known to the runtime.</param>
/// <param name="Timeout">Upper bound for one call.</param>
public sealed record OllamaOptions(string Endpoint, string ModelId, TimeSpan Timeout);

public sealed class OllamaDialogueProvider : IDialogueProvider
{
    private readonly HttpClient _http;
    private readonly Uri _generateUri;
    private readonly TimeSpan _timeout;

    private OllamaDialogueProvider(HttpClient http, Uri endpoint, string modelId, TimeSpan timeout)
    {
        _http = http;
        _timeout = timeout;
        _generateUri = new Uri(endpoint, "/api/generate");
        Info = new ProviderInfo(endpoint, modelId);
    }

    public ProviderInfo Info { get; }

    /// <summary>
    /// Validates the options (allow-list first, before anything touches the network) and creates the provider.
    /// When <paramref name="http"/> is null, a client that connects to loopback addresses only is created.
    /// </summary>
    public static ProviderResult<OllamaDialogueProvider> Create(OllamaOptions options, HttpClient? http = null)
    {
        var endpoint = LocalEndpointPolicy.Validate(options.Endpoint);
        if (!endpoint.IsSuccess)
        {
            return ProviderResult<OllamaDialogueProvider>.Fail(endpoint.Failure!.Kind, endpoint.Failure.Message);
        }

        if (string.IsNullOrWhiteSpace(options.ModelId))
        {
            return ProviderResult<OllamaDialogueProvider>.Fail(ProviderFailureKind.Rejected, "Model id is required.");
        }

        if (options.Timeout <= TimeSpan.Zero)
        {
            return ProviderResult<OllamaDialogueProvider>.Fail(ProviderFailureKind.Rejected, "Timeout must be positive.");
        }

        return ProviderResult<OllamaDialogueProvider>.Success(
            new OllamaDialogueProvider(http ?? CreateLoopbackOnlyClient(), endpoint.Value!, options.ModelId, options.Timeout));
    }

    /// <summary>
    /// Creates an HttpClient whose sockets connect only to loopback addresses. A name such as "localhost" is resolved
    /// through the system resolver, and any non-loopback result is discarded, so a hosts-file entry cannot redirect it.
    /// The per-call timeout is applied by the provider, so the client timeout is infinite.
    /// </summary>
    public static HttpClient CreateLoopbackOnlyClient()
    {
        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            ConnectCallback = async (context, ct) =>
            {
                var host = context.DnsEndPoint.Host;
                var candidates = IPAddress.TryParse(host.TrimStart('[').TrimEnd(']'), out var literal)
                    ? [literal]
                    : await Dns.GetHostAddressesAsync(host, ct).ConfigureAwait(false);
                var loopback = candidates.Where(IPAddress.IsLoopback).ToArray();
                if (loopback.Length == 0)
                {
                    throw new HttpRequestException($"Host '{host}' did not resolve to a loopback address.");
                }

                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(loopback, context.DnsEndPoint.Port, ct).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        };
        return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    }

    public async Task<ProviderResult<GenerateResponse>> GenerateAsync(
        GenerateRequest request, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Fail(ProviderFailureKind.Cancelled, "Cancelled before the request was sent.");
        }

        var body = new WireRequest
        {
            Model = Info.ModelId,
            Prompt = request.Prompt,
            System = request.System,
            Stream = false,
            Options = request.MaxTokens is { } n ? new WireOptions { NumPredict = n } : null,
        };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_timeout);

        try
        {
            using var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var response = await _http.PostAsync(_generateUri, content, timeoutCts.Token).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var code = (int)response.StatusCode;
                var kind = response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.TooManyRequests || code >= 500
                    ? ProviderFailureKind.Unavailable
                    : ProviderFailureKind.Rejected;
                return Fail(kind, $"Runtime answered HTTP {code}.");
            }

            var json = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            return Parse(json);
        }
        catch (OperationCanceledException)
        {
            return cancellationToken.IsCancellationRequested
                ? Fail(ProviderFailureKind.Cancelled, "Cancelled by the caller.")
                : Fail(ProviderFailureKind.Timeout, $"No response within {_timeout.TotalSeconds:0.#} s.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or SocketException)
        {
            return Fail(ProviderFailureKind.Unavailable, $"Local runtime unreachable: {ex.Message}");
        }
    }

    private static ProviderResult<GenerateResponse> Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("response", out var text)
                && text.ValueKind == JsonValueKind.String)
            {
                return ProviderResult<GenerateResponse>.Success(new GenerateResponse(text.GetString()!));
            }

            return Fail(ProviderFailureKind.Malformed, "Response JSON has no string 'response' property.");
        }
        catch (JsonException ex)
        {
            return Fail(ProviderFailureKind.Malformed, $"Response is not valid JSON: {ex.Message}");
        }
    }

    private static ProviderResult<GenerateResponse> Fail(ProviderFailureKind kind, string message) =>
        ProviderResult<GenerateResponse>.Fail(kind, message);

    // Wire format. Contains only values taken from the request and configuration.
    private sealed class WireRequest
    {
        [JsonPropertyName("model")] public required string Model { get; init; }
        [JsonPropertyName("prompt")] public required string Prompt { get; init; }
        [JsonPropertyName("system"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? System { get; init; }
        [JsonPropertyName("stream")] public bool Stream { get; init; }
        [JsonPropertyName("options"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public WireOptions? Options { get; init; }
    }

    private sealed class WireOptions
    {
        [JsonPropertyName("num_predict")] public int NumPredict { get; init; }
    }
}
