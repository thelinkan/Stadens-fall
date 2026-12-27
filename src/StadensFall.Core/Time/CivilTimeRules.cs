namespace StadensFall.Core.Time;
/// <summary>An instant together with the UTC offset in force at that instant.</summary>
public readonly record struct ZonedInstant(WorldInstant Instant, UtcOffset Offset);
/// <summary>Result of mapping a local civil date-time to instants (contracts 7.8). Exactly one of three cases.</summary>
public abstract record LocalTimeMapping
{
    private protected LocalTimeMapping()
    {
    }
    /// <summary>The local time occurs once.</summary>
    public sealed record Unique(ZonedInstant Value) : LocalTimeMapping;
    /// <summary>
    /// The local time occurs twice (autumn overlap). <see cref="Earlier"/> has the larger offset (summer time) and
    /// <see cref="Later"/> the smaller one.
    /// </summary>
    public sealed record Ambiguous(ZonedInstant Earlier, ZonedInstant Later) : LocalTimeMapping;
    /// <summary>
    /// The local time does not occur (spring gap). <see cref="Transition"/> is the instant at which the offset changes from
    /// <see cref="OffsetBefore"/> to <see cref="OffsetAfter"/>. The skipped local times run from
    /// <c>Transition + OffsetBefore</c> (inclusive) to <c>Transition + OffsetAfter</c> (exclusive).
    /// </summary>
    public sealed record Nonexistent(WorldInstant Transition, UtcOffset OffsetBefore, UtcOffset OffsetAfter) : LocalTimeMapping;
}
/// <summary>
/// The engine-owned civil-time port (contracts 7.3.1). It maps between absolute <see cref="WorldInstant"/>s and civil time in
/// the game's one civil time zone, Europe/Stockholm, under one pinned temporal policy. Implementations never use the machine
/// clock, the machine time zone or the current culture, and give identical results on every platform. Only engine types
/// appear in the signature, so Core and Application never depend on a time library. The NodaTime-backed implementation is
/// <c>StadensFall.Time</c>; a golden-table fake can satisfy the port in tests.
/// Arguments outside 0001-01-01 to 9999-12-31 local time throw <see cref="ArgumentOutOfRangeException"/>.
/// </summary>
public interface ICivilTimeRules
{
    /// <summary>Name of the temporal policy, for example <c>Stockholm-2</c>.</summary>
    string PolicyName { get; }
    /// <summary>Integer temporal policy version recorded in the Content_Lock and in saves (contracts 4.6, 7.9).</summary>
    int PolicyVersion { get; }
    /// <summary>The IANA tz database release the data comes from, for example <c>2026f</c>.</summary>
    string TzdbVersion { get; }
    /// <summary>Full identity of the data source: release, supplementary data and a digest of the data file.</summary>
    string DataIdentity { get; }
    /// <summary>The offset in force at <paramref name="instant"/>. A transition instant itself belongs to the new offset.</summary>
    UtcOffset OffsetAt(WorldInstant instant);
    /// <summary>Maps a local time to its instants: unique, ambiguous (two) or nonexistent. Uses whatever the pinned data says; nothing is hard-coded.</summary>
    LocalTimeMapping ResolveLocal(CivilDateTime local);
    /// <summary>
    /// The first instant of the civil day: local 00:00:00.000, or the first instant after a gap if that local time does not exist.
    /// Before 1900-01-01 (historical <c>date</c>, <c>month</c> and <c>year</c> forms) the fixed offset +01:00 is used by convention (contracts 7.5).
    /// </summary>
    WorldInstant StartOfDay(CivilDate date);
}
/// <summary>The outcome of resolving an exact timestamp with an explicit offset.</summary>
public abstract record ExactTimeResolution
{
    private protected ExactTimeResolution()
    {
    }
    /// <summary>The timestamp denotes exactly this instant.</summary>
    public sealed record Resolved(WorldInstant Instant) : ExactTimeResolution;
    /// <summary>The local time exists, but not with the given offset. <see cref="ValidOffsets"/> lists the offsets that would be accepted (SFC-SCHEMA-007).</summary>
    public sealed record OffsetMismatch(IReadOnlyList<UtcOffset> ValidOffsets) : ExactTimeResolution;
    /// <summary>The local time does not exist (spring gap, SFC-SCHEMA-008).</summary>
    public sealed record NonexistentLocalTime(WorldInstant Transition, UtcOffset OffsetBefore, UtcOffset OffsetAfter) : ExactTimeResolution;
}
/// <summary>Operations derived from <see cref="ICivilTimeRules"/> that need no zone logic of their own.</summary>
public static class CivilTimeRulesExtensions
{
    /// <summary>The local civil date-time at <paramref name="instant"/> in the civil time zone.</summary>
    public static CivilDateTime ToLocal(this ICivilTimeRules rules, WorldInstant instant)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var offset = rules.OffsetAt(instant);
        return CivilDateTime.TryFromLocalEpochMilliseconds(checked(instant.Milliseconds + (offset.Seconds * 1000L)), out var local)
            ? local
            : throw new ArgumentOutOfRangeException(nameof(instant), "The local time is outside 0001-01-01 to 9999-12-31.");
    }
    /// <summary>
    /// Resolves an authored exact timestamp (contracts 7.8): computes <c>local - offset</c>, requires that the offset in force at
    /// the result equals <paramref name="offset"/>, and otherwise reports a nonexistent local time or an offset mismatch.
    /// The offset is a numeric <c>±hh:mm</c> offset: <c>+00:00</c> is never Stockholm's offset and is a mismatch. An authored <c>Z</c> is not
    /// a local time and needs no rules: use <see cref="CivilDateTime.AsUtcInstant"/>. An ambiguous local time is disambiguated by the offset alone.
    /// </summary>
    public static ExactTimeResolution ResolveExact(this ICivilTimeRules rules, CivilDateTime local, UtcOffset offset)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var candidate = new WorldInstant(checked(local.LocalEpochMilliseconds - (offset.Seconds * 1000L)));
        if (TryOffsetAt(rules, candidate, out var actual) && actual == offset)
        {
            return new ExactTimeResolution.Resolved(candidate);
        }
        return rules.ResolveLocal(local) switch
        {
            LocalTimeMapping.Nonexistent n => new ExactTimeResolution.NonexistentLocalTime(n.Transition, n.OffsetBefore, n.OffsetAfter),
            LocalTimeMapping.Unique u => new ExactTimeResolution.OffsetMismatch([u.Value.Offset]),
            LocalTimeMapping.Ambiguous a => new ExactTimeResolution.OffsetMismatch([a.Earlier.Offset, a.Later.Offset]),
            _ => throw new InvalidOperationException("Unreachable: a local time mapping has exactly three cases."),
        };
    }
    private static bool TryOffsetAt(ICivilTimeRules rules, WorldInstant instant, out UtcOffset offset)
    {
        try
        {
            offset = rules.OffsetAt(instant);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            offset = default;
            return false;
        }
    }
}
