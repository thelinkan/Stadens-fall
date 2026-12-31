using System.Collections.Immutable;
using System.Globalization;

namespace StadensFall.Content.Json;

public enum ContentJsonKind
{
    Object,
    Array,
    String,
    Number,
    Boolean,
}

/// <summary>
/// Immutable content JSON value (contracts section 5). There is no null: <c>null</c> is never a content value (section 3.2).
/// Objects keep member names unique. Numbers keep their validated source token so that the schema field decides integer or decimal (clarification B).
/// </summary>
public abstract class ContentJsonValue
{
    private protected ContentJsonValue()
    {
    }

    public abstract ContentJsonKind Kind { get; }
}

public sealed class ContentJsonObject : ContentJsonValue
{
    private readonly Dictionary<string, ContentJsonValue> _byName;

    /// <param name="members">Members in source order. Names must be unique (the reader rejects duplicates, SFC-FILE-003).</param>
    public ContentJsonObject(IEnumerable<KeyValuePair<string, ContentJsonValue>> members)
    {
        // An immutable copy: the value is documented as immutable, so no caller may cast Members back to a list (M01 post-gate review, 2026-12-30).
        Members = members.ToImmutableArray();
        _byName = new Dictionary<string, ContentJsonValue>(Members.Count, StringComparer.Ordinal);
        foreach (var (name, value) in Members)
        {
            if (!_byName.TryAdd(name, value))
            {
                throw new ArgumentException($"Duplicate member name '{name}'.", nameof(members));
            }
        }
    }

    public override ContentJsonKind Kind => ContentJsonKind.Object;

    /// <summary>Members in source order. Order never carries meaning (contracts 5.2 rule 3).</summary>
    public IReadOnlyList<KeyValuePair<string, ContentJsonValue>> Members { get; }

    public bool TryGet(string name, out ContentJsonValue value) => _byName.TryGetValue(name, out value!);

    public ContentJsonValue? Get(string name) => _byName.GetValueOrDefault(name);

    public string? GetString(string name) => (Get(name) as ContentJsonString)?.Value;

    public ContentJsonObject? GetObject(string name) => Get(name) as ContentJsonObject;

    public ContentJsonArray? GetArray(string name) => Get(name) as ContentJsonArray;
}

public sealed class ContentJsonArray : ContentJsonValue
{
    public ContentJsonArray(IEnumerable<ContentJsonValue> items) => Items = items.ToImmutableArray();

    public override ContentJsonKind Kind => ContentJsonKind.Array;

    public IReadOnlyList<ContentJsonValue> Items { get; }
}

public sealed class ContentJsonString : ContentJsonValue
{
    public ContentJsonString(string value) => Value = value;

    public override ContentJsonKind Kind => ContentJsonKind.String;

    public string Value { get; }
}

public sealed class ContentJsonBoolean : ContentJsonValue
{
    public ContentJsonBoolean(bool value) => Value = value;

    public override ContentJsonKind Kind => ContentJsonKind.Boolean;

    public bool Value { get; }
}

/// <summary>
/// A number whose token satisfies the content grammar (section 5.1): <c>-?(0|[1-9][0-9]*)(\.[0-9]+)?</c>, no exponent, no negative zero,
/// integer part at most 2^53 - 1 and at most 9 fractional digits. Whether a field is an integer or a decimal is decided by its schema, not here.
/// </summary>
public sealed class ContentJsonNumber : ContentJsonValue
{
    public const long MaxInteger = 9007199254740991L;
    public const int MaxFractionDigits = 9;

    private ContentJsonNumber(string token) => Token = token;

    public override ContentJsonKind Kind => ContentJsonKind.Number;

    /// <summary>The source token, exactly as written.</summary>
    public string Token { get; }

    /// <summary>True when the token has no fractional part (so it is acceptable for an integer field).</summary>
    public bool IsIntegerToken => !Token.Contains('.', StringComparison.Ordinal);

    public long AsInt64() =>
        IsIntegerToken
            ? long.Parse(Token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture)
            : throw new InvalidOperationException($"'{Token}' is not an integer token.");

    /// <summary>The value as <see cref="decimal"/>, never as a floating-point number (section 5.1 rule 2).</summary>
    public decimal AsDecimal() => decimal.Parse(Token, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    public static ContentJsonNumber FromInt64(long value)
    {
        if (value is > MaxInteger or < -MaxInteger)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Content integers are limited to 2^53 - 1 in magnitude.");
        }

        return new ContentJsonNumber(value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Creates a decimal in its canonical form (section 5.2 rule 6). More than 9 fractional digits are rejected, never rounded.</summary>
    public static ContentJsonNumber FromDecimal(decimal value)
    {
        var token = CanonicalDecimalText(value);
        return TryCreate(token, out var number, out var reason)
            ? number!
            : throw new ArgumentOutOfRangeException(nameof(value), reason);
    }

    /// <summary>Validates a token against the content grammar. The reason is a short English description for the diagnostic.</summary>
    public static bool TryCreate(string token, out ContentJsonNumber? number, out string reason)
    {
        number = null;
        reason = ValidateToken(token);
        if (reason.Length > 0)
        {
            return false;
        }

        number = new ContentJsonNumber(token);
        return true;
    }

    /// <summary>The canonical text of this number: integers without a fraction, decimals without trailing zeros (section 5.2 rule 6).</summary>
    public string ToCanonicalText() => IsIntegerToken ? Token : CanonicalDecimalText(AsDecimal());

    private static string CanonicalDecimalText(decimal value)
    {
        if (value == 0m)
        {
            return "0";
        }

        // The default format keeps every digit of the value (a custom format would round silently). Trailing zeros are then removed.
        var text = value.ToString(CultureInfo.InvariantCulture);
        return text.Contains('.', StringComparison.Ordinal) ? text.TrimEnd('0').TrimEnd('.') : text;
    }

    private static string ValidateToken(string token)
    {
        if (token.Length == 0)
        {
            return "empty number";
        }

        var index = 0;
        var negative = token[0] == '-';
        if (negative)
        {
            index++;
        }

        var integerStart = index;
        while (index < token.Length && token[index] is >= '0' and <= '9')
        {
            index++;
        }

        var integerDigits = index - integerStart;
        if (integerDigits == 0)
        {
            return "a number needs digits before any point (no '+', no leading '.')";
        }

        if (integerDigits > 1 && token[integerStart] == '0')
        {
            return "leading zeros are not allowed";
        }

        var fractionDigits = 0;
        var isZero = token[integerStart] == '0';
        if (index < token.Length && token[index] == '.')
        {
            index++;
            var fractionStart = index;
            while (index < token.Length && token[index] is >= '0' and <= '9')
            {
                if (token[index] != '0')
                {
                    isZero = false;
                }

                index++;
            }

            fractionDigits = index - fractionStart;
            if (fractionDigits == 0)
            {
                return "a decimal point needs digits after it";
            }
        }

        if (index != token.Length)
        {
            return "exponents and other characters are not allowed in numbers";
        }

        if (negative && isZero)
        {
            return "negative zero is not allowed";
        }

        if (integerDigits > 16 || (integerDigits == 16 && token.AsSpan(integerStart, 16).SequenceCompareTo("9007199254740991".AsSpan()) > 0))
        {
            return "the integer part is larger than 2^53 - 1";
        }

        return fractionDigits > MaxFractionDigits ? $"more than {MaxFractionDigits} fractional digits" : string.Empty;
    }
}
