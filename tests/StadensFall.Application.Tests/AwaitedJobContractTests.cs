using System.Reflection;
using StadensFall.Application.Commands;
using StadensFall.Application.Waiting;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.TestSupport.Waiting;
using Xunit;

namespace StadensFall.Application.Tests;

/// <summary>Task 2.21: the awaited-job and time-policy contract, its scripted implementation and the separation of technical time from game time. Requirements R16.6, R41.1, R41.5, R57.6, R57.7, R57.9.</summary>
public class AwaitedJobContractTests
{
    private static readonly SessionToken Session = new(Guid.Parse("22222222-2222-2222-2222-222222222222"));
    private static readonly EntityId CaseOne = EntityId.Authored(EntityKind.Mystery, AuthoredId.Parse("test:mystery/one").Value);
    private static readonly EntityId CaseTwo = EntityId.Authored(EntityKind.Mystery, AuthoredId.Parse("test:mystery/two").Value);

    private static JobStamp Stamp(long version = 1) => new(Session, CaseOne, version);

    private static TechnicalDuration Ms(long value) => new(value);

    // ---- JobStamp (R16.6, R41.4) ----

    [Fact]
    public void JobStamp_rejects_a_case_that_is_not_a_mystery_and_a_negative_context_version()
    {
        var person = EntityId.Authored(EntityKind.Person, AuthoredId.Parse("test:person/a").Value);
        Assert.Throws<ArgumentException>(() => new JobStamp(Session, person, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JobStamp(Session, CaseOne, -1));
    }

    [Fact]
    public void JobStamp_matches_only_the_same_session_case_and_context_version()
    {
        var stamp = Stamp(3);
        Assert.True(stamp.Matches(new JobStamp(Session, CaseOne, 3)));
        Assert.False(stamp.Matches(new JobStamp(new SessionToken(Guid.Parse("33333333-3333-3333-3333-333333333333")), CaseOne, 3)));
        Assert.False(stamp.Matches(new JobStamp(Session, CaseTwo, 3)));
        Assert.False(stamp.Matches(new JobStamp(Session, CaseOne, 4)));
    }

    // ---- values ----

    [Fact]
    public void Durations_are_never_negative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TechnicalDuration(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameTimeAdvance(-1));
        Assert.Equal(0, TechnicalDuration.Zero.Milliseconds);
        Assert.Equal(0, GameTimeAdvance.Zero.Milliseconds);
        Assert.Equal(new TechnicalDuration(40), new TechnicalInstant(140).ElapsedSince(new TechnicalInstant(100)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TechnicalInstant(100).ElapsedSince(new TechnicalInstant(140)));
    }

    // ---- AwaitState (design section 3, R57.7) ----

    [Fact]
    public void Only_a_pending_awaited_job_gives_AwaitingPlayerFacingResponse()
    {
        var time = new VirtualTechnicalTimeSource();
        var awaited = new ScriptedAwaitedJob(Stamp(), true, LatencySchedule.Fast, time);
        var background = new ScriptedAwaitedJob(Stamp(), false, LatencySchedule.Slow, time);

        Assert.Equal(AwaitState.AwaitingPlayerFacingResponse, AwaitStates.Of(awaited));
        Assert.Equal(AwaitState.None, AwaitStates.Of(background));
        Assert.Equal(AwaitState.AwaitingPlayerFacingResponse, AwaitStates.Of([background, awaited]));
        Assert.Equal(AwaitState.None, AwaitStates.Of([background]));
        Assert.Equal(AwaitState.None, AwaitStates.Of(Array.Empty<IAwaitedJob>()));

        time.Advance(Ms(50));
        Assert.Equal(JobStatus.Completed, awaited.Status);
        Assert.Equal(AwaitState.None, AwaitStates.Of(awaited));
        Assert.Equal(AwaitState.None, AwaitStates.Of([background, awaited]));
    }

    // ---- ScriptedAwaitedJob ----

    [Theory]
    [InlineData(49, JobStatus.Pending)]
    [InlineData(50, JobStatus.Completed)]
    [InlineData(5_000, JobStatus.Completed)]
    public void A_fast_schedule_completes_at_its_latency_and_not_before(long elapsedMs, JobStatus expected)
    {
        var time = new VirtualTechnicalTimeSource();
        var job = new ScriptedAwaitedJob(Stamp(), true, LatencySchedule.Fast, time);
        time.Advance(Ms(elapsedMs));
        Assert.Equal(expected, job.Status);
    }

    [Fact]
    public void A_slow_schedule_stays_pending_for_a_long_technical_time()
    {
        var time = new VirtualTechnicalTimeSource();
        var job = new ScriptedAwaitedJob(Stamp(), true, LatencySchedule.Slow, time);
        time.Advance(Ms(119_999));
        Assert.Equal(JobStatus.Pending, job.Status);
        time.Advance(Ms(1));
        Assert.Equal(JobStatus.Completed, job.Status);
    }

    [Fact]
    public void A_failing_and_a_timing_out_schedule_end_as_failed_and_timed_out_and_never_as_completed()
    {
        var time = new VirtualTechnicalTimeSource();
        var failing = new ScriptedAwaitedJob(Stamp(), true, LatencySchedule.Failing, time);
        var timingOut = new ScriptedAwaitedJob(Stamp(), true, LatencySchedule.TimingOut, time);
        time.Advance(Ms(1_000_000));
        Assert.Equal(JobStatus.Failed, failing.Status);
        Assert.Equal(JobStatus.TimedOut, timingOut.Status);
    }

    [Fact]
    public void Cancelling_a_pending_job_ends_it_as_cancelled_for_good_and_cancelling_an_ended_job_changes_nothing()
    {
        var time = new VirtualTechnicalTimeSource();
        var pending = new ScriptedAwaitedJob(Stamp(), true, LatencySchedule.Fast, time);
        var ended = new ScriptedAwaitedJob(Stamp(), true, LatencySchedule.Fast, time);
        time.Advance(Ms(10));
        pending.Cancel();
        time.Advance(Ms(100));
        ended.Cancel();

        Assert.Equal(JobStatus.Cancelled, pending.Status);
        Assert.Equal(JobStatus.Completed, ended.Status);
        Assert.Equal(AwaitState.None, AwaitStates.Of(pending));
    }

    [Fact]
    public void A_schedule_cannot_end_as_pending_or_cancelled()
    {
        Assert.Throws<ArgumentException>(() => new LatencySchedule(Ms(1), JobStatus.Pending));
        Assert.Throws<ArgumentException>(() => new LatencySchedule(Ms(1), JobStatus.Cancelled));
    }

    // ---- policy and sink (R57.6, R57.9) ----

    [Theory]
    [InlineData(AwaitState.None, 0, 0)]
    [InlineData(AwaitState.AwaitingPlayerFacingResponse, 0, 0)]
    [InlineData(AwaitState.AwaitingPlayerFacingResponse, 120_000, 0)]
    [InlineData(AwaitState.AwaitingPlayerFacingResponse, 50, 90_000)]
    [InlineData(AwaitState.None, 1_000_000, 90_000)]
    public void The_null_policy_adds_no_game_time_for_any_input(AwaitState state, long elapsedMs, long declaredMs)
    {
        var advance = NullAwaitedResponseTimePolicy.Instance.AdvanceFor(state, Ms(elapsedMs), new GameTimeAdvance(declaredMs));
        Assert.Equal(GameTimeAdvance.Zero, advance);
    }

    [Fact]
    public void Running_scripted_jobs_through_every_schedule_with_the_null_policy_records_no_game_time()
    {
        var time = new VirtualTechnicalTimeSource();
        var sink = new RecordingGameTimeSink();
        IAwaitedResponseTimePolicy policy = NullAwaitedResponseTimePolicy.Instance;
        LatencySchedule[] schedules = [LatencySchedule.Fast, LatencySchedule.Slow, LatencySchedule.Failing, LatencySchedule.TimingOut];
        var jobs = schedules.Select(s => new ScriptedAwaitedJob(Stamp(), true, s, time)).ToList();

        for (var step = 0; step < 10; step++)
        {
            time.Advance(Ms(20_000));
            sink.Advance(policy.AdvanceFor(AwaitStates.Of(jobs), Ms(20_000), GameTimeAdvance.Zero));
        }

        Assert.All(jobs, job => Assert.NotEqual(JobStatus.Pending, job.Status));
        Assert.Equal(10, sink.Advances.Count);
        Assert.Equal(0, sink.TotalMilliseconds);
    }

    [Fact]
    public void The_recording_sink_records_every_advance_in_order()
    {
        var sink = new RecordingGameTimeSink();
        sink.Advance(new GameTimeAdvance(5));
        sink.Advance(GameTimeAdvance.Zero);
        sink.Advance(new GameTimeAdvance(7));
        Assert.Equal([5L, 0L, 7L], sink.Advances.Select(a => a.Milliseconds));
        Assert.Equal(12, sink.TotalMilliseconds);
        Assert.Equal(new WorldInstant(1_012), new GameTimeAdvance(12).AddTo(new WorldInstant(1_000)));
    }
}

/// <summary>Technical time and game time are different types with no conversion between them (R57.6, R41.5).</summary>
public class TechnicalTimeSeparationTests
{
    private static readonly Type[] TechnicalTypes = [typeof(TechnicalDuration), typeof(TechnicalInstant)];
    private static readonly Type[] GameTypes = [typeof(WorldInstant), typeof(GameTimeAdvance)];

    private const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static IEnumerable<MethodBase> MethodsOf(Type type) =>
        type.GetMethods(AllMembers).Cast<MethodBase>().Concat(type.GetConstructors(AllMembers));

    private static bool Mentions(MethodBase method, IEnumerable<Type> types)
    {
        var used = method.GetParameters().Select(p => p.ParameterType).ToList();
        if (method is MethodInfo info)
        {
            used.Add(info.ReturnType);
        }

        return used.Any(t => types.Contains(t));
    }

    /// <summary>Conversion operators (implicit or explicit) that involve a technical type, in a type.</summary>
    internal static IEnumerable<string> ConversionsInvolvingTechnicalTypes(Type type) =>
        MethodsOf(type)
            .Where(m => m.Name is "op_Implicit" or "op_Explicit" && Mentions(m, TechnicalTypes))
            .Select(m => $"{type.Name}.{m.Name}");

    /// <summary>Members that take a technical type and give a game type, or the reverse, in a type.</summary>
    internal static IEnumerable<string> MixedMembers(Type type) =>
        MethodsOf(type)
            .Where(m => Mentions(m, TechnicalTypes) && Mentions(m, GameTypes))
            .Select(m => $"{type.Name}.{m.Name}");

    private sealed class Leaky
    {
        public static implicit operator Leaky(TechnicalDuration value) => new();

        public WorldInstant Convert(TechnicalInstant value) => default;
    }

    [Fact]
    public void The_scan_detects_a_conversion_and_a_mixed_member()
    {
        Assert.NotEmpty(ConversionsInvolvingTechnicalTypes(typeof(Leaky)));
        Assert.NotEmpty(MixedMembers(typeof(Leaky)));
    }

    [Fact]
    public void No_type_of_the_application_assembly_converts_technical_time_to_or_from_anything()
    {
        var offenders = typeof(ITechnicalTimeSource).Assembly.GetTypes()
            .Concat(TechnicalTypes).Concat(GameTypes)
            .Distinct()
            .SelectMany(ConversionsInvolvingTechnicalTypes)
            .ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public void Only_the_awaited_response_policy_has_members_that_take_technical_time_and_give_game_time()
    {
        var policyTypes = new[] { typeof(IAwaitedResponseTimePolicy), typeof(NullAwaitedResponseTimePolicy) };
        var offenders = typeof(ITechnicalTimeSource).Assembly.GetTypes()
            .Where(t => !policyTypes.Contains(t))
            .Concat(TechnicalTypes).Concat(GameTypes)
            .Distinct()
            .SelectMany(MixedMembers)
            .ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public void The_world_clock_exposes_no_technical_time_and_the_technical_source_exposes_no_game_time()
    {
        Assert.Empty(MixedMembers(typeof(IWorldClock)));
        Assert.DoesNotContain(typeof(IWorldClock).GetProperties(), p => TechnicalTypes.Contains(p.PropertyType));
        Assert.DoesNotContain(typeof(ITechnicalTimeSource).GetProperties(), p => GameTypes.Contains(p.PropertyType));
        Assert.DoesNotContain(typeof(IGameTimeSink).GetMethods(), m => Mentions(m, TechnicalTypes));
    }
}
