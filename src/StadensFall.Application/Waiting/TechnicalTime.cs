namespace StadensFall.Application.Waiting;

// Technical time (task 2.21, R57.6, R41.5). This is real, hardware-dependent time: inference latency, speech processing, loading and saving.
// It is a different type from game time (WorldInstant, GameTimeAdvance) on purpose. There is no conversion between them: no implicit or explicit
// operator, no constructor and no member that takes one and returns the other. Game time is produced only by the World_Clock (R57.1) and by an
// explicit duration rule (R57.5). A test (TechnicalTimeSeparationTests) fails if such a conversion is ever added.

/// <summary>A length of technical (real) time in whole milliseconds. Never negative. It is not game time and cannot be converted to it.</summary>
public readonly record struct TechnicalDuration : IComparable<TechnicalDuration>
{
    public TechnicalDuration(long milliseconds)
    {
        if (milliseconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(milliseconds), milliseconds, "A technical duration is not negative.");
        }

        Milliseconds = milliseconds;
    }

    public static TechnicalDuration Zero => default;

    public long Milliseconds { get; }

    public int CompareTo(TechnicalDuration other) => Milliseconds.CompareTo(other.Milliseconds);

    public static bool operator <(TechnicalDuration left, TechnicalDuration right) => left.CompareTo(right) < 0;

    public static bool operator >(TechnicalDuration left, TechnicalDuration right) => left.CompareTo(right) > 0;

    public static bool operator <=(TechnicalDuration left, TechnicalDuration right) => left.CompareTo(right) <= 0;

    public static bool operator >=(TechnicalDuration left, TechnicalDuration right) => left.CompareTo(right) >= 0;
}

/// <summary>
/// A reading of a monotonic technical clock in milliseconds. Only differences are meaningful. It is not a date, it has no relation to
/// <c>WorldInstant</c> and it cannot be converted to one.
/// </summary>
public readonly record struct TechnicalInstant(long Milliseconds)
{
    /// <summary>The technical time from <paramref name="earlier"/> to this reading. Throws when <paramref name="earlier"/> is later.</summary>
    public TechnicalDuration ElapsedSince(TechnicalInstant earlier) =>
        new(checked(Milliseconds - earlier.Milliseconds));
}

/// <summary>
/// The injected source of technical time. Production code reads technical time only through this interface, so a test can script it. It is never
/// game time: the World_Clock is the only source of game time (R57.1).
/// </summary>
public interface ITechnicalTimeSource
{
    TechnicalInstant Now { get; }
}
