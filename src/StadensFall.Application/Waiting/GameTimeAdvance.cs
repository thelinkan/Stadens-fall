using StadensFall.Core.Time;

namespace StadensFall.Application.Waiting;

/// <summary>
/// A span of game time in whole milliseconds, never negative. It is what a duration rule or an awaited-response policy asks the World_Clock to add
/// (R57.5). It is not technical time and has no conversion from <see cref="TechnicalDuration"/>.
/// </summary>
public readonly record struct GameTimeAdvance
{
    public GameTimeAdvance(long milliseconds)
    {
        if (milliseconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(milliseconds), milliseconds, "A game-time advance is not negative.");
        }

        Milliseconds = milliseconds;
    }

    public static GameTimeAdvance Zero => default;

    public long Milliseconds { get; }

    /// <summary>The instant that is this advance after <paramref name="instant"/>. Throws <see cref="OverflowException"/> on overflow.</summary>
    public WorldInstant AddTo(WorldInstant instant) => instant.PlusMilliseconds(Milliseconds);
}

/// <summary>
/// Where a requested game-time advance goes. The World_Clock host (task 6.1) implements it. The job queue (task 3.13) never calls it: background
/// jobs have no entry point to the clock (design section 3). The tests use a recording implementation.
/// <para>
/// The production World_Clock (task 6.1) remains the single authoritative source of game time. A sink only carries a request to it: it never owns,
/// stores or computes the time, and the clock may refuse or bound a request (for example at the case deadline).
/// </para>
/// </summary>
public interface IGameTimeSink
{
    void Advance(GameTimeAdvance advance);
}
