namespace StadensFall.Core.Time;

// Minimal time types introduced by task 2.3 so that the information layers can carry time.
// They are exactly the design section 3 sketch. Task 2.4 EXTENDS them (TimeInterval, History<T>, the civil-time
// port, authored forms, interval and bound invariants) and must not change their shape.
// No civil date, time zone or calendar logic belongs here.

/// <summary>Absolute world time: Unix epoch milliseconds (Owner decision OD-15). The civil mapping policy is separate.</summary>
public readonly record struct WorldInstant(long Milliseconds) : IComparable<WorldInstant>
{
    public int CompareTo(WorldInstant other) => Milliseconds.CompareTo(other.Milliseconds);

    public static bool operator <(WorldInstant left, WorldInstant right) => left.CompareTo(right) < 0;

    public static bool operator >(WorldInstant left, WorldInstant right) => left.CompareTo(right) > 0;

    public static bool operator <=(WorldInstant left, WorldInstant right) => left.CompareTo(right) <= 0;

    public static bool operator >=(WorldInstant left, WorldInstant right) => left.CompareTo(right) >= 0;
}

/// <summary>Closed bounds on when something happened. Exact when <see cref="Earliest"/> equals <see cref="Latest"/>.</summary>
public readonly record struct TimeKnown(WorldInstant Earliest, WorldInstant Latest);
