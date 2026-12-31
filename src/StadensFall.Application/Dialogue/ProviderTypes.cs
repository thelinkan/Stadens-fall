namespace StadensFall.Application.Dialogue;

// Provider boundary (task 1.5, M00-W03; extended at task 3.1, M02-W01). Result and failure types shared by every provider operation.
// See docs/decisions/OD-07-provider-interface-direction.md. Requests and responses carry values only (R36.4).

/// <summary>Category of an expected provider failure. Expected failures are results, not exceptions.</summary>
public enum ProviderFailureKind
{
    /// <summary>The endpoint could not be reached or reported itself unavailable (including a missing model).</summary>
    Unavailable,
    /// <summary>The configured time limit elapsed before a response arrived.</summary>
    Timeout,
    /// <summary>The caller cancelled the operation.</summary>
    Cancelled,
    /// <summary>A response arrived but did not have the expected shape, or exceeded the response size limit.</summary>
    Malformed,
    /// <summary>The request or configuration was refused (for example a non-local endpoint or request target, a redirect, or an HTTP 4xx).</summary>
    Rejected,
}

/// <summary>Describes why a provider call failed. The message is a developer diagnostic, not player-facing text.</summary>
public sealed record ProviderFailure(ProviderFailureKind Kind, string Message);

/// <summary>Either a value or a <see cref="ProviderFailure"/>.</summary>
public sealed record ProviderResult<T>
{
    private ProviderResult(T? value, ProviderFailure? failure)
    {
        Value = value;
        Failure = failure;
    }

    public T? Value { get; }

    public ProviderFailure? Failure { get; }

    public bool IsSuccess => Failure is null;

    public static ProviderResult<T> Success(T value) => new(value, null);

    public static ProviderResult<T> Fail(ProviderFailureKind kind, string message) =>
        new(default, new ProviderFailure(kind, message));
}

/// <summary>
/// The local endpoint, model and configuration a provider runs with (design.md section 9 items 10 and 19). Swapping model or runtime changes this record and the provider
/// configuration only (R36.6). The configuration is a flat list of technical settings (for example the time and size limits) for diagnostics and save metadata.
/// </summary>
/// <param name="Endpoint">The approved local endpoint.</param>
/// <param name="ModelId">Model tag as known to the runtime.</param>
/// <param name="Runtime">Short runtime name, for example "ollama". Diagnostic only.</param>
/// <param name="Configuration">Technical settings as name and value text, or null when none are reported. Never contains conversation content.</param>
public sealed record ProviderInfo(
    Uri Endpoint,
    string ModelId,
    string Runtime = "unspecified",
    IReadOnlyDictionary<string, string>? Configuration = null);
