using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using StadensFall.Application.Dialogue;

namespace StadensFall.Dialogue;

// Initial runtime adapter (task 3.1 [M02-W01], OD-07). Ollama is a candidate runtime only: the model and runtime choice stays open until M02-GATE, and the adapter is
// replaceable behind IDialogueProvider. PROVISIONAL MAPPING: interpret and realise are mapped onto Ollama's /api/generate (stream=false) as a plain pass-through
// (the request text is the prompt, the optional context is the system text, the model output is returned unparsed). Prompts, structured output and any
// parsing are defined by tasks 3.5 (interpretation) and 3.10 (realisation and validation). Nothing here interprets or validates dialogue content.

/// <summary>Configuration for <see cref="OllamaDialogueProvider"/>. Technical settings only, not gameplay.</summary>
/// <param name="Endpoint">Base URL, for example http://localhost:11434. Must pass <see cref="LocalEndpointPolicy"/>.</param>
/// <param name="ModelId">Model tag as known to the runtime.</param>
/// <param name="Timeout">Upper bound for one call, from sending the request to the last byte of the response. See <see cref="DefaultTimeout"/>.</param>
/// <param name="MaxResponseBytes">Upper bound for the response body. See <see cref="DefaultMaxResponseBytes"/>.</param>
/// <param name="Sampling">Optional sampling settings passed through to the runtime. Null (the default) sends none, so the runtime and model defaults apply.</param>
public sealed record OllamaOptions(string Endpoint, string ModelId, TimeSpan Timeout, long MaxResponseBytes = OllamaOptions.DefaultMaxResponseBytes, SamplingOptions? Sampling = null)
{
    /// <summary>
    /// 1 MiB. A non-streaming /api/generate answer holds the generated text (a few KiB at most for an interview answer) and the "context" array of token ids,
    /// which is about 8 bytes per token of context window (a 32k window is roughly 250 KiB). 1 MiB leaves about four times that headroom and still stops a
    /// misbehaving local endpoint long before memory is a concern.
    /// </summary>
    public const long DefaultMaxResponseBytes = 1024 * 1024;

    /// <summary>
    /// 120 s. A ceiling for one call, not a latency target. It covers a first call that loads the model on a CPU-only machine (the spike measured 4.5 s for a 0.5B model,
    /// larger models take much longer). The player-facing deadline comes from the job queue (task 3.12) and the latency targets from OD-08 at M02-GATE.
    /// </summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(120);
}

/// <summary>
/// Sampling settings that are passed to the runtime in the request <c>options</c>. Technical settings only (no gameplay data), and every member is unset by default: nothing is
/// sent unless it is configured. A seed makes a run repeatable only to the extent that the runtime and hardware are, and the same seed does not guarantee identical output.
/// </summary>
/// <param name="Temperature">0 to 2.</param>
/// <param name="TopP">Greater than 0 and at most 1.</param>
/// <param name="TopK">At least 1.</param>
/// <param name="Seed">Any integer. A request may carry its own seed (<see cref="RealiseRequest.Seed"/>), which wins.</param>
public sealed record SamplingOptions(double? Temperature = null, double? TopP = null, int? TopK = null, int? Seed = null)
{
    /// <summary>The reason the settings are invalid, or null.</summary>
    public string? Validate() =>
        Temperature is { } t && (double.IsNaN(t) || t < 0 || t > 2) ? "Temperature must be from 0 to 2."
        : TopP is { } p && (double.IsNaN(p) || p <= 0 || p > 1) ? "Top-p must be greater than 0 and at most 1."
        : TopK is < 1 ? "Top-k must be at least 1."
        : null;
}

public sealed class OllamaDialogueProvider : IDialogueProvider, IDisposable
{
    private readonly HttpClient _http;
    private readonly SamplingOptions? _sampling;
    private readonly Uri _generateUri;
    private readonly TimeSpan _timeout;
    private readonly long _maxResponseBytes;

    private OllamaDialogueProvider(HttpMessageHandler transport, Uri endpoint, OllamaOptions options)
    {
        // The provider always wraps the transport in its own guard, so the allow-list check cannot be skipped by whatever transport is underneath.
        _http = new HttpClient(new LocalOnlyGuardHandler(transport, endpoint), disposeHandler: true) { Timeout = Timeout.InfiniteTimeSpan };
        _timeout = options.Timeout;
        _maxResponseBytes = options.MaxResponseBytes;
        _generateUri = new Uri(endpoint, "/api/generate");
        _sampling = options.Sampling;
        var configuration = new Dictionary<string, string>
        {
            ["timeoutSeconds"] = options.Timeout.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture),
            ["maxResponseBytes"] = options.MaxResponseBytes.ToString(CultureInfo.InvariantCulture),
            ["transport"] = "loopback-only",
            ["redirects"] = "never",
        };

        // Only configured sampling settings are reported, so an unset one is visibly "runtime default".
        if (options.Sampling is { } sampling)
        {
            if (sampling.Temperature is { } temperature)
            {
                configuration["temperature"] = temperature.ToString("0.###", CultureInfo.InvariantCulture);
            }

            if (sampling.TopP is { } topP)
            {
                configuration["topP"] = topP.ToString("0.###", CultureInfo.InvariantCulture);
            }

            if (sampling.TopK is { } topK)
            {
                configuration["topK"] = topK.ToString(CultureInfo.InvariantCulture);
            }

            if (sampling.Seed is { } seed)
            {
                configuration["seed"] = seed.ToString(CultureInfo.InvariantCulture);
            }
        }

        Info = new ProviderInfo(endpoint, options.ModelId, "ollama", configuration);
    }

    public ProviderInfo Info { get; }

    /// <summary>
    /// The startup check and factory. Validates the options and that the endpoint is an approved local endpoint (allow-list first, before anything touches the
    /// network), then builds the provider's own handler chain. The public API accepts no <see cref="HttpClient"/> and no <see cref="HttpMessageHandler"/>, so no caller
    /// can substitute a transport that bypasses the local-only checks (M01 post-gate review).
    /// </summary>
    public static ProviderResult<OllamaDialogueProvider> Create(OllamaOptions options) =>
        Create(options, LocalOnlyTransport.CreateTransport());

    /// <summary>
    /// Test seam (visible to the test assembly only). The given transport is still wrapped in <see cref="LocalOnlyGuardHandler"/> and subject to the same
    /// options validation, so it cannot bypass the request-level check. The connect-level check is part of the default transport and is tested directly.
    /// </summary>
    internal static ProviderResult<OllamaDialogueProvider> Create(OllamaOptions options, HttpMessageHandler transport)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(transport);

        var endpoint = LocalEndpointPolicy.Validate(options.Endpoint);
        if (!endpoint.IsSuccess)
        {
            transport.Dispose();
            return ProviderResult<OllamaDialogueProvider>.Fail(endpoint.Failure!.Kind, endpoint.Failure.Message);
        }

        var invalid =
            string.IsNullOrWhiteSpace(options.ModelId) ? "Model id is required."
            : options.Timeout <= TimeSpan.Zero ? "Timeout must be positive."
            : options.MaxResponseBytes <= 0 ? "Maximum response size must be positive."
            : options.Sampling?.Validate();
        if (invalid is not null)
        {
            transport.Dispose();
            return ProviderResult<OllamaDialogueProvider>.Fail(ProviderFailureKind.Rejected, invalid);
        }

        return ProviderResult<OllamaDialogueProvider>.Success(new OllamaDialogueProvider(transport, endpoint.Value!, options));
    }

    public void Dispose() => _http.Dispose();

    public async Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var output = await GenerateTextAsync(request.PlayerText, request.Context, request.MaxTokens, request.Seed, cancellationToken).ConfigureAwait(false);
        return output.IsSuccess
            ? ProviderResult<InterpretedQuestion>.Success(new InterpretedQuestion(output.Value!))
            : ProviderResult<InterpretedQuestion>.Fail(output.Failure!.Kind, output.Failure.Message);
    }

    public async Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var output = await GenerateTextAsync(request.Meaning, request.Context, request.MaxTokens, request.Seed, cancellationToken).ConfigureAwait(false);
        return output.IsSuccess
            ? ProviderResult<RealisedText>.Success(new RealisedText(output.Value!))
            : ProviderResult<RealisedText>.Fail(output.Failure!.Kind, output.Failure.Message);
    }

    private async Task<ProviderResult<string>> GenerateTextAsync(string prompt, string? system, int? maxTokens, int? requestSeed, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Fail<string>(ProviderFailureKind.Cancelled, "Cancelled before the request was sent.");
        }

        if (string.IsNullOrWhiteSpace(prompt))
        {
            return Fail<string>(ProviderFailureKind.Rejected, "The request text is empty.");
        }

        if (maxTokens is <= 0)
        {
            return Fail<string>(ProviderFailureKind.Rejected, "MaxTokens must be positive when given.");
        }

        var body = new WireRequest
        {
            Model = Info.ModelId,
            Prompt = prompt,
            System = system,
            Stream = false,
            Options = BuildWireOptions(maxTokens, requestSeed),
        };

        // One linked source covers connect, headers and the body read, so the time limit bounds the whole call.
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_timeout);

        try
        {
            using var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var message = new HttpRequestMessage(HttpMethod.Post, _generateUri) { Content = content };
            using var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var code = (int)response.StatusCode;
                if (code is >= 300 and < 400)
                {
                    return Fail<string>(ProviderFailureKind.Rejected, $"Runtime answered HTTP {code} (a redirect). Redirects are never followed.");
                }

                var kind = response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.TooManyRequests || code >= 500
                    ? ProviderFailureKind.Unavailable
                    : ProviderFailureKind.Rejected;
                return Fail<string>(kind, $"Runtime answered HTTP {code}.");
            }

            var bytes = await ReadBoundedAsync(response.Content, timeoutCts.Token).ConfigureAwait(false);
            return bytes.IsSuccess ? Parse(bytes.Value!) : Fail<string>(bytes.Failure!.Kind, bytes.Failure.Message);
        }
        catch (OperationCanceledException)
        {
            return cancellationToken.IsCancellationRequested
                ? Fail<string>(ProviderFailureKind.Cancelled, "Cancelled by the caller.")
                : Fail<string>(ProviderFailureKind.Timeout, $"No complete response within {_timeout.TotalSeconds:0.#} s.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or SocketException)
        {
            return NonLocalRequestException.IsCausedBy(ex)
                ? Fail<string>(ProviderFailureKind.Rejected, $"Refused, the target is not local: {ex.Message}")
                : Fail<string>(ProviderFailureKind.Unavailable, $"Local runtime unreachable: {ex.Message}");
        }
    }

    /// <summary>Reads at most the configured number of bytes. A declared or actual excess is a failure and the rest is never read.</summary>
    private async Task<ProviderResult<byte[]>> ReadBoundedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength is { } declared && declared > _maxResponseBytes)
        {
            return Fail<byte[]>(ProviderFailureKind.Malformed, $"Response declares {declared} bytes, more than the limit of {_maxResponseBytes}.");
        }

        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > _maxResponseBytes)
            {
                return Fail<byte[]>(ProviderFailureKind.Malformed, $"Response is larger than the limit of {_maxResponseBytes} bytes.");
            }

            buffer.Write(chunk, 0, read);
        }

        return ProviderResult<byte[]>.Success(buffer.ToArray());
    }

    private static ProviderResult<string> Parse(byte[] json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("response", out var text)
                && text.ValueKind == JsonValueKind.String)
            {
                return ProviderResult<string>.Success(text.GetString()!);
            }

            return Fail<string>(ProviderFailureKind.Malformed, "Response JSON has no string 'response' property.");
        }
        catch (JsonException ex)
        {
            return Fail<string>(ProviderFailureKind.Malformed, $"Response is not valid JSON: {ex.Message}");
        }
    }

    /// <summary>The runtime <c>options</c>: only values that were configured or requested. Null (no <c>options</c> member at all) when there are none.</summary>
    private WireOptions? BuildWireOptions(int? maxTokens, int? requestSeed)
    {
        var options = new WireOptions
        {
            NumPredict = maxTokens,
            Temperature = _sampling?.Temperature,
            TopP = _sampling?.TopP,
            TopK = _sampling?.TopK,
            Seed = requestSeed ?? _sampling?.Seed,
        };
        return options.NumPredict is null && options.Temperature is null && options.TopP is null && options.TopK is null && options.Seed is null ? null : options;
    }

    private static ProviderResult<T> Fail<T>(ProviderFailureKind kind, string message) => ProviderResult<T>.Fail(kind, message);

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
        [JsonPropertyName("num_predict"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? NumPredict { get; init; }
        [JsonPropertyName("temperature"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Temperature { get; init; }
        [JsonPropertyName("top_p"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? TopP { get; init; }
        [JsonPropertyName("top_k"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? TopK { get; init; }
        [JsonPropertyName("seed"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Seed { get; init; }
    }
}
