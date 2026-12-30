using StadensFall.Application.Waiting;

namespace StadensFall.TestSupport.Waiting;

/// <summary>A technical clock that moves only when a test says so. Technical time never comes from the machine in tests.</summary>
public sealed class VirtualTechnicalTimeSource : ITechnicalTimeSource
{
    public TechnicalInstant Now { get; private set; }

    public void Advance(TechnicalDuration duration) => Now = new TechnicalInstant(checked(Now.Milliseconds + duration.Milliseconds));
}

/// <summary>
/// How long a scripted job takes in technical time and how it ends. The named schedules are virtual values for tests. They are not measurements
/// and not performance criteria (OD-08).
/// </summary>
public sealed record LatencySchedule
{
    public LatencySchedule(TechnicalDuration latency, JobStatus outcome)
    {
        if (outcome is JobStatus.Pending or JobStatus.Cancelled)
        {
            throw new ArgumentException("A schedule ends in Completed, Failed or TimedOut. Cancellation is requested on the job.", nameof(outcome));
        }

        Latency = latency;
        Outcome = outcome;
    }

    public TechnicalDuration Latency { get; }

    public JobStatus Outcome { get; }

    public static LatencySchedule Fast { get; } = new(new TechnicalDuration(50), JobStatus.Completed);

    public static LatencySchedule Slow { get; } = new(new TechnicalDuration(120_000), JobStatus.Completed);

    public static LatencySchedule Failing { get; } = new(new TechnicalDuration(200), JobStatus.Failed);

    public static LatencySchedule TimingOut { get; } = new(new TechnicalDuration(60_000), JobStatus.TimedOut);
}

/// <summary>
/// A job whose latency, outcome and cancellation are scripted against an injected technical time source. It starts when it is created. It holds no
/// game time and has no entry point to the clock.
/// </summary>
public sealed class ScriptedAwaitedJob : IAwaitedJob
{
    private readonly ITechnicalTimeSource _time;
    private readonly TechnicalInstant _started;
    private readonly LatencySchedule _schedule;
    private bool _cancelled;

    public ScriptedAwaitedJob(JobStamp stamp, bool awaited, LatencySchedule schedule, ITechnicalTimeSource time)
    {
        ArgumentNullException.ThrowIfNull(stamp);
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(time);
        Stamp = stamp;
        Awaited = awaited;
        _schedule = schedule;
        _time = time;
        _started = time.Now;
    }

    public JobStamp Stamp { get; }

    public bool Awaited { get; }

    /// <summary>The technical time since the job started, read from the injected source. It keeps growing after the job ended.</summary>
    public TechnicalDuration Elapsed => _time.Now.ElapsedSince(_started);

    public JobStatus Status
    {
        get
        {
            if (_cancelled)
            {
                return JobStatus.Cancelled;
            }

            return Elapsed >= _schedule.Latency ? _schedule.Outcome : JobStatus.Pending;
        }
    }

    public void Cancel()
    {
        if (Status == JobStatus.Pending)
        {
            _cancelled = true;
        }
    }
}

/// <summary>Records every advance that a clock host or a test passes to it. It never changes or invents game time.</summary>
public sealed class RecordingGameTimeSink : IGameTimeSink
{
    private readonly List<GameTimeAdvance> _advances = [];

    public IReadOnlyList<GameTimeAdvance> Advances => _advances;

    public long TotalMilliseconds => _advances.Sum(a => a.Milliseconds);

    public void Advance(GameTimeAdvance advance) => _advances.Add(advance);
}
