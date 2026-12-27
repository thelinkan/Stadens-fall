namespace StadensFall.Core.Time;
// Time types of the temporal model (OD-15, docs/content-contracts.md section 7). Introduced in minimal form by task 2.3
// (so that the information layers can carry time) and extended by task 2.4 without changing their shape.
// No civil date, time zone or calendar logic belongs in these two types: that is the civil-time port (ICivilTimeRules).
/// <summary>
/// Absolute world time: signed milliseconds since 1970-01-01T00:00:00.000Z (Unix epoch, UTC). The civil mapping policy is
/// separate (<see cref="ICivilTimeRules"/>). A negative value is valid. The unit is fixed at 1 ms. All arithmetic is checked:
/// overflow throws <see cref="OverflowException"/> and never wraps (contracts 7.2).
/// </summary>
public readonly record struct WorldInstant(long Milliseconds) : IComparable<WorldInstant>
{
    /// <summary>
    /// First instant of the playable range: 1900-01-01T00:00:00.000+01:00 in Stockholm (contracts 7.3.3, Owner decision Q8).
    /// The tests of the civil-time adapter assert that this constant is exactly that civil instant.
    /// </summary>
    public static readonly WorldInstant PlayableStart = new(-2_208_992_400_000L);
    /// <summary>
    /// Last instant of the playable range, inclusive: 2199-12-31T23:59:59.999+01:00 in Stockholm (contracts 7.3.3).
    /// </summary>
    public static readonly WorldInstant PlayableEnd = new(7_258_114_799_999L);
    /// <summary>True when the instant lies inside the playable range of the world clock, case windows and instant fields.</summary>
    public bool IsInPlayableRange() => this >= PlayableStart && this <= PlayableEnd;
    /// <summary>The instant <paramref name="milliseconds"/> later (earlier when negative). Throws <see cref="OverflowException"/> on overflow.</summary>
    public WorldInstant PlusMilliseconds(long milliseconds) => new(checked(Milliseconds + milliseconds));
    /// <summary>The instant <paramref name="milliseconds"/> earlier (later when negative). Throws <see cref="OverflowException"/> on overflow.</summary>
    public WorldInstant MinusMilliseconds(long milliseconds) => new(checked(Milliseconds - milliseconds));
    /// <summary>Signed milliseconds from <paramref name="earlier"/> to this instant. Throws <see cref="OverflowException"/> on overflow.</summary>
    public long MillisecondsSince(WorldInstant earlier) => checked(Milliseconds - earlier.Milliseconds);
    public int CompareTo(WorldInstant other) => Milliseconds.CompareTo(other.Milliseconds);
    public static bool operator <(WorldInstant left, WorldInstant right) => left.CompareTo(right) < 0;
    public static bool operator >(WorldInstant left, WorldInstant right) => left.CompareTo(right) > 0;
    public static bool operator <=(WorldInstant left, WorldInstant right) => left.CompareTo(right) <= 0;
    public static bool operator >=(WorldInstant left, WorldInstant right) => left.CompareTo(right) >= 0;
}
/// <summary>
/// Closed bounds (both inclusive) on when something happened: a possible-time range, exact when <see cref="Earliest"/> equals
/// <see cref="Latest"/> (contracts 7.5). It is distinct from the half-open validity <see cref="TimeInterval"/>. The invariant
/// <c>Earliest &lt;= Latest</c> is enforced by <see cref="Create"/> and <see cref="TryCreate"/>; the positional constructor
/// keeps its task 2.3 shape (the two bounds are its only properties), so code that accepts a value from elsewhere checks <see cref="IsValid"/>.
/// </summary>
public readonly record struct TimeKnown(WorldInstant Earliest, WorldInstant Latest)
{
    /// <summary>True when <c>Earliest &lt;= Latest</c>.</summary>
    public bool IsValid() => Earliest <= Latest;
    /// <summary>True when the bounds are equal, which means an exact instant.</summary>
    public bool IsExact() => Earliest == Latest;
    /// <summary>The exact instant <paramref name="instant"/>.</summary>
    public static TimeKnown Exact(WorldInstant instant) => new(instant, instant);
    /// <summary>Creates a range, throwing <see cref="ArgumentException"/> when <paramref name="earliest"/> is after <paramref name="latest"/>.</summary>
    public static TimeKnown Create(WorldInstant earliest, WorldInstant latest) =>
        TryCreate(earliest, latest, out var value)
            ? value
            : throw new ArgumentException("The earliest bound must not be later than the latest bound.", nameof(earliest));
    /// <summary>Creates a range when <c>earliest &lt;= latest</c>.</summary>
    public static bool TryCreate(WorldInstant earliest, WorldInstant latest, out TimeKnown value)
    {
        value = new TimeKnown(earliest, latest);
        return earliest <= latest;
    }
    /// <summary>True when <paramref name="instant"/> lies in the closed range.</summary>
    public bool Contains(WorldInstant instant) => Earliest <= instant && instant <= Latest;
}
