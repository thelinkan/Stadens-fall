namespace StadensFall.Core.Time;
/// <summary>
/// A half-open validity interval <c>[From, ToExclusive)</c> (contracts 7.6). It contains <c>t</c> if and only if
/// <c>From &lt;= t &lt; ToExclusive</c>. Either end may be open, and openness is explicit (<c>null</c>), never a far-past or
/// far-future sentinel. At least one end must be given, and when both are given <c>From &lt; ToExclusive</c> strictly.
/// </summary>
public sealed record TimeInterval
{
    private TimeInterval(WorldInstant? from, WorldInstant? toExclusive)
    {
        From = from;
        ToExclusive = toExclusive;
    }
    /// <summary>The first instant inside the interval, or <c>null</c> when the start is open.</summary>
    public WorldInstant? From { get; }
    /// <summary>The first instant after the interval, or <c>null</c> when the end is open.</summary>
    public WorldInstant? ToExclusive { get; }
    public bool HasOpenStart => From is null;
    public bool HasOpenEnd => ToExclusive is null;
    /// <summary>A bounded interval. Throws <see cref="ArgumentException"/> unless <paramref name="from"/> is strictly before <paramref name="toExclusive"/>.</summary>
    public static TimeInterval Between(WorldInstant from, WorldInstant toExclusive) =>
        from < toExclusive
            ? new TimeInterval(from, toExclusive)
            : throw new ArgumentException("An interval must start strictly before it ends (an empty or reversed interval is invalid).", nameof(from));
    /// <summary>An interval that starts at <paramref name="from"/> and has an open end.</summary>
    public static TimeInterval StartingAt(WorldInstant from) => new(from, null);
    /// <summary>An interval with an open start that ends just before <paramref name="toExclusive"/>.</summary>
    public static TimeInterval EndingBefore(WorldInstant toExclusive) => new(null, toExclusive);
    /// <summary>True when <c>From &lt;= instant &lt; ToExclusive</c> (an open end is unbounded on that side).</summary>
    public bool Contains(WorldInstant instant) =>
        (From is not { } from || from <= instant) && (ToExclusive is not { } to || instant < to);
    /// <summary>
    /// True when the two intervals share at least one instant: <c>a.From &lt; b.ToExclusive</c> and <c>b.From &lt; a.ToExclusive</c>.
    /// Adjacent intervals <c>[a, b)</c> and <c>[b, c)</c> do not overlap.
    /// </summary>
    public bool Overlaps(TimeInterval other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var thisStartsBeforeOtherEnds = From is not { } f || other.ToExclusive is not { } ot || f < ot;
        var otherStartsBeforeThisEnds = other.From is not { } of || ToExclusive is not { } t || of < t;
        return thisStartsBeforeOtherEnds && otherStartsBeforeThisEnds;
    }
    /// <summary>This interval with its end closed at <paramref name="toExclusive"/>. Used by <see cref="History{T}"/> to close an open interval.</summary>
    internal TimeInterval ClosedAt(WorldInstant toExclusive) =>
        From is { } from ? Between(from, toExclusive) : EndingBefore(toExclusive);
}
