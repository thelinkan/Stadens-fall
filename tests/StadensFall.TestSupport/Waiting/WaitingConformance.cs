using System.Globalization;
using StadensFall.Application.Commands;
using StadensFall.Application.Waiting;
using StadensFall.Core.Identity;

namespace StadensFall.TestSupport.Waiting;

// Policy conformance template for technical waiting (task 2.22, Property 15, R41.5, R57.6; design section 3 and the Testing Strategy "awaited-response
// time conformance template"). One Player trace (declared durations and jobs) is replayed under several latency profiles. A conforming policy gives
// identical game-time advances under every profile, because the advance may depend only on the activity's declared duration (R57.5) and never on
// technical elapsed time. The template talks to the system under test only through WaitingReplay, so the integration re-runs (3.16 real job queue,
// 6.19 real World_Clock, 7.11 integrated slice) reuse the traces, profiles and checks and supply their own replay function.

/// <summary>One job of a trace. <see cref="Key"/> identifies it across replays, so a latency profile gives the same job the same schedule in every variant of a trace.</summary>
/// <param name="Key">Unique within the trace.</param>
/// <param name="Awaited">True when the Player waits for this job, false for background work.</param>
/// <param name="CancelAtStep">The step at whose start (after job creation) cancellation is requested, or -1 for never.</param>
public sealed record TraceJob(int Key, bool Awaited, int CancelAtStep)
{
    public override string ToString() => $"{(Awaited ? "awaited" : "background")}#{Key.ToString(CultureInfo.InvariantCulture)}" +
        (CancelAtStep >= 0 ? $"/cancel@{CancelAtStep.ToString(CultureInfo.InvariantCulture)}" : string.Empty);
}

/// <summary>One step of Player activity: the game time its explicit duration rule declares (R57.5) and the jobs that start in it.</summary>
public sealed record TraceStep(GameTimeAdvance Declared, IReadOnlyList<TraceJob> NewJobs)
{
    public override string ToString() => $"[declared {Declared.Milliseconds.ToString(CultureInfo.InvariantCulture)}ms; jobs {string.Join(",", NewJobs)}]";
}

/// <summary>A fixed trace of Player activity. It contains no technical time: latency belongs to the <see cref="LatencyProfile"/>.</summary>
public sealed record WaitingTrace(IReadOnlyList<TraceStep> Steps)
{
    /// <summary>The same trace without its background jobs (their keys are not reused, so schedules of the remaining jobs do not change).</summary>
    public WaitingTrace WithoutBackgroundJobs() =>
        new(Steps.Select(s => new TraceStep(s.Declared, s.NewJobs.Where(j => j.Awaited).ToList())).ToList());

    public override string ToString() => string.Join(" ", Steps);
}

/// <summary>
/// How slow the technical side is: the schedule of each job (by key) and the technical time that passes in each step. Both cycle when the trace is
/// longer than the lists.
/// </summary>
public sealed record LatencyProfile(string Name, IReadOnlyList<LatencySchedule> Schedules, IReadOnlyList<TechnicalDuration> StepElapsed)
{
    public LatencySchedule ScheduleFor(int jobKey) => Schedules[jobKey % Schedules.Count];

    public TechnicalDuration ElapsedFor(int step) => StepElapsed[step % StepElapsed.Count];

    public override string ToString() =>
        $"{Name}(schedules {string.Join(",", Schedules.Select(s => $"{s.Latency.Milliseconds.ToString(CultureInfo.InvariantCulture)}ms->{s.Outcome}"))}; step elapsed {string.Join(",", StepElapsed.Select(e => e.Milliseconds.ToString(CultureInfo.InvariantCulture)))}ms)";
}

/// <summary>What one replay observed, one entry per step unless stated otherwise.</summary>
/// <param name="AdvancesMs">The game-time advance recorded in the sink for each step.</param>
/// <param name="States">The await state published for each step.</param>
/// <param name="FinalStatuses">The final status of each job, in creation order.</param>
public sealed record ReplayResult(IReadOnlyList<long> AdvancesMs, IReadOnlyList<AwaitState> States, IReadOnlyList<JobStatus> FinalStatuses)
{
    public long TotalMs => AdvancesMs.Sum();
}

/// <summary>Replays a trace under a latency profile with a policy and reports what was recorded. The scripted replay is <see cref="WaitingConformance.ScriptedReplay"/>.</summary>
public delegate ReplayResult WaitingReplay(WaitingTrace trace, LatencyProfile profile, IAwaitedResponseTimePolicy policy);

public static class WaitingConformance
{
    private static readonly JobStamp Stamp = new(
        new SessionToken(Guid.Parse("44444444-4444-4444-4444-444444444444")),
        EntityId.Authored(EntityKind.Mystery, AuthoredId.Parse("test:mystery/waiting").Value),
        1);

    /// <summary>Fast, slow, failing, timing out and a mixed profile. Their step elapsed times differ from profile to profile on purpose.</summary>
    public static IReadOnlyList<LatencyProfile> StandardProfiles { get; } =
    [
        new("fast", [LatencySchedule.Fast], [new TechnicalDuration(10)]),
        new("slow", [LatencySchedule.Slow], [new TechnicalDuration(90_000)]),
        new("failing", [LatencySchedule.Failing], [new TechnicalDuration(200)]),
        new("timing-out", [LatencySchedule.TimingOut], [new TechnicalDuration(61_000)]),
        new(
            "mixed",
            [LatencySchedule.Fast, LatencySchedule.Slow, LatencySchedule.Failing, LatencySchedule.TimingOut],
            [new TechnicalDuration(1), new TechnicalDuration(150_000), new TechnicalDuration(7), new TechnicalDuration(60_001)]),
    ];

    /// <summary>
    /// The replay of the contract level: scripted jobs on a virtual technical clock, the policy asked once per step and the answer recorded in a
    /// <see cref="RecordingGameTimeSink"/>. Order per step: start the new jobs, request the cancellations of this step, let the technical time of the step
    /// pass, publish the combined await state, ask the policy.
    /// </summary>
    public static ReplayResult ScriptedReplay(WaitingTrace trace, LatencyProfile profile, IAwaitedResponseTimePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(trace);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(policy);

        var time = new VirtualTechnicalTimeSource();
        var sink = new RecordingGameTimeSink();
        var jobs = new List<(TraceJob Spec, ScriptedAwaitedJob Job)>();
        var states = new List<AwaitState>();

        for (var step = 0; step < trace.Steps.Count; step++)
        {
            foreach (var spec in trace.Steps[step].NewJobs)
            {
                jobs.Add((spec, new ScriptedAwaitedJob(Stamp, spec.Awaited, profile.ScheduleFor(spec.Key), time)));
            }

            foreach (var (spec, job) in jobs)
            {
                if (spec.CancelAtStep == step)
                {
                    job.Cancel();
                }
            }

            var elapsed = profile.ElapsedFor(step);
            time.Advance(elapsed);
            var state = AwaitStates.Of(jobs.Select(j => (IAwaitedJob)j.Job));
            states.Add(state);
            sink.Advance(policy.AdvanceFor(state, elapsed, trace.Steps[step].Declared));
        }

        return new ReplayResult(
            sink.Advances.Select(a => a.Milliseconds).ToList(),
            states,
            jobs.Select(j => j.Job.Status).ToList());
    }

    /// <summary>
    /// The conformance check: the trace replayed under every profile gives the same game-time advances as under the first profile. Returns null when it
    /// does and otherwise a description of the first difference.
    /// </summary>
    public static string? CheckReplayInvariance(WaitingTrace trace, IReadOnlyList<LatencyProfile> profiles, IAwaitedResponseTimePolicy policy, WaitingReplay replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        var reference = replay(trace, profiles[0], policy);
        foreach (var profile in profiles.Skip(1))
        {
            var other = replay(trace, profile, policy);
            if (!reference.AdvancesMs.SequenceEqual(other.AdvancesMs))
            {
                return $"advances differ between {profiles[0].Name} [{string.Join(",", reference.AdvancesMs)}] and {profile.Name} [{string.Join(",", other.AdvancesMs)}]";
            }
        }

        return null;
    }
}

/// <summary>Test-only policy: the advance is the declared duration of the activity (R57.5), whatever the state and the technical time.</summary>
public sealed class DeclaredDurationOnlyTestPolicy : IAwaitedResponseTimePolicy
{
    public GameTimeAdvance AdvanceFor(AwaitState state, TechnicalDuration elapsed, GameTimeAdvance declaredDuration) => declaredDuration;
}

/// <summary>Test-only policy: the declared duration, at most <see cref="CapMilliseconds"/>. A function of the declared duration alone.</summary>
public sealed class CappedDeclaredDurationTestPolicy(long capMilliseconds) : IAwaitedResponseTimePolicy
{
    public long CapMilliseconds { get; } = capMilliseconds;

    public GameTimeAdvance AdvanceFor(AwaitState state, TechnicalDuration elapsed, GameTimeAdvance declaredDuration) =>
        new(Math.Min(declaredDuration.Milliseconds, CapMilliseconds));
}

/// <summary>
/// NON-CONFORMING test-only policy. It adds the technical elapsed time to the declared duration, which is exactly what Property 15 forbids. It exists only
/// so that tests can show that the conformance template detects such a policy. It is not a candidate for OD-14a and must never be used outside tests.
/// </summary>
public sealed class ElapsedUsingNonConformingTestPolicy : IAwaitedResponseTimePolicy
{
    public GameTimeAdvance AdvanceFor(AwaitState state, TechnicalDuration elapsed, GameTimeAdvance declaredDuration) =>
        new(declaredDuration.Milliseconds + elapsed.Milliseconds);
}
