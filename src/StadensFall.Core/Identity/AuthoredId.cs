namespace StadensFall.Core.Identity;

/// <summary>
/// Authored identifier <c>namespace:local</c> (content contracts section 3.1). Only <see cref="Parse"/> creates one,
/// so a display name, address, file path, asset file name or node path cannot become a key by accident (R10.6).
/// Comparison is ordinal. Uppercase is rejected, never folded.
/// </summary>
public sealed record AuthoredId
{
    public const int MaxLength = 128;
    public const int MaxPartLength = 48;

    private AuthoredId(string value) => Value = value;

    public string Value { get; }

    /// <summary>The content authority (before the colon).</summary>
    public string Namespace => Value[..Value.IndexOf(':')];

    /// <summary>The local part (after the colon). The engine never parses its meaning.</summary>
    public string Local => Value[(Value.IndexOf(':') + 1)..];

    /// <summary>True when the namespace is reserved (<see cref="ReservedNamespaces"/>). Release-profile enforcement belongs to the validator (task 2.9).</summary>
    public bool IsReservedNamespace => ReservedNamespaces.IsReserved(Namespace);

    public override string ToString() => Value;

    public static IdentifierParse<AuthoredId> Parse(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Fail(IdentifierFailureReason.Empty, "Identifier is empty.");
        }

        if (text.StartsWith("gen:", StringComparison.Ordinal))
        {
            return Fail(IdentifierFailureReason.GeneratedIdentity, "Generated identifiers (gen:) are not valid in authored content.");
        }

        if (text.Length > MaxLength)
        {
            return Fail(IdentifierFailureReason.TooLong, $"Identifier is longer than {MaxLength} characters.");
        }

        var colons = 0;
        foreach (var c in text)
        {
            if (c == ':')
            {
                colons++;
            }

            var bad = ClassifyCharacter(c);
            if (bad is not null)
            {
                return IdentifierParse<AuthoredId>.Fail(bad.Value);
            }
        }

        if (colons == 0)
        {
            return Fail(IdentifierFailureReason.MissingSeparator, "Identifier needs exactly one ':' between namespace and local part.");
        }

        if (colons > 1)
        {
            return Fail(IdentifierFailureReason.MultipleSeparators, "Identifier has more than one ':'.");
        }

        var colon = text.IndexOf(':');
        var ns = text.AsSpan(0, colon);
        var local = text.AsSpan(colon + 1);

        if (ns.Contains('/'))
        {
            return Fail(IdentifierFailureReason.InvalidCharacter, "Namespace must not contain '/'.");
        }

        if (local.Contains('.'))
        {
            return Fail(IdentifierFailureReason.InvalidCharacter, "Local part must not contain '.'.");
        }

        var failure = CheckParts(ns, '.', "namespace label") ?? CheckParts(local, '/', "local segment");
        return failure is null
            ? IdentifierParse<AuthoredId>.Ok(new AuthoredId(text))
            : IdentifierParse<AuthoredId>.Fail(failure.Value);
    }

    public static bool TryParse(string? text, out AuthoredId? id, out IdentifierFailure failure)
    {
        var result = Parse(text);
        if (result.IsSuccess)
        {
            id = result.Value;
            failure = default;
            return true;
        }

        id = null;
        failure = result.Failure;
        return false;
    }

    private static IdentifierParse<AuthoredId> Fail(IdentifierFailureReason reason, string message) =>
        IdentifierParse<AuthoredId>.Fail(reason, message);

    private static IdentifierFailure? ClassifyCharacter(char c)
    {
        if (c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '.' or '/' or ':')
        {
            return null;
        }

        if (char.IsWhiteSpace(c))
        {
            return new(IdentifierFailureReason.Whitespace, "Identifier must not contain whitespace.");
        }

        if (c > 127)
        {
            return new(IdentifierFailureReason.NonAscii, "Identifier is ASCII only. Transliterate Swedish letters (å, ä to a, ö to o).");
        }

        if (c is >= 'A' and <= 'Z')
        {
            return new(IdentifierFailureReason.Uppercase, "Identifier must be lowercase.");
        }

        return new(IdentifierFailureReason.InvalidCharacter, $"Character U+{(int)c:X4} is not allowed in an identifier.");
    }

    private static IdentifierFailure? CheckParts(ReadOnlySpan<char> text, char separator, string what)
    {
        foreach (var range in text.Split(separator))
        {
            var part = text[range];
            if (part.IsEmpty)
            {
                return new(IdentifierFailureReason.EmptyPart, $"Empty {what}.");
            }

            if (part.Length > MaxPartLength)
            {
                return new(IdentifierFailureReason.PartTooLong, $"A {what} is longer than {MaxPartLength} characters.");
            }

            if (part[0] == '-' || part[^1] == '-' || part.Contains("--", StringComparison.Ordinal))
            {
                return new(IdentifierFailureReason.MisplacedHyphen, $"A {what} must not start, end or double a hyphen.");
            }
        }

        return null;
    }
}
