namespace StadensFall.Application.Dialogue;

// Provider boundary (task 1.5, M00-W03, OD-07 direction). Initial shape of the dialogue provider contract, to be
// extended at task 3.1 (M02-W01) with interpret and realise operations, structured outputs and full ProviderInfo.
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
    /// <summary>A response arrived but did not have the expected shape.</summary>
    Malformed,
    /// <summary>The request or configuration was refused (for example a non-local endpoint, or an HTTP 4xx).</summary>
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

/// <summary>The local endpoint and model a provider is configured with.</summary>
public sealed record ProviderInfo(Uri Endpoint, string ModelId);
