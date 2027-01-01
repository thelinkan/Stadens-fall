using System.Reflection;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.6: bounded mood, trust and cooperation (R39.1, R39.2, R39.7) and authorised acquisition through conversation (Owner clarification 2026-12-22, Property 2). The bounds and the
/// steps below are test values only: no bound, start value or step is defined by the approved documents, so none is a constant of the engine.
/// </summary>
public sealed class ConversationRulesTests
{
    private static readonly Reference<PersonKind> Ulla = Info.Person("ulla");
    private static readonly Reference<PersonKind> Tore = Info.Person("tore");
    private static readonly PropositionId Rumour = Info.Prop("bo-was-at-the-cabin");

    // ---- bounded state ----

    [Fact]
    public void Bounds_need_a_minimum_below_the_maximum_and_a_value_inside_them()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LevelBounds(3, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LevelBounds(5, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BoundedLevel(new LevelBounds(0, 10), 11));
        Assert.Equal(10, new BoundedLevel(new LevelBounds(0, 10), 10).Value);
    }

    [Theory]
    [InlineData(5, 100, 10)]
    [InlineData(5, -100, 0)]
    [InlineData(5, int.MaxValue, 10)]
    [InlineData(5, int.MinValue, 0)]
    [InlineData(5, 2, 7)]
    public void A_step_never_leaves_the_bounds(int start, int delta, int expected)
    {
        Assert.Equal(expected, new BoundedLevel(new LevelBounds(0, 10), start).Stepped(delta).Value);
    }

    private static InterpersonalState State(int mood = 37, int trust = 37, int cooperation = 37) =>
        new(Ulla, new BoundedLevel(new LevelBounds(0, 100), mood), new BoundedLevel(new LevelBounds(0, 100), trust), new BoundedLevel(new LevelBounds(-5, 5), Math.Clamp(cooperation, -5, 5)));

    [Fact]
    public void Mood_trust_and_cooperation_change_independently_and_the_old_state_stays_unchanged()
    {
        var before = State(40, 40, 0);

        var after = before.Apply(new StateChange(Mood: -50, Trust: 7, Cooperation: 0));

        Assert.Equal(0, after.Mood.Value);
        Assert.Equal(47, after.Trust.Value);
        Assert.Equal(0, after.Cooperation.Value);
        Assert.Equal(40, before.Mood.Value);
    }

    [Fact]
    public void The_values_are_never_printed_because_they_are_not_a_score_to_show()
    {
        var state = State(37, 37, 3);

        Assert.DoesNotContain("37", state.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("37", state.Mood.ToString(), StringComparison.Ordinal);
    }

    // ---- the provisional five-level scale, one level per accepted turn, and the commit (Owner decision 2026-12-31) ----

    private static InterpersonalStates Met(AuthoredInitialState? authored = null)
    {
        var states = new InterpersonalStates();
        Assert.True(states.Register(InterpersonalScale.Initial(Ulla, authored)));
        return states;
    }

    private static (int Mood, int Trust, int Cooperation) Levels(InterpersonalStates states)
    {
        var state = states.For(Ulla)!;
        return (state.Mood.Value, state.Trust.Value, state.Cooperation.Value);
    }

    private static TurnCommitId Turn(int n) => new($"turn-{n}");

    [Fact]
    public void The_scale_has_five_levels_with_neutral_defaults_and_an_authored_override_per_value()
    {
        Assert.Equal(new LevelBounds(0, 4), InterpersonalScale.Bounds);
        Assert.Equal((2, 2, 2), Levels(Met()));
        Assert.Equal((4, 2, 0), Levels(Met(new AuthoredInitialState(Mood: 4, Cooperation: 0))));
        Assert.Throws<ArgumentOutOfRangeException>(() => InterpersonalScale.Initial(Ulla, new AuthoredInitialState(Trust: 5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => InterpersonalScale.Initial(Ulla, new AuthoredInitialState(Mood: -1)));
    }

    [Fact]
    public void A_commit_changes_each_value_by_at_most_one_level_whatever_the_step_asked_for()
    {
        var states = Met();

        Assert.Equal(CommitOutcome.Applied, states.CommitAcceptedTurn(Ulla, Turn(1), new StateChange(100, -100, 1)));

        Assert.Equal((3, 1, 3), Levels(states));
    }

    [Fact]
    public void The_values_stop_at_the_ends_of_the_scale()
    {
        var states = Met(new AuthoredInitialState(Mood: 4, Trust: 0, Cooperation: 4));

        states.CommitAcceptedTurn(Ulla, Turn(1), new StateChange(1, -1, 1));
        states.CommitAcceptedTurn(Ulla, Turn(2), new StateChange(1, -1, 1));

        Assert.Equal((4, 0, 4), Levels(states));
    }

    [Fact]
    public void A_whole_turn_adds_the_approaches_and_is_then_limited_to_one_level()
    {
        var table = new ApproachTable(new Dictionary<ConversationalApproach, StateChange>
        {
            [ConversationalApproach.Inquiry] = new(1, 0, 3),
            [ConversationalApproach.Accusation] = new(-1, -1, -1),
        });

        var step = InterpersonalRules.Step([ConversationalApproach.Inquiry, ConversationalApproach.Inquiry, ConversationalApproach.Inquiry, ConversationalApproach.Accusation], table);

        Assert.Equal(new StateChange(1, -1, 1), step);
        Assert.Equal(new StateChange(0, 0, 0), InterpersonalRules.Step([ConversationalApproach.Inquiry, ConversationalApproach.Accusation], new ApproachTable(new Dictionary<ConversationalApproach, StateChange>
        {
            [ConversationalApproach.Inquiry] = new(1, 1, 1),
            [ConversationalApproach.Accusation] = new(-1, -1, -1),
        })));
    }

    private static ValidatedInterpretation Text(params (UnitIntent Intent, ClarificationMeaning? Clarification)[] units) =>
        new("text", units.Select((u, i) => new QuestionUnit(i, $"unit {i}", u.Intent, [], null, null, u.Clarification)));

    [Fact]
    public void The_provisional_classification_uses_validated_intents_and_explicit_actions_only()
    {
        var turn = Text((UnitIntent.Question, null), (UnitIntent.Assertion, null), (UnitIntent.Other, null), (UnitIntent.Question, new ClarificationMeaning(3, ClarificationReason.UnclearRequest, null)));

        var approaches = InterpersonalRules.Classify(turn, [PlayerAction.PresentedEvidence, PlayerAction.Accused]);

        Assert.Equal(
            [ConversationalApproach.Inquiry, ConversationalApproach.Claim, ConversationalApproach.Remark, ConversationalApproach.Presentation, ConversationalApproach.Accusation],
            approaches.AsEnumerable());
    }

    [Fact]
    public void The_provisional_table_changes_something_only_for_an_explicit_accusation()
    {
        var table = ApproachTable.Provisional;

        Assert.All(
            [ConversationalApproach.Inquiry, ConversationalApproach.Remark, ConversationalApproach.Claim, ConversationalApproach.Presentation],
            a => Assert.Equal(StateChange.None, table.For(a)));
        Assert.Equal(new StateChange(-1, -1, -1), table.For(ConversationalApproach.Accusation));
    }

    [Fact]
    public void Classifying_stepping_planning_and_shaping_change_no_stored_state()
    {
        var states = Met();
        var turn = Text((UnitIntent.Question, null));
        var approaches = InterpersonalRules.Classify(turn, [PlayerAction.Accused]);
        var step = InterpersonalRules.Step(approaches, ApproachTable.Provisional);
        var plan = ResponsePlanner.Plan(Holdings(), turn, []);
        _ = CooperationShaping.Shape(plan, states.For(Ulla));

        Assert.Equal(new StateChange(-1, -1, -1), step);
        Assert.Equal((2, 2, 2), Levels(states));
        Assert.Equal(1, states.Count);
    }

    [Fact]
    public void A_failure_a_retry_or_a_discarded_response_never_reaches_the_commit_so_nothing_changes()
    {
        // The only mutator of a stored state is CommitAcceptedTurn. A turn that fails, is retried or is discarded simply never calls it.
        var mutators = typeof(InterpersonalStates).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.Name is not ("For" or "get_Count")).Select(m => m.Name).Order(StringComparer.Ordinal).ToArray();
        var states = Met();

        Assert.Equal(["CommitAcceptedTurn", "Register"], mutators);
        Assert.Equal((2, 2, 2), Levels(states));
    }

    [Fact]
    public void Committing_the_same_accepted_turn_twice_applies_it_once()
    {
        var states = Met();

        Assert.Equal(CommitOutcome.Applied, states.CommitAcceptedTurn(Ulla, Turn(7), new StateChange(-1, 0, 0)));
        Assert.Equal(CommitOutcome.AlreadyCommitted, states.CommitAcceptedTurn(Ulla, Turn(7), new StateChange(-1, 0, 0)));
        Assert.Equal(CommitOutcome.Applied, states.CommitAcceptedTurn(Ulla, Turn(8), new StateChange(-1, 0, 0)));

        Assert.Equal((0, 2, 2), Levels(states));
    }

    [Fact]
    public void A_person_who_was_not_met_has_no_state_and_a_commit_for_them_changes_nothing()
    {
        var states = new InterpersonalStates();

        Assert.Null(states.For(Ulla));
        Assert.Equal(CommitOutcome.NoState, states.CommitAcceptedTurn(Ulla, Turn(1), new StateChange(1, 1, 1)));
        Assert.Null(states.For(Ulla));
        Assert.True(states.Register(InterpersonalScale.Initial(Ulla)));
        Assert.False(states.Register(InterpersonalScale.Initial(Ulla, new AuthoredInitialState(Mood: 4))));
        Assert.Equal((2, 2, 2), Levels(states));
    }

    [Fact]
    public void A_committed_change_persists_to_the_next_encounter()
    {
        var states = Met();
        states.CommitAcceptedTurn(Ulla, Turn(1), new StateChange(-1, -1, -1));

        // A new interview with the same person: the state store is the same, only the session is new.
        _ = new InterviewSession(Ulla);
        states.CommitAcceptedTurn(Ulla, Turn(2), new StateChange(-1, 0, 0));

        Assert.Equal((0, 1, 1), Levels(states));
    }

    [Fact]
    public void A_person_the_player_did_not_wrong_keeps_the_neutral_state_for_a_different_person()
    {
        var states = Met();
        Assert.True(states.Register(InterpersonalScale.Initial(Tore)));

        states.CommitAcceptedTurn(Ulla, Turn(1), new StateChange(-1, -1, -1));

        Assert.Equal((2, 2, 2), (states.For(Tore)!.Mood.Value, states.For(Tore)!.Trust.Value, states.For(Tore)!.Cooperation.Value));
    }

    // ---- cooperation shapes the delivery only (Owner decision 2026-12-31) ----

    private static IntervieweeHoldings Holdings(PermittedNarrativeInformation? narratives = null, KnowledgeState? knowledge = null) =>
        new(new PersonProfile(Ulla.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced), knowledge ?? new KnowledgeState(Ulla), new BeliefState(Ulla), [], new StatementLog(), narratives ?? new PermittedNarrativeInformation());

    private static ResponsePlan WordedPlan()
    {
        var assertion = Info.Yes(Rumour);
        var knowledge = new KnowledgeState(Ulla);
        knowledge.Grant(Info.Entry(assertion), Info.Assigned());
        var pni = new PermittedNarrativeInformation();
        pni.Add(new PniEntry(
            new PniEntryId(Info.Authored("test:pni/ulla-1")),
            Ulla,
            Rumour,
            AssertionMode.Observation,
            DisclosurePermission.Disclose,
            PniAuthorship.AuthoredByMystery,
            [assertion],
            surface: [new SurfaceFragment(assertion, "Jag såg Bo vid stugan."), new SurfaceFragment(assertion, "Det var sent på kvällen.", isOptional: true)]));
        var turn = Text((UnitIntent.Question, null), (UnitIntent.Assertion, null));
        return ResponsePlanner.Plan(Holdings(pni, knowledge), turn, [new TopicSelection(0, Rumour)]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Cooperation_at_any_level_keeps_the_planned_meaning_and_every_required_fragment(int cooperation)
    {
        var plan = WordedPlan();
        var state = InterpersonalScale.Initial(Ulla, new AuthoredInitialState(Cooperation: cooperation));

        var shaped = CooperationShaping.Shape(plan, state);

        Assert.Equal(plan.Units.Select(u => u.Meaning), shaped.Units.Select(u => u.Meaning));
        var meaning = Assert.IsType<ResponseMeaning.Assert>(shaped.Units[0].Meaning);
        Assert.Equal(["Jag såg Bo vid stugan."], meaning.Required.Select(f => f.Text));
        Assert.Equal([Info.Yes(Rumour)], meaning.Content.AsEnumerable());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void Only_the_optional_elaboration_is_dropped_and_only_below_neutral_cooperation(int cooperation, bool elaborated)
    {
        var shaped = CooperationShaping.Shape(WordedPlan(), InterpersonalScale.Initial(Ulla, new AuthoredInitialState(Cooperation: cooperation)));

        Assert.Equal(elaborated ? ["Det var sent på kvällen."] : [], shaped.Units[0].Optional.Select(f => f.Text));
        Assert.Empty(shaped.Units[1].Optional);
    }

    [Fact]
    public void Mood_and_trust_set_tone_hints_and_never_change_what_is_conveyed()
    {
        var plan = WordedPlan();

        var low = CooperationShaping.Shape(plan, InterpersonalScale.Initial(Ulla, new AuthoredInitialState(Mood: 0, Trust: 0)));
        var high = CooperationShaping.Shape(plan, InterpersonalScale.Initial(Ulla, new AuthoredInitialState(Mood: 4, Trust: 4)));
        var unmet = CooperationShaping.Shape(plan, null);

        Assert.Equal(new ToneHints(LevelBand.Low, LevelBand.Low, LevelBand.Neutral), low.Units[0].Tone);
        Assert.Equal(new ToneHints(LevelBand.High, LevelBand.High, LevelBand.Neutral), high.Units[0].Tone);
        Assert.Equal(ToneHints.Neutral, unmet.Units[0].Tone);
        Assert.Equal(low.Units.Select(u => u.Meaning), high.Units.Select(u => u.Meaning));
        Assert.Equal(low.Units.Select(u => u.Optional), high.Units.Select(u => u.Optional));
    }

    [Fact]
    public void Cooperation_cannot_make_an_avoidance_disclose_or_a_disclosure_avoid()
    {
        var withheld = new PermittedNarrativeInformation();
        withheld.Add(new PniEntry(new PniEntryId(Info.Authored("test:pni/ulla-w")), Ulla, Rumour, AssertionMode.Omission, DisclosurePermission.Withhold, PniAuthorship.AuthoredByMystery, []));
        var plan = ResponsePlanner.Plan(Holdings(withheld), Text((UnitIntent.Question, null)), [new TopicSelection(0, Rumour)]);

        foreach (var level in Enumerable.Range(0, 5))
        {
            var shaped = CooperationShaping.Shape(plan, InterpersonalScale.Initial(Ulla, new AuthoredInitialState(level, level, level)));
            Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), shaped.Units[0].Meaning);
            Assert.Empty(shaped.Units[0].Optional);
        }
    }

    [Fact]
    public void There_is_no_meter_and_no_confession_threshold_and_a_value_is_never_printed()
    {
        var names = typeof(InterpersonalStates).Assembly.GetTypes().Where(t => t.Namespace == typeof(InterpersonalStates).Namespace)
            .SelectMany(t => t.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).Select(m => m.Name).Append(t.Name));
        var state = InterpersonalScale.Initial(Ulla, new AuthoredInitialState(Mood: 3));

        Assert.DoesNotContain(names, n => n.Contains("Confess", StringComparison.OrdinalIgnoreCase) || n.Contains("Threshold", StringComparison.OrdinalIgnoreCase) || n.Contains("Meter", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("3", state.ToString(), StringComparison.Ordinal);
    }

    // ---- hearing a Player claim (Owner decision 2026-12-31) ----

    private static QuestionUnit ClaimUnit(UnitIntent intent = UnitIntent.Assertion, ClarificationMeaning? clarification = null) =>
        new(0, "Tore sa att Bo var vid stugan", intent, [new ResolvedReference("Tore", ReferenceHow.Named, ReferenceStatus.Resolved, new Referent.OfPerson(Tore))], null, null, clarification);

    [Fact]
    public void Hearing_a_claim_records_that_the_player_made_it_with_its_provenance_and_nothing_else()
    {
        var session = new InterviewSession(Ulla);
        var claims = new HeardClaims();
        var knowledge = new KnowledgeState(Ulla);
        var beliefs = new BeliefState(Ulla);
        var heard = new HeardStatements();
        var log = new StatementLog();

        var outcome = ConversationAcquisition.RecordPlayerClaim(session, Ulla, ClaimUnit(), claims, Info.At(5000), Info.Event("interview-1").Identity);

        Assert.Equal(ClaimRecordOutcome.Recorded, outcome);
        var claim = Assert.Single(claims.For(Ulla));
        Assert.Equal(ClaimOrigin.PlayerInInterview, claim.Origin);
        Assert.Equal("Tore sa att Bo var vid stugan", claim.Words);
        Assert.Equal(Info.At(5000), claim.HeardAt);
        Assert.Equal(Info.Event("interview-1").Identity, claim.Occasion);
        Assert.Equal([new Referent.OfPerson(Tore)], claim.Mentioned.AsEnumerable());
        Assert.Empty(knowledge.Entries);
        Assert.Empty(beliefs.Entries);
        Assert.Equal(0, heard.Count);
        Assert.Equal(0, log.Count);
        Assert.Equal(Known.Unknown<bool>(), new WorldFacts().Truth(Rumour));
    }

    [Fact]
    public void A_claim_that_mentions_a_third_party_never_proves_that_the_third_party_said_it()
    {
        var talk = new Conversation();
        var claims = new HeardClaims();

        ConversationAcquisition.RecordPlayerClaim(talk.Session, Ulla, ClaimUnit(), claims, Info.At(5000));

        Assert.False(talk.Heard.Has(Ulla, Info.Stmt(1)));
        Assert.Equal(0, talk.Heard.Count);
        Assert.Single(talk.Log.Entries);
    }

    [Fact]
    public void Only_a_claim_unit_for_the_interviewee_is_recorded_and_a_repeated_commit_adds_nothing()
    {
        var session = new InterviewSession(Ulla);
        var claims = new HeardClaims();
        var unit = ClaimUnit();

        Assert.Equal(ClaimRecordOutcome.NotAClaim, ConversationAcquisition.RecordPlayerClaim(session, Ulla, ClaimUnit(UnitIntent.Question), claims, Info.At(1)));
        Assert.Equal(ClaimRecordOutcome.NotAClaim, ConversationAcquisition.RecordPlayerClaim(session, Ulla, ClaimUnit(clarification: new ClarificationMeaning(0, ClarificationReason.UnclearRequest, null)), claims, Info.At(1)));
        Assert.Equal(ClaimRecordOutcome.NotTheInterviewee, ConversationAcquisition.RecordPlayerClaim(session, Tore, unit, claims, Info.At(1)));
        Assert.Equal(0, claims.Count);
        Assert.Equal(ClaimRecordOutcome.Recorded, ConversationAcquisition.RecordPlayerClaim(session, Ulla, unit, claims, Info.At(1)));
        Assert.Equal(ClaimRecordOutcome.AlreadyRecorded, ConversationAcquisition.RecordPlayerClaim(session, Ulla, unit, claims, Info.At(1)));
        Assert.Equal(1, claims.Count);
    }

    [Fact]
    public void The_planner_does_not_read_heard_claims_so_a_claim_never_widens_what_a_person_may_say()
    {
        var holdings = typeof(IntervieweeHoldings).GetProperties().Select(p => p.PropertyType).Concat(typeof(ResponsePlanner).GetMethods().SelectMany(m => m.GetParameters()).Select(p => p.ParameterType));

        Assert.DoesNotContain(holdings, t => t == typeof(HeardClaims) || t == typeof(HeardClaim));
        Assert.IsType<ResponseMeaning.ClaimReceived>(Assert.Single(ResponsePlanner.Plan(Holdings(), new ValidatedInterpretation("text", [ClaimUnit()]), []).Units).Meaning);
    }

    // ---- authorised acquisition through conversation ----

    private sealed class Conversation
    {
        public Conversation()
        {
            Session = new InterviewSession(Ulla);
            Log.Append(Info.Say(1, Tore, [Info.Yes(Rumour)]));
            Known.Learn(Info.Stmt(1));
        }

        public InterviewSession Session { get; }

        public StatementLog Log { get; } = new();

        public PlayerKnownStatements Known { get; } = new();

        public HeardStatements Heard { get; } = new();

        public AcquisitionOutcome Tell(StatementId statement, Reference<PersonKind>? recipient = null) =>
            ConversationAcquisition.Acquire(Session, recipient ?? Ulla, statement, Known, Log, Heard, Info.At(5000), Info.Event("interview-1").Identity);
    }

    [Fact]
    public void A_statement_the_player_legitimately_knows_and_tells_the_interviewee_is_acquired_with_its_source()
    {
        var talk = new Conversation();

        Assert.Equal(AcquisitionOutcome.Acquired, talk.Tell(Info.Stmt(1)));

        var heard = Assert.Single(talk.Heard.For(Ulla));
        Assert.Equal(Info.Stmt(1), heard.Statement);
        Assert.Equal(Tore, heard.Speaker);
        Assert.Equal(InformationSourceKind.Communication, heard.Source.Kind);
        Assert.Equal(Info.KnownTime(5000), heard.Source.ObtainedAt);
        Assert.Equal(Info.Event("interview-1").Identity, heard.Occasion);
        Assert.True(talk.Heard.Has(Ulla, Info.Stmt(1)));
    }

    [Fact]
    public void What_was_said_never_becomes_a_fact_a_knowledge_entry_or_a_belief_and_changes_nothing_she_may_say()
    {
        var talk = new Conversation();
        var knowledge = new KnowledgeState(Ulla);
        var beliefs = new BeliefState(Ulla);
        var narratives = new PermittedNarrativeInformation();
        var facts = new WorldFacts();
        var profile = new PersonProfile(Ulla.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        IntervieweeHoldings Holdings() => new(profile, knowledge, beliefs, [], talk.Log, narratives);
        var before = ResponsePlanner.PlanTopic(Holdings(), Rumour);

        Assert.Equal(AcquisitionOutcome.Acquired, talk.Tell(Info.Stmt(1)));

        Assert.Equal(Known.Unknown<bool>(), facts.Truth(Rumour));
        Assert.Empty(knowledge.Entries);
        Assert.Empty(beliefs.Entries);
        Assert.False(Holdings().Holds(Rumour));
        Assert.Equal(before, ResponsePlanner.PlanTopic(Holdings(), Rumour));
        Assert.IsType<ResponseMeaning.HasNothingToTell>(ResponsePlanner.PlanTopic(Holdings(), Rumour));
        Assert.Single(talk.Log.Entries);
    }

    [Fact]
    public void Unauthorised_acquisition_is_prevented_and_leaves_no_trace()
    {
        var talk = new Conversation();
        talk.Log.Append(Info.Say(2, Tore, [Info.Yes(Rumour)]));
        talk.Log.Append(Info.Say(3, Ulla, [Info.Yes(Rumour)]));
        talk.Known.Learn(Info.Stmt(3));
        var hidden = Info.Stmt(2);
        var unknownToLog = Info.Stmt(99);
        talk.Known.Learn(unknownToLog);

        Assert.Equal(AcquisitionOutcome.StatementNotKnown, talk.Tell(hidden));
        Assert.Equal(AcquisitionOutcome.StatementNotKnown, talk.Tell(unknownToLog));
        Assert.Equal(AcquisitionOutcome.StatementNotKnown, talk.Tell(Info.Stmt(100)));
        Assert.Equal(AcquisitionOutcome.NotTheInterviewee, talk.Tell(Info.Stmt(1), Tore));
        Assert.Equal(AcquisitionOutcome.OwnStatement, talk.Tell(Info.Stmt(3)));
        Assert.Equal(0, talk.Heard.Count);
    }

    [Fact]
    public void Being_told_twice_adds_nothing()
    {
        var talk = new Conversation();

        Assert.Equal(AcquisitionOutcome.Acquired, talk.Tell(Info.Stmt(1)));
        Assert.Equal(AcquisitionOutcome.AlreadyHeard, talk.Tell(Info.Stmt(1)));
        Assert.Equal(1, talk.Heard.Count);
    }

    [Fact]
    public void There_is_no_acquisition_path_for_a_claim_a_note_a_record_or_a_proposition()
    {
        var parameters = typeof(ConversationAcquisition).GetMethods(BindingFlags.Public | BindingFlags.Static).SelectMany(m => m.GetParameters()).Select(p => p.ParameterType).ToArray();
        var stored = typeof(HeardStatement).GetProperties().Select(p => p.PropertyType).ToArray();

        Assert.DoesNotContain(parameters.Concat(stored), t => t == typeof(RecordId) || t == typeof(PropositionId) || t == typeof(Assertion) || t.Name.Contains("Note", StringComparison.Ordinal) || t == typeof(string));
        Assert.DoesNotContain(typeof(HeardStatements).GetMethods(BindingFlags.Public | BindingFlags.Instance).SelectMany(m => m.GetParameters()), p => p.ParameterType == typeof(Assertion));
    }

    [Fact]
    public void The_planner_does_not_read_what_a_person_has_heard()
    {
        var holdings = typeof(IntervieweeHoldings).GetProperties().Select(p => p.PropertyType).Concat(typeof(ResponsePlanner).GetMethods().SelectMany(m => m.GetParameters()).Select(p => p.ParameterType));

        Assert.DoesNotContain(holdings, t => t == typeof(HeardStatements) || t == typeof(HeardStatement));
    }
}
