using StadensFall.Application.Commands;
using StadensFall.Application.Dialogue;
using StadensFall.Application.Queries;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Application.Tests;

/// <summary>
/// Task 3.12 through the real <see cref="GameSession"/> path (Owner decision 2027-01-01, contracts 3.13, corpus CO-02 with the scenarios SW-01 to SW-03, UE-01, UD-01, UD-02 and PS-03).
/// **Validates: Requirements R39.3, R39.4, R39.5, R39.6, R39.7, R9.4, R9.12.** Ragnar Ek has an authored alibi (a lie), a partial admission that needs page 1 of the visitors' book presented to
/// him after the alibi was stated, and a separate full confession that needs the knife presented after the admission was stated. The evaluator, the planner, the single commit and the
/// investigation state are the production code. Only the setup is corpus-only. The restore of the Case_Start_Backup (SR-03) needs persistence (task 4.4) and is not tested here.
/// </summary>
public sealed class PerceivedEvidenceSessionTests
{
    private static readonly PropositionId Evening = new(Authored("test:prop/kvallen-den-7-mars"));
    private static readonly PropositionId Home = new(Authored("test:prop/hemma-hela-kvallen"));
    private static readonly PropositionId Registered = new(Authored("test:prop/registrerade-sig"));
    private static readonly PropositionId DidIt = new(Authored("test:prop/gjorde-det"));
    private static readonly Reference<PersonKind> Ragnar = new(EntityId.Authored(EntityKind.Person, Authored("test:person/ragnar-ek")));
    private static readonly Reference<PersonKind> Siv = new(EntityId.Authored(EntityKind.Person, Authored("test:person/siv-holm")));

    private static AuthoredId Authored(string text) => AuthoredId.Parse(text).Value;

    private static Assertion Yes(PropositionId p) => new(p, Polarity.Affirms);

    private delegate IDisclosureConditionEvaluator EvaluatorFactory(IntervieweeHoldings holdings, InvestigationState state, int cooperation);

    private static readonly EvaluatorFactory Real = (holdings, state, _) => new TypedConditionEvaluator(holdings, state);

    private sealed class Rig
    {
        private readonly EvaluatorFactory _evaluator;
        private readonly int _cooperation;
        private long _command = 2_000;

        public Rig(int cooperation = 2, EvaluatorFactory? evaluator = null)
        {
            _cooperation = cooperation;
            _evaluator = evaluator ?? Real;
            var source = new DisclosureCondition.PresentedEvidence(new EvidenceOrigin.Source(InvestigationFixture.Diary), InvestigationFixture.Page1);
            Lie = Entry("o", Ragnar, AssertionMode.IntentionallyContraryToBelief, Home, "Jag var hemma hela kvällen.", null, [Registered], Authored("test:cover/hemma"));
            Partial = Entry("n1", Ragnar, AssertionMode.Observation, Registered, "Jag skrev in mig på Hamnkontoret för att hämta utrustning.", source, replaces: Lie.Id);
            Full = Entry("n2", Ragnar, AssertionMode.Observation, DidIt, "Det var jag som gjorde det.", DisclosureCondition.Conjunction(
                new DisclosureCondition.PresentedEvidence(new EvidenceOrigin.Source(InvestigationFixture.Knife)), new DisclosureCondition.PriorStatement(Partial.Id)), replaces: Partial.Id);
            SivLie = Entry("s1", Siv, AssertionMode.IntentionallyContraryToBelief, Home, "Jag var hemma hela kvällen.", null, [Registered], Authored("test:cover/hemma-siv"));
            SivChange = Entry("s2", Siv, AssertionMode.Observation, Registered, "Jag var på Hamnkontoret.", new DisclosureCondition.PresentedStatement(SivLie.Id), replaces: SivLie.Id);
            Narratives = new PermittedNarrativeInformation();
            foreach (var entry in new[] { Lie, Partial, Full, SivLie, SivChange })
            {
                Assert.True(Narratives.Add(entry));
            }

            Interviews = new InterviewState();
            foreach (var person in new[] { Ragnar, Siv })
            {
                Interviews.Interpersonal.Register(InterpersonalScale.Initial(person, new AuthoredInitialState(Cooperation: cooperation)));
            }

            Session = new GameSession(
                InvestigationFixture.Token,
                Fixture.Clock,
                Fixture.State,
                Fixture.Statements,
                new SequentialGeneratedIdSource(CareerId.Parse(InvestigationFixture.CareerHex).Value, 50),
                Fixture.Diagnostics,
                Fixture.KnownStatements,
                authoredNarratives: new AuthoredNarrativeAccess(Narratives.Entries),
                interviews: Interviews);
        }

        public InvestigationFixture Fixture { get; } = new();

        public PniEntry Lie { get; }

        public PniEntry Partial { get; }

        public PniEntry Full { get; }

        public PniEntry SivLie { get; }

        /// <summary>Siv changes the account when the Player presents Siv's own earlier statement (a presented statement, not a record).</summary>
        public PniEntry SivChange { get; }

        public PermittedNarrativeInformation Narratives { get; }

        public InterviewState Interviews { get; }

        public GameSession Session { get; }

        private CommandId NextId() => new(++_command);

        private static PniEntry Entry(string id, Reference<PersonKind> person, AssertionMode mode, PropositionId proposition, string text, DisclosureCondition? condition, PropositionId[]? contraryTo = null, AuthoredId? exemption = null, PniEntryId? replaces = null) =>
            new(
                new PniEntryId(Authored($"test:pni/{id}")),
                person,
                Evening,
                mode,
                DisclosurePermission.Disclose,
                PniAuthorship.AuthoredByMystery,
                [Yes(proposition)],
                condition,
                contraryTo,
                exemption,
                surface: [new SurfaceFragment(Yes(proposition), text)],
                replaces: replaces);

        /// <summary>The holdings are rebuilt from the real state each time, as they are when the Player enters an interview again.</summary>
        public IntervieweeHoldings HoldingsOf(Reference<PersonKind> person)
        {
            var knowledge = new KnowledgeState(person);
            foreach (var held in new[] { Registered, DidIt })
            {
                knowledge.Grant(new InformationEntry(Yes(held), new InformationSource(InformationSourceKind.DirectObservation, Known.Unknown<TimeKnown>())), KnowledgeGrant.ByAuthoredAssignment(Authored("test:assign/a")));
            }

            return new IntervieweeHoldings(
                new PersonProfile(person.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced),
                knowledge,
                new BeliefState(person),
                [],
                Fixture.Statements,
                Narratives);
        }

        public RecordId Acquire(EntityId source, AcquisitionMethod method, CaptureAreaId? area = null)
        {
            var result = Session.Execute(new Acquire(NextId(), InvestigationFixture.Token, source, method, InvestigationFixture.Investigator, area));
            Assert.True(result.IsAccepted, string.Join("; ", Fixture.Diagnostics.Details));
            return Fixture.State.Records[^1].Id;
        }

        public void Present(RecordId record, Reference<PersonKind> to) =>
            Assert.True(Session.Execute(new PresentRecord(NextId(), InvestigationFixture.Token, record, to)).IsAccepted);

        public CommandResult Ask(string turn, Reference<PersonKind> person, UnitIntent intent = UnitIntent.Question, string words = "Berätta om kvällen den 7 mars.")
        {
            var interpretation = new ValidatedInterpretation(words, [new QuestionUnit(0, words, intent, [], null, null, null)]);
            var holdings = HoldingsOf(person);
            var plan = ResponsePlanner.Plan(holdings, interpretation, intent == UnitIntent.Question ? [new TopicSelection(0, Evening)] : [], _evaluator(holdings, Fixture.State, _cooperation));
            var unit = CooperationShaping.Shape(plan, Interviews.Interpersonal.For(person)).Units[0];
            var text = DeterministicWording.FallbackText(unit) ?? throw new InvalidOperationException("no wording");
            var kind = unit.Meaning is ResponseMeaning.Assert ? DeliveryKind.AuthoredFragments : DeliveryKind.NeutralResponse;
            return Session.Execute(new CommitInterviewTurn(NextId(), InvestigationFixture.Token, new TurnCommitId(turn), person, interpretation, plan, [new DeliveredUnit(0, kind, text)], InterviewTurnService.ContextFor(interpretation, plan, "Ragnar Ek")));
        }

        public string Said(Reference<PersonKind> person) =>
            string.Join(",", Fixture.Statements.Entries.Where(s => s.Speaker.Equals(person)).Select(s => s.PermittedBy!.ToString().Split('/')[^1]));

        public string Delivered(Reference<PersonKind> person) =>
            string.Join(" | ", Interviews.Transcripts.For(person).SelectMany(t => t.Units).Select(u => u.DeliveredText));
    }

    private static readonly EntityId Letter = InvestigationFixture.Letter;

    // ==== SW-01, UE-01, UD-01, UD-02: weak records, unpresented evidence, a claim and a note =====================================================

    [Fact]
    public void Held_but_unpresented_evidence_a_claim_a_note_and_a_mention_of_an_uncollected_document_leave_the_alibi_in_place()
    {
        var rig = new Rig();
        var page1 = rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page1);
        var knife = rig.Acquire(InvestigationFixture.Knife, AcquisitionMethod.Secure);
        Assert.True(rig.Ask("t1", Ragnar).IsAccepted);
        Assert.Equal("o", rig.Said(Ragnar));

        // UE-01: the decisive record and the key are acquired and not presented. UD-02: a note that links them. UD-01: the Player says that the book was read (a claim, no record).
        Assert.True(rig.Session.Execute(new AddNote(new CommandId(1), InvestigationFixture.Token, "Sida 1 visar att han var på Hamnkontoret.", [page1, knife])).IsAccepted);
        Assert.True(rig.Ask("t2", Ragnar, UnitIntent.Assertion, "Jag läste i besöksboken att du skrev in dig 19.55.").IsAccepted);
        Assert.True(rig.Ask("t3", Ragnar).IsAccepted);
        Assert.True(rig.Ask("t4", Ragnar).IsAccepted);

        Assert.Equal("o", rig.Said(Ragnar));
        Assert.DoesNotContain("Hamnkontoret", rig.Delivered(Ragnar));
        Assert.Empty(rig.Fixture.State.Presentations);

        // A record that does not exist cannot be presented at all (an uncollected document has no record).
        var missing = new RecordId(EntityIdentity.From(new GeneratedId(CareerId.Parse(InvestigationFixture.CareerHex).Value, 99_999)));
        Assert.False(rig.Session.Execute(new PresentRecord(new CommandId(2), InvestigationFixture.Token, missing, Ragnar)).IsAccepted);
    }

    [Fact]
    public void Several_weak_records_presented_one_after_another_never_change_the_account_by_count()
    {
        var rig = new Rig();
        Assert.True(rig.Ask("t0", Ragnar).IsAccepted);
        rig.Fixture.Clock.Now = new WorldInstant(6_000);
        var weak = new[]
        {
            rig.Acquire(Letter, AcquisitionMethod.Copy), rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page2),
            rig.Acquire(Letter, AcquisitionMethod.Photograph), rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page3),
        };
        var turn = 0;
        for (var round = 0; round < 3; round++)
        {
            foreach (var record in weak)
            {
                rig.Present(record, Ragnar);
                Assert.True(rig.Ask($"w{++turn}", Ragnar).IsAccepted);
                Assert.Equal("o", rig.Said(Ragnar));
            }
        }

        Assert.Equal(12, rig.Fixture.State.Presentations.Count);
        Assert.Equal(4, weak.Length);
        Assert.DoesNotContain("Hamnkontoret", rig.Delivered(Ragnar));
    }

    // ==== SW-03, SW-02, PS-03: partial capture, decisive record, both statements kept =========================================================================

    [Fact]
    public void A_capture_of_page_2_does_not_change_the_account_and_leaks_nothing_of_page_1()
    {
        var rig = new Rig();
        Assert.True(rig.Ask("t1", Ragnar).IsAccepted);
        rig.Present(rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page2), Ragnar);

        Assert.True(rig.Ask("t2", Ragnar).IsAccepted);

        Assert.Equal("o", rig.Said(Ragnar));
        Assert.DoesNotContain("Hamnkontoret", rig.Delivered(Ragnar));
        Assert.DoesNotContain("Anna var här", rig.Delivered(Ragnar));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_decisive_record_gives_the_partial_admission_as_a_new_statement_and_keeps_the_earlier_one(bool wholeBook)
    {
        var rig = new Rig();
        Assert.True(rig.Ask("t1", Ragnar).IsAccepted);
        var decisive = wholeBook
            ? rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Copy)
            : rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page1);
        rig.Present(decisive, Ragnar);

        Assert.True(rig.Ask("t2", Ragnar).IsAccepted);

        // SW-02 and PS-03: a new statement of its own entry, the alibi statement stays as it was made, and nothing else is admitted.
        Assert.Equal("o,n1", rig.Said(Ragnar));
        var statements = rig.Fixture.Statements.Entries;
        Assert.Equal(Home, Assert.Single(statements[0].Content).Proposition);
        Assert.Equal(Registered, Assert.Single(statements[1].Content).Proposition);

        // The admission really replaced a RECORDED account, so it supersedes the alibi statement. The alibi statement is unchanged, it stays known to the Player and it stays superseded by exactly one.
        Assert.Null(statements[0].Supersedes);
        Assert.Equal(statements[0].Id, statements[1].Supersedes);
        Assert.Equal(statements[1], rig.Fixture.Statements.SupersededBy(statements[0].Id));
        Assert.All(statements, s => Assert.True(rig.Fixture.KnownStatements.Knows(s.Id)));
        Assert.DoesNotContain("gjorde det", rig.Delivered(Ragnar));
        Assert.Contains("Hamnkontoret", rig.Delivered(Ragnar));
    }

    [Fact]
    public void A_changed_account_that_replaces_an_account_that_was_never_spoken_fabricates_no_earlier_statement_and_sets_no_link()
    {
        var rig = new Rig();
        rig.Present(rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page1), Ragnar);

        // The alibi was never asked for. The decisive record was presented first, so the admission is the first thing Ragnar says: the lie is replaced without ever having been spoken.
        Assert.True(rig.Ask("t1", Ragnar).IsAccepted);

        Assert.Equal("n1", rig.Said(Ragnar));
        var only = Assert.Single(rig.Fixture.Statements.Entries);
        Assert.Null(only.Supersedes);
        Assert.DoesNotContain("hemma", rig.Delivered(Ragnar));
    }

    [Fact]
    public void The_earlier_transcript_stays_unchanged_and_no_replaced_entry_or_link_reaches_any_projection_of_the_Player()
    {
        var rig = new Rig();
        Assert.True(rig.Ask("t1", Ragnar).IsAccepted);
        var before = rig.Session.Transcript(new ViewerContext.Player(), Ragnar).Turns.Single().ToString();
        rig.Present(rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page1), Ragnar);
        Assert.True(rig.Ask("t2", Ragnar).IsAccepted);

        var turns = rig.Session.Transcript(new ViewerContext.Player(), Ragnar).Turns;
        Assert.Equal(2, turns.Count);
        Assert.Equal(before, turns[0].ToString());

        // The Player's views are the journal (records and notes) and the transcript (time, own words and delivered answers). None of their types has a member that names a replaced entry, a permitting
        // entry or a supersede link (R9.4 is met by the statement log itself, which the Player reaches only through the statements that the Player knows).
        var queryTypes = typeof(TranscriptView).Assembly.GetTypes().Where(t => t.Namespace == typeof(TranscriptView).Namespace);
        var members = queryTypes.SelectMany(t => t.GetProperties().Select(p => p.Name)).ToList();
        Assert.DoesNotContain(members, m => m.Contains("Supersed", StringComparison.Ordinal) || m.Contains("Replace", StringComparison.Ordinal) || m.Contains("PermittedBy", StringComparison.Ordinal));
        Assert.DoesNotContain("test:pni", string.Join(" ", turns.Select(t => t.ToString())), StringComparison.Ordinal);
    }

    [Fact]
    public void The_partial_admission_is_not_a_full_confession_and_the_confession_needs_its_own_decisive_record()
    {
        var rig = new Rig();
        Assert.True(rig.Ask("t1", Ragnar).IsAccepted);
        rig.Present(rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page1), Ragnar);
        Assert.True(rig.Ask("t2", Ragnar).IsAccepted);
        Assert.Equal("o,n1", rig.Said(Ragnar));

        // Anything else, any number of times: the admission stands and no confession is recorded.
        for (var i = 0; i < 4; i++)
        {
            rig.Present(rig.Acquire(Letter, AcquisitionMethod.Copy), Ragnar);
            rig.Present(rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page2), Ragnar);
            Assert.True(rig.Ask($"x{i}", Ragnar).IsAccepted);
            Assert.Equal("o,n1", rig.Said(Ragnar));
        }

        var beforeKnowledge = Snapshot(rig.HoldingsOf(Ragnar));
        var beforeInterpersonal = rig.Interviews.Interpersonal.For(Ragnar);
        rig.Present(rig.Acquire(InvestigationFixture.Knife, AcquisitionMethod.Secure), Ragnar);
        Assert.True(rig.Ask("t3", Ragnar).IsAccepted);

        // A confession does not automatically change cooperation (Owner decision 2027-01-01): an ordinary question that produced it leaves mood, trust and cooperation as they were.
        Assert.Equal(beforeInterpersonal, rig.Interviews.Interpersonal.For(Ragnar));

        // The confession is a recorded statement. It does not change what Ragnar knows or believes, it is not a world fact, and it neither concludes the Case nor unlocks the solution.
        Assert.Equal("o,n1,n2", rig.Said(Ragnar));
        Assert.Equal(beforeKnowledge, Snapshot(rig.HoldingsOf(Ragnar)));
        Assert.Null(rig.Session.ViewSolution());
        Assert.True(rig.Session.Execute(new InspectSource(new CommandId(3), InvestigationFixture.Token, InvestigationFixture.Letter)).IsAccepted);
        Assert.Equal(3, rig.Fixture.Statements.Count);
    }

    [Fact]
    public void Presenting_the_persons_own_recorded_statement_changes_the_account_and_a_quotation_a_claim_or_another_person_does_not()
    {
        var rig = new Rig();
        Assert.True(rig.Ask("s-t1", Siv).IsAccepted);
        Assert.Equal("s1", rig.Said(Siv));
        var sivStatement = rig.Fixture.Statements.Entries.Single(s => s.Speaker.Equals(Siv));

        // The Player quotes the statement in words (a claim): no statement was presented, so nothing changes.
        Assert.True(rig.Ask("s-t2", Siv, UnitIntent.Assertion, "Du sa att du var hemma hela kvällen.").IsAccepted);
        Assert.True(rig.Ask("s-t3", Siv).IsAccepted);
        Assert.Equal("s1", rig.Said(Siv));

        // Presenting it to somebody else does not count either. A statement that the Player does not know cannot be presented at all.
        Assert.True(rig.Session.Execute(new PresentStatement(new CommandId(10), InvestigationFixture.Token, sivStatement.Id, Ragnar)).IsAccepted);
        Assert.True(rig.Ask("s-t4", Siv).IsAccepted);
        Assert.Equal("s1", rig.Said(Siv));
        var unknown = new StatementId(EntityIdentity.From(new GeneratedId(CareerId.Parse(InvestigationFixture.CareerHex).Value, 98_765)));
        Assert.False(rig.Session.Execute(new PresentStatement(new CommandId(11), InvestigationFixture.Token, unknown, Siv)).IsAccepted);

        // Presented to Siv through the existing path: the account changes, and the new statement supersedes the one that was presented. Presenting it again multiplies nothing.
        Assert.True(rig.Session.Execute(new PresentStatement(new CommandId(12), InvestigationFixture.Token, sivStatement.Id, Siv)).IsAccepted);
        Assert.True(rig.Ask("s-t5", Siv).IsAccepted);
        Assert.Equal("s1,s2", rig.Said(Siv));
        var change = rig.Fixture.Statements.Entries.Single(s => s.PermittedBy?.ToString().EndsWith("/s2", StringComparison.Ordinal) == true);
        Assert.Equal(sivStatement.Id, change.Supersedes);

        Assert.True(rig.Session.Execute(new PresentStatement(new CommandId(13), InvestigationFixture.Token, sivStatement.Id, Siv)).IsAccepted);
        Assert.True(rig.Ask("s-t6", Siv).IsAccepted);
        Assert.Equal("s1,s2", rig.Said(Siv));
    }

    private static string Snapshot(IntervieweeHoldings h) =>
        string.Join(";", h.Knowledge.Entries.Select(k => $"{k.Information.Content.Proposition}/{k.Information.Content.Polarity}"))
        + "|" + string.Join(";", h.Beliefs.Entries.Select(b => $"{b.Information.Content.Proposition}/{b.Certainty}"));

    // ==== persistence across separate encounters ===================================================================================================

    [Fact]
    public void The_presentation_and_the_account_survive_leaving_and_entering_the_interview_again_within_the_session()
    {
        var rig = new Rig();
        Assert.True(rig.Ask("e1-t1", Ragnar).IsAccepted);
        rig.Present(rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page1), Ragnar);

        // A first encounter ends here. Nothing of the interview is kept by the Player interface: holdings, plan and evaluator are rebuilt from the session state in the next one.
        var session = rig.Interviews.SessionFor(Ragnar);
        Assert.True(rig.Ask("e2-t1", Ragnar).IsAccepted);
        Assert.Equal("o,n1", rig.Said(Ragnar));
        Assert.True(rig.Ask("e3-t1", Ragnar).IsAccepted);
        Assert.Equal("o,n1", rig.Said(Ragnar));
        Assert.Same(session, rig.Interviews.SessionFor(Ragnar));
        Assert.Single(rig.Fixture.State.Presentations);

        // The transcript (the delivered words as they were) round-trips through its snapshot. The presentation log and the statement log are the session's own state: their
        // persistence is task 4.4 (no snapshot of them exists yet).
        var restored = InterviewTranscripts.Restore(rig.Interviews.Transcripts.Snapshot());
        Assert.Equal(rig.Delivered(Ragnar), string.Join(" | ", restored.For(Ragnar).SelectMany(t => t.Units).Select(u => u.DeliveredText)));
    }

    [Fact]
    public void A_character_without_a_confession_entry_never_confesses_under_any_presentation_and_any_cooperation()
    {
        foreach (var cooperation in new[] { 0, 1, 2, 3, 4 })
        {
            var rig = new Rig(cooperation);
            foreach (var record in new[]
            {
                rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page1), rig.Acquire(InvestigationFixture.Knife, AcquisitionMethod.Secure),
                rig.Acquire(Letter, AcquisitionMethod.Copy), rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Copy),
            })
            {
                rig.Present(record, Siv);
                Assert.True(rig.Ask($"s{cooperation}-{record}", Siv).IsAccepted);
            }

            Assert.Equal("s1", rig.Said(Siv));
        }
    }

    [Fact]
    public void The_outcome_of_the_whole_scenario_is_the_same_at_every_cooperation_level()
    {
        var expected = Flow(Real, 2);
        Assert.Equal("o|o|o|o,n1|o,n1|o,n1,n2", expected);
        foreach (var cooperation in new[] { 0, 1, 3, 4 })
        {
            Assert.Equal(expected, Flow(Real, cooperation));
        }
    }

    /// <summary>The scripted scenario. Returns what Ragnar had said after each step, so that two runs can be compared exactly.</summary>
    private static string Flow(EvaluatorFactory evaluator, int cooperation)
    {
        var rig = new Rig(cooperation, evaluator);
        var steps = new List<string>();
        var turn = 0;
        string After()
        {
            Assert.True(rig.Ask($"f{++turn}", Ragnar).IsAccepted);
            return rig.Said(Ragnar);
        }

        steps.Add(After());
        var weakRecords = new[] { rig.Acquire(Letter, AcquisitionMethod.Copy), rig.Acquire(Letter, AcquisitionMethod.Photograph), rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page2) };
        Assert.True(rig.Session.Execute(new AddNote(new CommandId(1), InvestigationFixture.Token, "Anteckning om de tre handlingarna.", weakRecords)).IsAccepted);
        foreach (var weak in weakRecords)
        {
            rig.Present(weak, Ragnar);
        }

        steps.Add(After());
        var page1 = rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph, InvestigationFixture.Page1);
        steps.Add(After());
        rig.Present(page1, Ragnar);
        steps.Add(After());
        rig.Present(rig.Acquire(Letter, AcquisitionMethod.Copy), Ragnar);
        steps.Add(After());
        rig.Present(rig.Acquire(InvestigationFixture.Knife, AcquisitionMethod.Secure), Ragnar);
        steps.Add(After());
        return string.Join("|", steps);
    }

    // ==== teeth: broken evaluators through the same scenario =========================================================================================

    private sealed class Probe(IDisclosureConditionEvaluator real, Func<PniEntry, ConditionOutcome?> replace) : IDisclosureConditionEvaluator
    {
        public ConditionOutcome Evaluate(PniEntry entry) => replace(entry) ?? real.Evaluate(entry);
    }

    private static ConditionOutcome? Satisfied(bool when) => when ? ConditionOutcome.Satisfied : null;

    private static bool IsEntry(PniEntry entry, string local) => entry.Id.ToString().EndsWith("/" + local, StringComparison.Ordinal);

    private static PniEntry WithCondition(PniEntry entry, DisclosureCondition? condition) =>
        new(entry.Id, entry.Person, entry.Topic, entry.Mode, entry.Permission, entry.Authorship, entry.Asserts, condition, entry.ContraryTo, entry.KnowledgeExemption, surface: entry.Surface);

    [Fact]
    public void Teeth_evaluators_that_count_use_cooperation_accept_unpresented_evidence_a_note_or_open_the_full_confession_from_the_partial_condition_are_detected()
    {
        var expected = Flow(Real, 2);
        var broken = new (string Name, EvaluatorFactory Make, int Cooperation)[]
        {
            ("counts presentations (two are enough)", (h, s, _) => new Probe(new TypedConditionEvaluator(h, s), e => Satisfied(e.Condition is not null && s.Presentations.Count(p => p.To.Equals(h.Person)) >= 2)), 2),
            ("accepts acquired but unpresented evidence", (h, s, _) => new Probe(new TypedConditionEvaluator(h, s), e => Satisfied(IsEntry(e, "n1") && s.Records.Any(r => r.Payload.Area is not null))), 2),
            ("uses cooperation", (h, s, c) => new Probe(new TypedConditionEvaluator(h, s), e => Satisfied(e.Condition is not null && c == 4)), 4),
            ("opens the full confession from the partial condition", (h, s, _) => new Probe(new TypedConditionEvaluator(h, s), e =>
                IsEntry(e, "n2") ? new TypedConditionEvaluator(h, s).Evaluate(WithCondition(e, h.Narratives.Entries.Single(x => IsEntry(x, "n1")).Condition)) : null), 2),
            ("accepts a note as evidence", (h, s, _) => new Probe(new TypedConditionEvaluator(h, s), e => Satisfied(e.Condition is not null && s.Notes.Count > 0)), 2),
        };

        foreach (var (name, make, cooperation) in broken)
        {
            Assert.NotEqual(expected, Flow(make, cooperation));
            Assert.True(name.Length > 0);
        }
    }
}
