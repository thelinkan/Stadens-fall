using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using StadensFall.Content.Diagnostics;
using StadensFall.Core.Time;

namespace StadensFall.Content.Validation;

/// <summary>The outcome of parsing an authored <c>instant</c>: the instant, or the diagnostic code and the English message.</summary>
public sealed record InstantParseResult(WorldInstant? Instant, string? Code, string? Message)
{
    public bool Succeeded => Instant is not null;

    internal static InstantParseResult Ok(WorldInstant instant) => new(instant, null, null);

    internal static InstantParseResult Fail(string code, string message) => new(null, code, message);
}

/// <summary>
/// Parser of the authored exact timestamp, the <c>instant</c> of content contracts 7.4: <c>YYYY-MM-DDThh:mm:ss[.f[f[f]]](Z|±hh:mm)</c>.
/// The offset is always required (Q3). A local time that does not exist is <c>SFC-SCHEMA-008</c>. An offset that is not the one in force is
/// <c>SFC-SCHEMA-007</c> and names the valid offsets. A time outside the playable range 1900 to 2199 is <c>SFC-SCHEMA-006</c> (Q8). Everything else that is
/// not the grammar (missing offset, a fraction of more than three digits, <c>24:00</c>, a leap second, <c>-00:00</c>, lower-case <c>t</c> or <c>z</c>) is
/// <c>SFC-SCHEMA-005</c>. Zone logic is the injected <see cref="ICivilTimeRules"/>: the parser never reads the machine clock, zone or culture.
/// </summary>
public static class InstantParser
{
    private const string DateTimePart = "(?<y>[0-9]{4})-(?<mo>[0-9]{2})-(?<d>[0-9]{2})T(?<h>[0-9]{2}):(?<mi>[0-9]{2}):(?<s>[0-9]{2})(?:\\.(?<f>[0-9]+))?";

    // Both patterns are anchored, have no nested or ambiguous quantifier and no back-reference. NonBacktracking guarantees time linear in the input length, so a
    // wall-clock match timeout is neither needed nor safe: under heavy parallel load a 1 second timeout threw RegexMatchTimeoutException on valid input (M01 gate).
    private static readonly Regex WithOffset = new("^" + DateTimePart + "(?<z>Z|(?<sign>[+-])(?<oh>[0-9]{2}):(?<om>[0-9]{2}))$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking, Regex.InfiniteMatchTimeout);

    private static readonly Regex WithoutOffset = new("^" + DateTimePart + "$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking, Regex.InfiniteMatchTimeout);

    public static InstantParseResult Parse(string text, ICivilTimeRules rules)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(rules);
        var match = WithOffset.Match(text);
        var hasOffset = match.Success;
        if (!hasOffset)
        {
            match = WithoutOffset.Match(text);
            if (!match.Success)
            {
                return InstantParseResult.Fail(DiagnosticCodes.SchemaInvalidTime, $"'{text}' is not an instant. The form is YYYY-MM-DDThh:mm:ss[.fff] followed by Z or an offset such as +01:00 (contracts 7.4).");
            }
        }

        if (!TryLocal(match, text, out var local, out var failure))
        {
            return failure!;
        }

        if (!hasOffset)
        {
            return InstantParseResult.Fail(DiagnosticCodes.SchemaInvalidTime, "'" + text + "' has no offset. An exact time must end in Z or an offset (contracts 7.4)." + DescribeCandidates(local, rules));
        }

        if (match.Groups["z"].Value == "Z")
        {
            return CheckRange(local.AsUtcInstant(), text);
        }

        var offsetHours = int.Parse(match.Groups["oh"].Value, CultureInfo.InvariantCulture);
        var offsetMinutes = int.Parse(match.Groups["om"].Value, CultureInfo.InvariantCulture);
        if (offsetHours > 23 || offsetMinutes > 59 || (match.Groups["sign"].Value == "-" && offsetHours == 0 && offsetMinutes == 0))
        {
            return InstantParseResult.Fail(DiagnosticCodes.SchemaInvalidTime, $"'{text}' has an invalid offset. Use Z or ±hh:mm (hours 00 to 23, minutes 00 to 59), and never -00:00.");
        }

        var seconds = ((offsetHours * 60) + offsetMinutes) * 60 * (match.Groups["sign"].Value == "-" ? -1 : 1);
        var offset = UtcOffset.FromSeconds(seconds);
        try
        {
            return rules.ResolveExact(local, offset) switch
            {
                ExactTimeResolution.Resolved resolved => CheckRange(resolved.Instant, text),
                ExactTimeResolution.OffsetMismatch mismatch => InstantParseResult.Fail(
                    DiagnosticCodes.SchemaOffsetMismatch,
                    $"'{text}' has the offset {offset}, but the offset in force then is {string.Join(" or ", mismatch.ValidOffsets.Select(o => o.ToString()))} (contracts 7.8)."),
                ExactTimeResolution.NonexistentLocalTime gap => InstantParseResult.Fail(
                    DiagnosticCodes.SchemaNonexistentLocalTime,
                    $"'{text}' is a local time that does not exist: the offset changes from {gap.OffsetBefore} to {gap.OffsetAfter} at that time (contracts 7.8)."),
                _ => throw new InvalidOperationException("Unreachable: an exact time resolution has exactly three cases."),
            };
        }
        catch (ArgumentOutOfRangeException)
        {
            return OutOfRange(text);
        }
    }

    private static bool TryLocal(Match match, string text, out CivilDateTime local, out InstantParseResult? failure)
    {
        local = default;
        failure = null;
        var fraction = match.Groups["f"].Success ? match.Groups["f"].Value : string.Empty;
        if (fraction.Length > 3)
        {
            failure = InstantParseResult.Fail(DiagnosticCodes.SchemaInvalidTime, $"'{text}' has more than three fractional digits. A time is never rounded silently (contracts 7.4).");
            return false;
        }

        int Number(string group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
        var millisecond = fraction.Length == 0 ? 0 : int.Parse(fraction.PadRight(3, '0'), CultureInfo.InvariantCulture);
        if (CivilDate.TryCreate(Number("y"), Number("mo"), Number("d"), out var date)
            && CivilDateTime.TryCreate(date, Number("h"), Number("mi"), Number("s"), millisecond, out local))
        {
            return true;
        }

        failure = InstantParseResult.Fail(DiagnosticCodes.SchemaInvalidTime, $"'{text}' is not a valid proleptic Gregorian date and time (24:00 and leap seconds are not allowed).");
        return false;
    }

    private static InstantParseResult CheckRange(WorldInstant instant, string text) =>
        instant.IsInPlayableRange() ? InstantParseResult.Ok(instant) : OutOfRange(text);

    private static InstantParseResult OutOfRange(string text) =>
        InstantParseResult.Fail(DiagnosticCodes.SchemaTimeOutOfRange, $"'{text}' is outside the playable range 1900-01-01T00:00:00.000+01:00 to 2199-12-31T23:59:59.999+01:00 (contracts 7.3.3).");

    private static string DescribeCandidates(CivilDateTime local, ICivilTimeRules rules)
    {
        if (local.Date.Year is < 1900 or > 2199)
        {
            return string.Empty;
        }

        try
        {
            return rules.ResolveLocal(local) switch
            {
                LocalTimeMapping.Ambiguous a => $" The local time is ambiguous: the offset is {a.Earlier.Offset} or {a.Later.Offset}.",
                LocalTimeMapping.Nonexistent => " The local time does not exist (spring gap).",
                LocalTimeMapping.Unique u => new StringBuilder(" The offset in force is ").Append(u.Value.Offset).Append('.').ToString(),
                _ => string.Empty,
            };
        }
        catch (ArgumentOutOfRangeException)
        {
            return string.Empty;
        }
    }
}
