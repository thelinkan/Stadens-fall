using StadensFall.Application.Commands;
using StadensFall.Core.Identity;

namespace StadensFall.Application.Waiting;

// Awaited-job contract (task 2.21, design sections 3 and 10, R16.6, R41, R57.6, R57.7, R57.9). The job queue (M02) implements IAwaitedJob and the
// World_Clock host (M05) consumes AwaitState and IAwaitedResponseTimePolicy. Neither depends on the other: they meet only in these types.

/// <summary>
/// The identity a piece of background work carries from the moment it is requested, so that a stale completion can be recognised and discarded
/// (R16.6, R16.7, R41.4). <see cref="Session"/> is the session epoch (<see cref="SessionToken"/> changes on load, restore, quit to menu and Case
/// transition), <see cref="Case"/> is the Mystery and <see cref="ContextVersion"/> changes whenever the state that the result depends on changes.
/// Matching stamps do not by themselves mean that a result is accepted (design section 10).
/// </summary>
public sealed record JobStamp
{
    public JobStamp(SessionToken session, EntityId @case, long contextVersion)
    {
        ArgumentNullException.ThrowIfNull(@case);
        if (@case.Kind != EntityKind.Mystery)
        {
            throw new ArgumentException("A case is identified by an entity of kind mystery.", nameof(@case));
        }

        if (contextVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(contextVersion), contextVersion, "A context version is not negative.");
        }

        Session = session;
        Case = @case;
        ContextVersion = contextVersion;
    }

    public SessionToken Session { get; }

    public EntityId Case { get; }

    public long ContextVersion { get; }

    /// <summary>True when the stamp equals the current session epoch, Case and context version, which is necessary for acceptance but not sufficient.</summary>
    public bool Matches(JobStamp current)
    {
        ArgumentNullException.ThrowIfNull(current);
        return this == current;
    }
}

/// <summary>
/// What the interview or Application orchestrator publishes to the clock host (design section 3). A job that the Player is not waiting for
/// never produces <see cref="AwaitingPlayerFacingResponse"/>.
/// </summary>
public enum AwaitState
{
    /// <summary>No player-facing response is awaited. The clock advances at the current activity rate (R57.7).</summary>
    None,

    /// <summary>The Player waits for a player-facing response. How world time behaves is open decision OD-14a.</summary>
    AwaitingPlayerFacingResponse,
}

/// <summary>The state of one job. Expected failures, time-outs and cancellation are states, not exceptions (R41.3).</summary>
public enum JobStatus
{
    Pending,
    Completed,
    Failed,
    TimedOut,
    Cancelled,
}

/// <summary>
/// One unit of asynchronous work as the clock side sees it. <see cref="Awaited"/> separates a job the Player is waiting for from background work
/// (delegated colleague realisation, prefetch, save-time work, speech preparation). Nothing here exposes game time.
/// </summary>
public interface IAwaitedJob
{
    JobStamp Stamp { get; }

    /// <summary>True when the Player is waiting for this job's player-facing result. False for background work (R57.7).</summary>
    bool Awaited { get; }

    JobStatus Status { get; }

    /// <summary>Requests cancellation. Has no effect on a job that already ended.</summary>
    void Cancel();
}

public static class AwaitStates
{
    /// <summary>
    /// The state this job contributes: <see cref="AwaitState.AwaitingPlayerFacingResponse"/> only while it is awaited and still pending. A background
    /// job, or an awaited job that ended in any way, contributes <see cref="AwaitState.None"/>.
    /// </summary>
    public static AwaitState Of(IAwaitedJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Awaited && job.Status == JobStatus.Pending ? AwaitState.AwaitingPlayerFacingResponse : AwaitState.None;
    }

    /// <summary>The combined state of several jobs: awaiting when any of them contributes awaiting.</summary>
    public static AwaitState Of(IEnumerable<IAwaitedJob> jobs)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        return jobs.Any(job => Of(job) == AwaitState.AwaitingPlayerFacingResponse) ? AwaitState.AwaitingPlayerFacingResponse : AwaitState.None;
    }
}
