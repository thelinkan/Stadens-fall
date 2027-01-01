using CsCheck;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using Xunit;
using static StadensFall.Core.Tests.Disclosure;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.7, Property 2 in both directions (Owner clarification of 2026-12-22): knowledge is never granted by case data alone, and an authorised path does give it, recorded with its source.
/// **Validates: Requirements R9.7, R37.7, R38.6** (with R38.2, R38.4, R38.9 through the plan).
/// <para>
/// A seed generates up to ten steps on one person who starts with no authorised path: an authored assignment, a permitted-event grant, a recorded observation, a told statement by another
/// person (that the Player legitimately knows, or not), a Player claim, a Player accusation and an objective world change. After every step the REAL objects are compared with a model that is
/// written from the Owner clarification: <see cref="KnowledgeState"/> holds exactly the granted entries (kind and source recorded), <see cref="BeliefState"/> stays empty (hearing a statement
/// records only that it was made), the heard statements and claims are exactly the told ones, <see cref="WorldFacts"/> holds exactly the applied world changes, and the plan of the person
/// follows the model. The plan is checked for every proposition: a proposition that no path has reached is in no allowed meaning, and one that a path has reached is answerable with its source.
/// </para>
/// <para>
/// What is NOT implemented, and therefore not tested (recorded in the tracker, section "Task 3.7"): a defined transfer event as a mechanism (task 15.6, tested again by 15.7 and 6.4), a rule
/// that turns a recorded <see cref="Observation"/> into a <see cref="KnowledgeEntry"/> (none exists), and the resident's belief rules for what a told statement means to the listener (an open
/// Owner point). Only the grant primitive of a permitted event exists (<see cref="KnowledgeGrant.ByPermittedEvent"/>) and is tested as that.
/// </para>
/// </summary>
public sealed class KnowledgeAcquisitionPropertyTests
{
    private const int Iterations = 150;

    private enum StepKind
    {
        Assign,
        PermittedEvent,
        Observe,
        HearStatement,
        HearUnknownStatement,
        Claim,
        Accuse,
        WorldChange,
    }

    private sealed record Step(StepKind Kind, int Prop, bool Affirms, InformationSourceKind Source);

    private sealed record Grant(bool Affirms, InformationSourceKind Source, KnowledgeGrantKind Kind, EventId? Event);

    private static readonly StepKind[] Kinds = Enum.GetValues<StepKind>();
    private static readonly InformationSourceKind[] Sources = [InformationSourceKind.DirectObservation, InformationSourceKind.Communication, InformationSourceKind.AuthoredAssignment];

    private static string Obs(int p) => $"test:prop/d{p}";

    private static string? CheckAcquisition(int seed)
    {
        var r = new Rng(seed);
        var steps = Enumerable.Range(0, r.Next(1, 11)).Select(_ => new Step(r.Pick(Kinds), r.Next(PropCount), r.Chance(60), r.Pick(Sources))).ToList();

        var knowledge = new KnowledgeState(Subject);
        var beliefs = new BeliefState(Subject);
        var observations = new List<Observation>();
        var log = new StatementLog();
        var known = new PlayerKnownStatements();
        var heard = new HeardStatements();
        var claims = new HeardClaims();
        var facts = new WorldFacts();
        var session = new InterviewSession(Subject);
        var pni = new PermittedNarrativeInformation();
        for (var p = 0; p < PropCount; p++)
        {
            // a sincere report of the proposition (needs a holding) and an observation of it (needs an observation or a first-hand holding), each under its own topic
            Assert.True(pni.Add(new PniEntry(new PniEntryId(Info.Authored($"test:pni/r{p}")), Subject, P(p), AssertionMode.Report, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [A(p, true)])));
            Assert.True(pni.Add(new PniEntry(new PniEntryId(Info.Authored($"test:pni/o{p}")), Subject, P(p + PropCount), AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [A(p, true)])));
        }

        var profile = new PersonProfile(Subject.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);

        // the model, written from the Owner clarification
        var grants = new Dictionary<int, Grant>();
        var observed = new List<(int Prop, bool Affirms)>();
        var told = new HashSet<StatementId>();
        var claimCount = 0;
        var world = new Dictionary<int, bool>();

        for (var index = 0; index < steps.Count; index++)
        {
            var step = steps[index];
            switch (step.Kind)
            {
                case StepKind.Assign when !grants.ContainsKey(step.Prop):
                    knowledge.Grant(Info.Entry(A(step.Prop, step.Affirms), step.Source), KnowledgeGrant.ByAuthoredAssignment(Info.Authored($"test:assign/a{index}")));
                    grants[step.Prop] = new Grant(step.Affirms, step.Source, KnowledgeGrantKind.AuthoredAssignment, null);
                    break;
                case StepKind.PermittedEvent when !grants.ContainsKey(step.Prop):
                    var granting = Info.Event($"told{index}");
                    knowledge.Grant(Info.Entry(A(step.Prop, step.Affirms), InformationSourceKind.Communication), KnowledgeGrant.ByPermittedEvent(granting));
                    grants[step.Prop] = new Grant(step.Affirms, InformationSourceKind.Communication, KnowledgeGrantKind.PermittedEvent, granting);
                    break;
                case StepKind.Observe:
                    observations.Add(new Observation(Info.Obs($"o{index}"), Subject.Target, [A(step.Prop, step.Affirms)], Info.KnownTime(1000 + index), Certainty.Medium));
                    observed.Add((step.Prop, step.Affirms));
                    break;
                case StepKind.HearStatement:
                {
                    var statement = Info.Say(100 + index, Other, [A(step.Prop, step.Affirms)]);
                    log.Append(statement);
                    known.Learn(statement.Id);
                    var outcome = ConversationAcquisition.Acquire(session, Subject, statement.Id, known, log, heard, Info.At(5000 + index), Info.Event($"talk{index}").Identity);
                    if (outcome != AcquisitionOutcome.Acquired)
                    {
                        return $"step {index}: a statement that the Player knows was not recorded as heard ({outcome})";
                    }

                    told.Add(statement.Id);
                    break;
                }

                case StepKind.HearUnknownStatement:
                {
                    var statement = Info.Say(100 + index, Other, [A(step.Prop, step.Affirms)]);
                    log.Append(statement);
                    var outcome = ConversationAcquisition.Acquire(session, Subject, statement.Id, known, log, heard, Info.At(5000 + index));
                    if (outcome != AcquisitionOutcome.StatementNotKnown)
                    {
                        return $"step {index}: a statement that the Player does not know was told ({outcome})";
                    }

                    break;
                }

                case StepKind.Claim:
                case StepKind.Accuse:
                {
                    var unit = new QuestionUnit(0, $"{step.Kind} {index}", UnitIntent.Assertion, [], null, null, null);
                    if (ConversationAcquisition.RecordPlayerClaim(session, Subject, unit, claims, Info.At(7000 + index)) != ClaimRecordOutcome.Recorded)
                    {
                        return $"step {index}: a Player claim was not recorded as a claim";
                    }

                    claimCount++;
                    break;
                }

                case StepKind.WorldChange when !world.ContainsKey(step.Prop):
                    facts.Apply(Info.WorldEvent(Info.Event($"w{index}"), EventProvenance.Authored, Info.Set(P(step.Prop), step.Affirms)));
                    world[step.Prop] = step.Affirms;
                    break;
            }

            var failure = Verify(index, knowledge, beliefs, observations, log, heard, claims, facts, pni, profile, grants, observed, told, claimCount, world);
            if (failure is not null)
            {
                return failure;
            }
        }

        return null;
    }

    private static string? Verify(
        int index,
        KnowledgeState knowledge,
        BeliefState beliefs,
        List<Observation> observations,
        StatementLog log,
        HeardStatements heard,
        HeardClaims claims,
        WorldFacts facts,
        PermittedNarrativeInformation pni,
        PersonProfile profile,
        Dictionary<int, Grant> grants,
        List<(int Prop, bool Affirms)> observed,
        HashSet<StatementId> told,
        int claimCount,
        Dictionary<int, bool> world)
    {
        // knowledge: exactly the authorised grants, each recorded with its source and its grant kind
        if (knowledge.Entries.Count != grants.Count)
        {
            return $"after step {index}: {knowledge.Entries.Count} knowledge entries, but {grants.Count} authorised grants";
        }

        foreach (var (prop, grant) in grants)
        {
            var entry = knowledge.For(P(prop)).SingleOrDefault();
            if (entry is null || entry.Information.Content != A(prop, grant.Affirms) || entry.Information.Source.Kind != grant.Source || entry.Grant.Kind != grant.Kind || !Equals(entry.Grant.PermittedEvent, grant.Event))
            {
                return $"after step {index}: the knowledge entry of {Obs(prop)} is not the granted one with its source";
            }
        }

        // learning that someone said something is never a belief, a knowledge entry or an objective fact
        if (beliefs.Entries.Count != 0)
        {
            return $"after step {index}: a belief was acquired through a path that records only that something was said";
        }

        var heardNow = heard.For(Subject);
        if (heardNow.Length != told.Count || heardNow.Any(h => !told.Contains(h.Statement) || !h.Speaker.Equals(Other) || h.Source.Kind != InformationSourceKind.Communication || h.Source.ObtainedAt is Known<StadensFall.Core.Time.TimeKnown>.Unknown))
        {
            return $"after step {index}: the heard statements are not exactly the told ones with their source";
        }

        if (claims.For(Subject).Length != claimCount)
        {
            return $"after step {index}: the heard claims are not exactly the Player's claims";
        }

        for (var p = 0; p < PropCount; p++)
        {
            var expectedTruth = world.TryGetValue(p, out var truth) ? Known.Of(truth) : Known.Unknown<bool>();
            if (!facts.Truth(P(p)).Equals(expectedTruth))
            {
                return $"after step {index}: the objective truth of {Obs(p)} changed through something other than a world change";
            }

            if (knowledge.Holds(P(p)) != grants.ContainsKey(p))
            {
                return $"after step {index}: knowledge of {Obs(p)} does not follow the authorised grants";
            }
        }

        // the plan: every proposition that no path reached is in no allowed meaning, and one that a path reached is answerable with its source
        var holdings = new IntervieweeHoldings(profile, knowledge, beliefs, observations, log, pni);
        for (var p = 0; p < PropCount; p++)
        {
            var reported = ResponsePlanner.PlanTopic(holdings, P(p));
            grants.TryGetValue(p, out var granted);
            var grantedAffirm = granted is { Affirms: true };
            if (grantedAffirm)
            {
                var assertion = reported as ResponseMeaning.Assert;
                var basis = assertion?.Basis.SingleOrDefault();
                if (assertion is null || assertion.Content.Length != 1 || assertion.Content[0] != A(p, true) || basis is null || basis.HeldAs != HeldAs.Knowledge || basis.Source != granted!.Source)
                {
                    return $"after step {index}: {Obs(p)} was reached by a path but is not answerable as knowledge with its source";
                }
            }
            else if (reported is not ResponseMeaning.NoContent { Reason: NoContentReason.InconsistentEntry })
            {
                return $"after step {index}: {Obs(p)} was reached by no path (or contradicts the grant) but the plan is {reported}";
            }

            var seen = ResponsePlanner.PlanTopic(holdings, P(p + PropCount));
            var observedAffirm = observed.Contains((p, true));
            var firstHand = grantedAffirm && granted!.Source == InformationSourceKind.DirectObservation;
            if (observedAffirm || firstHand)
            {
                var assertion = seen as ResponseMeaning.Assert;
                var basis = assertion?.Basis.SingleOrDefault();
                if (assertion is null || basis is null || basis.Mode != AssertionMode.Observation || (basis.ObservedAt is not null) != observedAffirm)
                {
                    return $"after step {index}: the observation of {Obs(p)} is not answerable as an observation with its time";
                }

                // an observation alone is not knowledge: it is held as knowledge only when an authorised grant holds the same assertion
                if ((basis.HeldAs == HeldAs.Knowledge) != grantedAffirm)
                {
                    return $"after step {index}: an observation alone must not be reported as knowledge (HeldAs {basis.HeldAs})";
                }
            }
            else if (seen is not ResponseMeaning.NoContent { Reason: NoContentReason.InconsistentEntry })
            {
                return $"after step {index}: {Obs(p)} was observed by no one and held first-hand by no one, but the plan is {seen}";
            }

            // nothing is ever asserted about a proposition without an authorised path, whatever the topic
            var reached = grants.ContainsKey(p) || observed.Any(o => o.Prop == p);
            foreach (var meaning in new[] { reported, seen })
            {
                if (!reached && meaning is ResponseMeaning.Assert)
                {
                    return $"after step {index}: {Obs(p)} appears in a plan for a person with no authorised path to it";
                }
            }
        }

        return null;
    }

    /// <summary>Feature: stadens-fall, Property 2. **Validates: Requirements R9.7, R37.7, R38.6**</summary>
    [Fact]
    public void Property_2_knowledge_follows_only_authorised_paths_and_every_authorised_path_records_its_source()
    {
        Gen.Int.Sample(seed => CheckAcquisition(seed) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckAcquisition(seed)}");
    }

    /// <summary>Feature: stadens-fall, Property 2. Generator coverage over fixed seeds: every kind of step, and the same person before and after each authorised path.</summary>
    [Fact]
    public void Generator_coverage_over_fixed_seeds_reaches_every_step_and_both_directions()
    {
        var kinds = new Dictionary<StepKind, int>();
        var answerableAfter = 0;
        for (var seed = 0; seed < 300; seed++)
        {
            var r = new Rng(seed);
            foreach (var step in Enumerable.Range(0, r.Next(1, 11)).Select(_ => new Step(r.Pick(Kinds), r.Next(PropCount), r.Chance(60), r.Pick(Sources))))
            {
                kinds[step.Kind] = kinds.GetValueOrDefault(step.Kind) + 1;
                answerableAfter += (step.Kind is StepKind.Assign or StepKind.PermittedEvent) && step.Affirms ? 1 : 0;
            }

            Assert.Null(CheckAcquisition(seed));
        }

        Assert.All(Kinds, k => Assert.True(kinds.GetValueOrDefault(k) >= 100, $"{k}: {kinds.GetValueOrDefault(k)}"));
        Assert.True(answerableAfter >= 200);
    }

    // ==== fixed examples: the person with no authorised path, and the same person after each path ====================================================

    private static (KnowledgeState Knowledge, BeliefState Beliefs, PermittedNarrativeInformation Pni, List<Observation> Observations) Person()
    {
        var pni = new PermittedNarrativeInformation();
        Assert.True(pni.Add(new PniEntry(new PniEntryId(Info.Authored("test:pni/report")), Subject, P(0), AssertionMode.Report, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [A(0, true)])));
        Assert.True(pni.Add(new PniEntry(new PniEntryId(Info.Authored("test:pni/seen")), Subject, P(1), AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [A(1, true)])));
        return (new KnowledgeState(Subject), new BeliefState(Subject), pni, []);
    }

    private static IntervieweeHoldings HoldingsOf(KnowledgeState k, BeliefState b, PermittedNarrativeInformation pni, List<Observation> o, StatementLog? log = null) =>
        new(new PersonProfile(Subject.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced), k, b, o, log ?? new StatementLog(), pni);

    [Fact]
    public void A_person_with_no_authorised_path_has_no_knowledge_and_no_allowed_meaning_includes_the_fact()
    {
        var (k, b, pni, o) = Person();
        var holdings = HoldingsOf(k, b, pni, o);

        Assert.False(k.Holds(P(0)));
        Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.InconsistentEntry), ResponsePlanner.PlanTopic(holdings, P(0)));
        Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.InconsistentEntry), ResponsePlanner.PlanTopic(holdings, P(1)));
    }

    [Fact]
    public void The_same_person_after_an_authored_assignment_holds_the_fact_with_its_recorded_source_and_answers_from_it()
    {
        var (k, b, pni, o) = Person();
        k.Grant(Info.Entry(A(0, true), InformationSourceKind.Communication), KnowledgeGrant.ByAuthoredAssignment(Info.Authored("test:assign/a1")));

        var told = Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(HoldingsOf(k, b, pni, o), P(0)));

        Assert.Equal(KnowledgeGrantKind.AuthoredAssignment, Assert.Single(k.Entries).Grant.Kind);
        var basis = Assert.Single(told.Basis);
        Assert.Equal(HeldAs.Knowledge, basis.HeldAs);
        Assert.Equal(InformationSourceKind.Communication, basis.Source);
    }

    [Fact]
    public void The_same_person_after_a_permitted_event_grant_holds_the_fact_and_the_event_is_recorded_with_it()
    {
        var (k, b, pni, o) = Person();
        var @event = Info.Event("told-by-anna");
        k.Grant(Info.Entry(A(0, true), InformationSourceKind.Communication), KnowledgeGrant.ByPermittedEvent(@event));

        var told = Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(HoldingsOf(k, b, pni, o), P(0)));

        var entry = Assert.Single(k.Entries);
        Assert.Equal(KnowledgeGrantKind.PermittedEvent, entry.Grant.Kind);
        Assert.Equal(@event, entry.Grant.PermittedEvent);
        Assert.Equal(InformationSourceKind.Communication, Assert.Single(told.Basis).Source);
    }

    [Fact]
    public void The_same_person_after_a_recorded_observation_may_report_it_as_an_observation_with_its_time_and_still_holds_no_knowledge_entry()
    {
        var (k, b, pni, o) = Person();
        Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.InconsistentEntry), ResponsePlanner.PlanTopic(HoldingsOf(k, b, pni, o), P(1)));

        o.Add(new Observation(Info.Obs("saw-it"), Subject.Target, [A(1, true)], Info.KnownTime(2000), Certainty.High, "mörkt"));
        var seen = Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(HoldingsOf(k, b, pni, o), P(1)));

        var basis = Assert.Single(seen.Basis);
        Assert.Equal(AssertionMode.Observation, basis.Mode);
        Assert.NotNull(basis.ObservedAt);
        // FINDING (recorded in the tracker, not changed here): the observation time is carried, but the limitation of an observation-only basis ("mörkt") is not, because the
        // NotHeld branch of the planner takes limitations from a holding only. A holding with the same observation would carry it.
        // NOT IMPLEMENTED (recorded in the tracker): nothing turns an Observation into a KnowledgeEntry, so the observation licenses the observation-mode entry and nothing more.
        Assert.False(k.Holds(P(1)));
        Assert.Equal(HeldAs.NotHeld, basis.HeldAs);
    }

    [Fact]
    public void The_same_person_after_a_permitted_conversation_has_learned_only_that_the_statement_was_made_and_the_meaning_is_neither_held_nor_a_fact()
    {
        var (k, b, pni, o) = Person();
        var log = new StatementLog();
        var statement = Info.Say(1, Other, [A(0, true)]);
        log.Append(statement);
        var known = new PlayerKnownStatements();
        known.Learn(statement.Id);
        var heard = new HeardStatements();
        var facts = new WorldFacts();

        var outcome = ConversationAcquisition.Acquire(new InterviewSession(Subject), Subject, statement.Id, known, log, heard, Info.At(5000));

        Assert.Equal(AcquisitionOutcome.Acquired, outcome);
        var record = Assert.Single(heard.For(Subject));
        Assert.Equal(statement.Id, record.Statement);
        Assert.Equal(Other, record.Speaker);
        Assert.Equal(InformationSourceKind.Communication, record.Source.Kind);
        Assert.False(k.Holds(P(0)));
        Assert.Empty(b.Entries);
        Assert.Equal(Known.Unknown<bool>(), facts.Truth(P(0)));
        Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.InconsistentEntry), ResponsePlanner.PlanTopic(HoldingsOf(k, b, pni, o, log), P(0)));
        // the record is about a speech act: it has no assertion and no proposition, so it cannot be mistaken for a holding
        Assert.DoesNotContain(typeof(HeardStatement).GetProperties(), p => p.PropertyType == typeof(Assertion) || p.PropertyType == typeof(PropositionId));
    }

    [Fact]
    public void A_Player_assertion_or_accusation_through_the_dialogue_path_adds_nothing_to_knowledge_or_belief()
    {
        var (k, b, pni, o) = Person();
        var holdings = HoldingsOf(k, b, pni, o);
        var claim = new QuestionUnit(0, "Du var vid bryggan.", UnitIntent.Assertion, [], null, null, null);
        var interpretation = new ValidatedInterpretation("Du var vid bryggan.", [claim]);
        var claims = new HeardClaims();

        var plan = ResponsePlanner.Plan(holdings, interpretation, [new TopicSelection(0, P(0))]);
        var outcome = ConversationAcquisition.RecordPlayerClaim(new InterviewSession(Subject), Subject, claim, claims, Info.At(1));

        Assert.IsType<ResponseMeaning.ClaimReceived>(plan.Units.Single().Meaning);
        Assert.Equal(ClaimRecordOutcome.Recorded, outcome);
        Assert.Empty(k.Entries);
        Assert.Empty(b.Entries);
        Assert.Equal(1, claims.Count);
        Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.InconsistentEntry), ResponsePlanner.PlanTopic(holdings, P(0)));
    }
}
