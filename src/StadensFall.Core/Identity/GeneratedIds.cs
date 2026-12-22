using System.Globalization;

namespace StadensFall.Core.Identity;

// Value types for generated identities (content contracts section 3.4 and 3.4.1).
// NOT implemented here (M03-W01): the counter allocator, lineage validity, restore branching, save merging
// and SFC-SAVE-001. Only the validated values and the persisted unique key exist at task 2.2.

internal static class Hex32
{
    internal const int Length = 32;

    internal static bool IsValid(string? text)
    {
        if (text is null || text.Length != Length)
        {
            return false;
        }

        foreach (var c in text)
        {
            if (c is not (>= '0' and <= '9' or >= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>Career identifier: 32 lowercase hexadecimal digits (a UUID v4 created once per career).</summary>
public sealed record CareerId
{
    private CareerId(string value) => Value = value;

    public string Value { get; }

    /// <summary>Creates a career id from a caller-supplied GUID. Core never generates randomness itself.</summary>
    public static CareerId FromGuid(Guid guid) => new(guid.ToString("N", CultureInfo.InvariantCulture));

    public static IdentifierParse<CareerId> Parse(string? text) =>
        Hex32.IsValid(text)
            ? IdentifierParse<CareerId>.Ok(new CareerId(text!))
            : IdentifierParse<CareerId>.Fail(IdentifierFailureReason.InvalidHex, "Career id must be 32 lowercase hexadecimal digits.");

    public override string ToString() => Value;
}

/// <summary>Save-branch identifier: 32 lowercase hexadecimal digits. Carried next to a generated identity, never inside its string.</summary>
public sealed record BranchId
{
    private BranchId(string value) => Value = value;

    public string Value { get; }

    public static BranchId FromGuid(Guid guid) => new(guid.ToString("N", CultureInfo.InvariantCulture));

    public static IdentifierParse<BranchId> Parse(string? text) =>
        Hex32.IsValid(text)
            ? IdentifierParse<BranchId>.Ok(new BranchId(text!))
            : IdentifierParse<BranchId>.Fail(IdentifierFailureReason.InvalidHex, "Branch id must be 32 lowercase hexadecimal digits.");

    public override string ToString() => Value;
}

/// <summary>Generated identity <c>gen:&lt;career-id&gt;:&lt;counter&gt;</c>. The counter is 1 to <see cref="long.MaxValue"/> without leading zeros.</summary>
public sealed record GeneratedId
{
    private const string Prefix = "gen:";

    public GeneratedId(CareerId career, long counter)
    {
        ArgumentNullException.ThrowIfNull(career);
        ArgumentOutOfRangeException.ThrowIfLessThan(counter, 1L);
        Career = career;
        Counter = counter;
    }

    public CareerId Career { get; }

    public long Counter { get; }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{Career.Value}:{Counter}");

    public static IdentifierParse<GeneratedId> Parse(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return IdentifierParse<GeneratedId>.Fail(IdentifierFailureReason.Empty, "Identifier is empty.");
        }

        if (!text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return IdentifierParse<GeneratedId>.Fail(IdentifierFailureReason.NotGeneratedForm, "Generated identifier must start with 'gen:'.");
        }

        var parts = text[Prefix.Length..].Split(':');
        if (parts.Length != 2)
        {
            return IdentifierParse<GeneratedId>.Fail(IdentifierFailureReason.NotGeneratedForm, "Generated identifier must be gen:<career-id>:<counter>.");
        }

        var career = CareerId.Parse(parts[0]);
        if (!career.IsSuccess)
        {
            return IdentifierParse<GeneratedId>.Fail(career.Failure);
        }

        var digits = parts[1];
        if (digits.Length == 0 || digits[0] == '0' || !digits.All(char.IsAsciiDigit)
            || !long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var counter))
        {
            return IdentifierParse<GeneratedId>.Fail(IdentifierFailureReason.InvalidCounter, "Counter must be a decimal integer from 1 to 9223372036854775807 without leading zeros.");
        }

        return IdentifierParse<GeneratedId>.Ok(new GeneratedId(career.Value, counter));
    }
}

/// <summary>The persisted unique key of a generated entity: (career, branch, counter). The string alone is unique only within one branch.</summary>
public sealed record GeneratedIdentityKey(GeneratedId Id, BranchId Branch)
{
    public CareerId Career => Id.Career;

    public long Counter => Id.Counter;
}
