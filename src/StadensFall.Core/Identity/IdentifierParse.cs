using System.Diagnostics.CodeAnalysis;

namespace StadensFall.Core.Identity;

/// <summary>Why a string is not a valid identifier. The validator (task 2.9) maps these to diagnostic codes.</summary>
public enum IdentifierFailureReason
{
    Empty,
    TooLong,

    /// <summary>The text has the generated form <c>gen:...</c> where an authored identifier is required (SFC-REF-006).</summary>
    GeneratedIdentity,
    Whitespace,
    NonAscii,
    Uppercase,
    InvalidCharacter,
    MissingSeparator,
    MultipleSeparators,
    EmptyPart,
    PartTooLong,
    MisplacedHyphen,

    /// <summary>The text is not of the generated form <c>gen:&lt;career&gt;:&lt;counter&gt;</c>.</summary>
    NotGeneratedForm,
    InvalidHex,
    InvalidCounter,
}

/// <summary>A parse failure with a stable reason and a developer-facing English message.</summary>
public readonly record struct IdentifierFailure(IdentifierFailureReason Reason, string Message);

/// <summary>Outcome of parsing an identifier: either a value or a failure, never an exception.</summary>
public readonly struct IdentifierParse<T>
{
    private readonly T? _value;
    private readonly IdentifierFailure _failure;

    private IdentifierParse(T? value, IdentifierFailure failure, bool success)
    {
        _value = value;
        _failure = failure;
        IsSuccess = success;
    }

    public bool IsSuccess { get; }

    /// <summary>The parsed value. Throws when the parse failed.</summary>
    public T Value => IsSuccess ? _value! : throw new InvalidOperationException("Parse failed: " + _failure.Message);

    /// <summary>The failure. Throws when the parse succeeded.</summary>
    public IdentifierFailure Failure => !IsSuccess ? _failure : throw new InvalidOperationException("Parse succeeded.");

    public bool TryGetValue([NotNullWhen(true)] out T? value)
    {
        value = IsSuccess ? _value : default;
        return IsSuccess;
    }

    internal static IdentifierParse<T> Ok(T value) => new(value, default, true);

    internal static IdentifierParse<T> Fail(IdentifierFailureReason reason, string message) =>
        new(default, new IdentifierFailure(reason, message), false);

    internal static IdentifierParse<T> Fail(IdentifierFailure failure) => new(default, failure, false);
}
