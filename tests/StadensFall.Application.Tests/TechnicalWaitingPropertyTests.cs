using System.Globalization;
using CsCheck;
using StadensFall.Application.Waiting;
using StadensFall.TestSupport.Waiting;
using Xunit;

namespace StadensFall.Application.Tests;

/// <summary>
/// Task 2.22, Property 15 at contract level, through the real contract (<see cref="AwaitStates"/>, <see cref="IAwaitedResponseTimePolicy"/>) and the scripted jobs of
/// task 2.21. Nothing is mocked. The conformance template itself (traces, latency profiles, replay and invariance check) is in
/// <c>StadensFall.TestSupport.Waiting.WaitingConformance</c> so that the integration re-runs reuse it: 3.16 (real job queue), 6.19 (real World_Clock) and 7.11
/// (integrated slice) pass their own <see cref="WaitingReplay"/> and keep the traces, profiles, oracle and checks.
/// <para>
/// <b>Method.</b> A property takes one integer seed and builds a trace and a latency profile from it, so the seed and the scenario are printed on a failure (CsCheck prints
/// its own seed too). The oracle is independent of the code under test: it computes the expected advance of each step from the declared durations and the policy's
/// documented rule alone, never from technical time, job states or the replay. No policy is chosen for OD-14a: the policies other than the null policy are test-only
/// reference policies that respect the contract, and one deliberately non-conforming policy shows that the template has teeth.
/// </para>
/// </summary>
public class TechnicalWaitingPropertyTests
{
    private const int Iterations = 150;
    private const long Cap = 600_000;

    private static string Num(long value) => value.ToString(CultureInfo.InvariantCulture);

    // ---- generators (deterministic from the seed) ----

    private static WaitingTrace TraceOf(int seed)
    {
        var random = new Random(seed);
        var stepCount = random.Next(1, 9);
        var key = 0;
        var steps = new List<TraceStep>();
        for (var step = 0; step < stepCount; step++)
        {
            var declared = random.Next(3) == 0 ? 0 : random.NextInt64(0, 3_600_001);
            var jobs = new List<TraceJob>();
            var jobCount = random.Next(0, 4);
            for (var j = 0; j < jobCount; j++)
            {
                var cancelAt = random.Next(4) == 0 ? random.Next(step, stepCount) : -1;
                jobs.Add(new TraceJob(key++, random.Next(2) == 0, cancelAt));
            }

            steps.Add(new TraceStep(new GameTimeAdvance(declared), jobs));
        }

        return new WaitingTrace(steps);
    }

    private static LatencyProfile ProfileOf(int seed)
    {
        var random = new Random(seed ^ 0x5bd1e995);
        var schedules = new List<LatencySchedule>();
        for (var i = random.Next(1, 5); i > 0; i--)
        {
            var outcome = random.Next(3) switch { 0 => JobStatus.Completed, 1 => JobStatus.Failed, _ => JobStatus.TimedOut };
            schedules.Add(new LatencySchedule(new TechnicalDuration(random.NextInt64(0, 200_001)), outcome));
        }

        var elapsed = new List<TechnicalDuration>();
        for (var i = random.Next(1, 5); i > 0; i--)
        {
            elapsed.Add(new TechnicalDuration(random.NextInt64(0, 300_001)));
        }

        return new LatencyProfile("random", schedules, elapsed);
    }

    private static IReadOnlyList<LatencyProfile> ProfilesOf(int seed) => [.. WaitingConformance.StandardProfiles, ProfileOf(seed)];

    // ---- independent oracle ----

    private enum PolicyKind
    {
        Null,
        DeclaredOnly,
        CappedDeclared,
    }

    private static IAwaitedResponseTimePolicy PolicyOf(PolicyKind kind) => kind switch
    {
        PolicyKind.Null => NullAwaitedResponseTimePolicy.Instance,
        PolicyKind.DeclaredOnly => new DeclaredDurationOnlyTestPolicy(),
        _ => new CappedDeclaredDurationTestPolicy(Cap),
    };

    /// <summary>The expected advance of each step, from the declared durations and the policy's rule alone.</summary>
    private static List<long> Oracle(WaitingTrace trace, PolicyKind kind) =>
        trace.Steps.Select(s => kind switch
        {
            PolicyKind.Null => 0L,
            PolicyKind.DeclaredOnly => s.Declared.Milliseconds,
            _ => Math.Min(s.Declared.Milliseconds, Cap),
        }).ToList();

    // ---- checks ----

    private static string? CheckRecordedAdvanceEqualsOracle(int seed)
    {
        var trace = TraceOf(seed);
        foreach (var profile in ProfilesOf(seed))
        {
            foreach (var kind in Enum.GetValues<PolicyKind>())
            {
                var result = WaitingConformance.ScriptedReplay(trace, profile, PolicyOf(kind));
                var expected = Oracle(trace, kind);
                if (!result.AdvancesMs.SequenceEqual(expected))
                {
                    return $"{kind} under {profile}: recorded [{string.Join(",", result.AdvancesMs)}] but the oracle gives [{string.Join(",", expected)}]";
                }

                if (result.TotalMs != expected.Sum())
                {
                    return $"{kind} under {profile}: total {Num(result.TotalMs)} but the oracle gives {Num(expected.Sum())}";
                }

                if (kind == PolicyKind.Null && result.TotalMs != 0)
                {
                    return $"the null policy recorded {Num(result.TotalMs)}ms under {profile}";
                }
            }
        }

        return null;
    }

    private static string? CheckReplayInvarianceForConformingPolicies(int seed)
    {
        var trace = TraceOf(seed);
        var profiles = ProfilesOf(seed);
        foreach (var kind in Enum.GetValues<PolicyKind>())
        {
            var failure = WaitingConformance.CheckReplayInvariance(trace, profiles, PolicyOf(kind), WaitingConformance.ScriptedReplay);
            if (failure is not null)
            {
                return $"{kind}: {failure}";
            }
        }

        return null;
    }

    /// <summary>The template must report the non-conforming policy for every trace (every step has a different technical elapsed time under the standard profiles).</summary>
    private static string? CheckTemplateDetectsTheNonConformingPolicy(int seed)
    {
        var trace = TraceOf(seed);
        var failure = WaitingConformance.CheckReplayInvariance(
            trace, WaitingConformance.StandardProfiles, new ElapsedUsingNonConformingTestPolicy(), WaitingConformance.ScriptedReplay);
        return failure is null ? "the template did not detect a policy that adds technical elapsed time" : null;
    }

    private static string? CheckBackgroundJobsChangeNothing(int seed)
    {
        var trace = TraceOf(seed);
        var awaitedOnly = trace.WithoutBackgroundJobs();
        foreach (var profile in ProfilesOf(seed))
        {
            foreach (var kind in Enum.GetValues<PolicyKind>())
            {
                var full = WaitingConformance.ScriptedReplay(trace, profile, PolicyOf(kind));
                var stripped = WaitingConformance.ScriptedReplay(awaitedOnly, profile, PolicyOf(kind));
                if (!full.States.SequenceEqual(stripped.States))
                {
                    return $"{kind} under {profile}: background jobs changed the await states [{string.Join(",", full.States)}] vs [{string.Join(",", stripped.States)}]";
                }

                if (!full.AdvancesMs.SequenceEqual(stripped.AdvancesMs))
                {
                    return $"{kind} under {profile}: background jobs changed the advances [{string.Join(",", full.AdvancesMs)}] vs [{string.Join(",", stripped.AdvancesMs)}]";
                }
            }

            // A trace of background work alone is never awaiting.
            var backgroundOnly = new WaitingTrace(trace.Steps
                .Select(s => new TraceStep(s.Declared, s.NewJobs.Select(j => j with { Awaited = false }).ToList())).ToList());
            var background = WaitingConformance.ScriptedReplay(backgroundOnly, profile, NullAwaitedResponseTimePolicy.Instance);
            if (background.States.Any(s => s != AwaitState.None))
            {
                return $"background jobs alone produced an awaiting state under {profile}: [{string.Join(",", background.States)}]";
            }
        }

        return null;
    }

    private static string Describe(int seed) => $"trace {TraceOf(seed)}; profile {ProfileOf(seed)}";

    // ---- properties ----

    /// <summary>
    /// Feature: stadens-fall, Property 15: Technical waiting adds no game time.
    /// **Validates: Requirements R41.5, R57.6**
    /// For generated traces (declared durations, awaited and background jobs, cancellation) under the standard and a random latency profile, the game time recorded in the
    /// sink equals the independent oracle that uses the declared durations only: zero for the null policy, the declared duration for the declared-only reference policy and
    /// the capped declared duration for the capped one.
    /// </summary>
    [Fact]
    public void Property_15_the_recorded_game_time_equals_the_oracle_from_declared_durations_and_never_from_technical_elapsed_time()
    {
        Gen.Int.Sample(
            seed => CheckRecordedAdvanceEqualsOracle(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {Describe(seed)} => {CheckRecordedAdvanceEqualsOracle(seed)}");
    }

    /// <summary>
    /// Feature: stadens-fall, Property 15: Technical waiting adds no game time.
    /// **Validates: Requirements R41.5, R57.6**
    /// Conformance template (metamorphic): one trace replayed under fast, slow, failing, timing-out, mixed and a random latency profile gives identical recorded advances
    /// for the null policy and for the conforming reference policies.
    /// </summary>
    [Fact]
    public void Property_15_the_same_trace_replayed_under_several_latency_profiles_records_identical_advances()
    {
        Gen.Int.Sample(
            seed => CheckReplayInvarianceForConformingPolicies(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {Describe(seed)} => {CheckReplayInvarianceForConformingPolicies(seed)}");
    }

    /// <summary>
    /// Feature: stadens-fall, Property 15: Technical waiting adds no game time.
    /// **Validates: Requirements R41.5, R57.6**
    /// The template has teeth: a deliberately non-conforming, test-only policy that adds the technical elapsed time is reported for every generated trace.
    /// </summary>
    [Fact]
    public void Property_15_the_conformance_template_detects_a_policy_that_uses_technical_elapsed_time()
    {
        Gen.Int.Sample(
            seed => CheckTemplateDetectsTheNonConformingPolicy(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {Describe(seed)} => {CheckTemplateDetectsTheNonConformingPolicy(seed)}");
    }

    /// <summary>
    /// Feature: stadens-fall, Property 15: Technical waiting adds no game time.
    /// **Validates: Requirements R41.5, R57.6**
    /// Pending background jobs never change the await state or the advance: removing every background job from a trace changes neither, and background jobs alone never
    /// produce an awaiting state (R57.7).
    /// </summary>
    [Fact]
    public void Property_15_background_jobs_never_change_the_await_state_or_the_advance()
    {
        Gen.Int.Sample(
            seed => CheckBackgroundJobsChangeNothing(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {Describe(seed)} => {CheckBackgroundJobsChangeNothing(seed)}");
    }

    // ---- fixed examples ----

    private static readonly WaitingTrace OneAwaitedJob = new(
    [
        new TraceStep(new GameTimeAdvance(60_000), [new TraceJob(0, true, -1)]),
        new TraceStep(new GameTimeAdvance(0), []),
        new TraceStep(new GameTimeAdvance(30_000), []),
    ]);

    [Fact]
    public void A_fixed_trace_shows_different_job_outcomes_and_states_under_the_profiles_but_the_same_advances()
    {
        var policy = new DeclaredDurationOnlyTestPolicy();
        var fast = WaitingConformance.ScriptedReplay(OneAwaitedJob, WaitingConformance.StandardProfiles[0], policy);
        var slow = WaitingConformance.ScriptedReplay(OneAwaitedJob, WaitingConformance.StandardProfiles[1], policy);

        // The technical side really differs. The fast profile passes 10ms per step against a 50ms job, so the job is still awaited after three steps. The slow profile
        // passes 90s per step against a 120s job, so the job completes in step 1.
        Assert.Equal([AwaitState.AwaitingPlayerFacingResponse, AwaitState.AwaitingPlayerFacingResponse, AwaitState.AwaitingPlayerFacingResponse], fast.States);
        Assert.Equal([AwaitState.AwaitingPlayerFacingResponse, AwaitState.None, AwaitState.None], slow.States);
        Assert.Equal([JobStatus.Pending], fast.FinalStatuses);
        Assert.Equal([JobStatus.Completed], slow.FinalStatuses);

        // The recorded game time does not.
        Assert.Equal([60_000L, 0L, 30_000L], fast.AdvancesMs);
        Assert.Equal(fast.AdvancesMs, slow.AdvancesMs);
        Assert.Null(WaitingConformance.CheckReplayInvariance(OneAwaitedJob, WaitingConformance.StandardProfiles, policy, WaitingConformance.ScriptedReplay));
    }

    [Fact]
    public void A_fixed_trace_with_a_cancelled_job_and_the_null_policy_records_zero_under_every_profile()
    {
        var trace = new WaitingTrace(
        [
            new TraceStep(new GameTimeAdvance(5_000), [new TraceJob(0, true, 1), new TraceJob(1, false, -1)]),
            new TraceStep(new GameTimeAdvance(7_000), []),
        ]);

        foreach (var profile in WaitingConformance.StandardProfiles)
        {
            var result = WaitingConformance.ScriptedReplay(trace, profile, NullAwaitedResponseTimePolicy.Instance);
            Assert.Equal([0L, 0L], result.AdvancesMs);
            Assert.Equal(0, result.TotalMs);
        }
    }

    [Fact]
    public void The_non_conforming_test_policy_is_reported_with_the_first_differing_profile()
    {
        var failure = WaitingConformance.CheckReplayInvariance(
            OneAwaitedJob, WaitingConformance.StandardProfiles, new ElapsedUsingNonConformingTestPolicy(), WaitingConformance.ScriptedReplay);
        Assert.NotNull(failure);
        Assert.Contains("fast", failure, StringComparison.Ordinal);
        Assert.Contains("slow", failure, StringComparison.Ordinal);
    }
}
