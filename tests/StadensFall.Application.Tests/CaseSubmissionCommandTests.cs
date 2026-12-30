using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using Xunit;
using static StadensFall.Application.Tests.InvestigationFixture;

namespace StadensFall.Application.Tests;

/// <summary>
/// Task 2.28 (R31, R32, OD-09 decision 9): the Submit command through <see cref="GameSession"/>. An invalid submission is rejected without any change and without calling the evaluator,
/// only acquired records can be selected, the evaluator sees only the selection, and the locked solution is unlocked by a successful outcome and by nothing else.
/// </summary>
public sealed class CaseSubmissionCommandTests
{
    private static readonly EntityId Anna = EntityId.Authored(EntityKind.Person, Authored("test:person/anna"));
    private static readonly EntityId Bertil = EntityId.Authored(EntityKind.Person, Authored("test:person/bertil"));
    private const string SolutionText = "Anna gjorde det.";

    /// <summary>A real evaluator that counts its calls, to prove that it is not called for an invalid submission.</summary>
    private sealed class CountingEvaluator : ICaseEvaluator
    {
        private readonly CaseEvaluator _inner = new();

        public int Calls { get; private set; }

        public EvaluationOutcome Evaluate(Submission submission, IReadOnlyList<AcquiredRecord> submittedRecords, ScenarioRules rules)
        {
            Calls++;
            return _inner.Evaluate(submission, submittedRecords, rules);
        }
    }

    private sealed class Rig
    {
        private long _command = 1_000;

        public Rig(bool withEvaluation = true)
        {
            Fixture = new InvestigationFixture();
            var knife = new EvidenceItem(
                new EvidenceItemId(Authored("test:item/knife")), new SourceOrigin(Knife), null, [], [new EvidenceRelation(Prop("means"), RelationKind.Supports, EvidenceStrength.Strong)]);
            var letter = new EvidenceItem(
                new EvidenceItemId(Authored("test:item/letter")), new SourceOrigin(Letter), null, [], [new EvidenceRelation(Prop("opportunity"), RelationKind.Supports, EvidenceStrength.Indication)]);
            var page1 = new EvidenceItem(
                new EvidenceItemId(Authored("test:item/page1")), new SourceOrigin(Diary), Page1, [], [new EvidenceRelation(Prop("opportunity"), RelationKind.Contradicts, EvidenceStrength.Strong)]);
            Rules = new ScenarioRules(
                Anna,
                [knife, letter, page1],
                [],
                [new EvidenceCombination("route", [new Requirement("means", Prop("means"), EvidenceStrength.Strong), new Requirement("opportunity", Prop("opportunity"), EvidenceStrength.Indication)])],
                [new EvidenceCombination("means-only", [new Requirement("means", Prop("means"), EvidenceStrength.Indication)])],
                [new CounterEvidenceRule(
                    "diary-defeat",
                    new CounterTrigger(new PropositionPattern(Prop("opportunity"), RelationKind.Contradicts), null),
                    null,
                    new SubmissionTarget(),
                    CounterEffect.Defeat)],
                []);
            Store = new SolutionStore(new Solution(Authored("test:mystery/m"), SolutionText));
            Evaluator = new CountingEvaluator();
            Session = new GameSession(
                Token,
                Fixture.Clock,
                Fixture.State,
                Fixture.Statements,
                new SequentialGeneratedIdSource(CareerId.Parse(CareerHex).Value, 500),
                Fixture.Diagnostics,
                caseEvaluation: withEvaluation ? new CaseEvaluationAccess(Evaluator, Rules, Store) : null);
        }

        public InvestigationFixture Fixture { get; }

        public ScenarioRules Rules { get; }

        public SolutionStore Store { get; }

        public CountingEvaluator Evaluator { get; }

        public GameSession Session { get; }

        public RecordId AcquireRecord(EntityId source, AcquisitionMethod method = AcquisitionMethod.Photograph, CaptureAreaId? area = null)
        {
            var result = area is null ? Fixture.Acquire(source, method) : Fixture.AcquireArea(source, area);
            Assert.True(result.IsAccepted);
            return Assert.IsType<DomainEvent.RecordAcquired>(Assert.Single(result.Events)).Record;
        }

        public CommandResult Submit(Submission? submission) => Session.Execute(new SubmitCase(new CommandId(++_command), Token, submission!));

        public CommandResult Submit(EntityId suspect, params RecordId[] records) => Submit(new Submission([suspect], records));
    }

    private static PropositionId Prop(string local) => new(Authored("test:prop/" + local));

    [Fact]
    public void A_successful_submission_gives_qualitative_feedback_only_and_unlocks_the_solution_for_voluntary_viewing()
    {
        var rig = new Rig();
        var knife = rig.AcquireRecord(Knife);
        var letter = rig.AcquireRecord(Letter, AcquisitionMethod.Copy);
        Assert.Null(rig.Session.ViewSolution());

        var result = rig.Submit(Anna, knife, letter);
        Assert.True(result.IsAccepted);
        Assert.Equal(FeedbackCategory.CaseSupported, Assert.IsType<DomainEvent.CaseSubmitted>(Assert.Single(result.Events)).Category);
        Assert.Equal(FeedbackCategory.CaseSupported, Assert.IsType<CommandOutput.CaseFeedback>(result.Output).Meaning.Category);

        // The solution is never part of the result or the Journal. It is available only by the explicit view.
        Assert.DoesNotContain(SolutionText, result.ToString(), StringComparison.Ordinal);
        Assert.Equal(SolutionText, rig.Session.ViewSolution()!.Text);
    }

    [Fact]
    public void Rejected_and_supplemented_submissions_are_non_terminal_and_never_unlock_the_solution()
    {
        var rig = new Rig();
        var knife = rig.AcquireRecord(Knife);
        var letter = rig.AcquireRecord(Letter, AcquisitionMethod.Copy);

        // The correct suspect with only part of the support: supplementation through the authored combination, the same answer for another suspect.
        var correct = rig.Submit(Anna, knife);
        var incorrect = rig.Submit(Bertil, knife);
        Assert.Equal(FeedbackCategory.SupportIncomplete, Assert.IsType<CommandOutput.CaseFeedback>(correct.Output).Meaning.Category);
        Assert.Equal(Assert.IsType<CommandOutput.CaseFeedback>(correct.Output), Assert.IsType<CommandOutput.CaseFeedback>(incorrect.Output));

        // Supplementation never reveals the solution (R32.6).
        Assert.Null(rig.Session.ViewSolution());

        // Rejected: an incorrect suspect with a sufficient selection, and the correct suspect with no supporting records.
        Assert.Equal(FeedbackCategory.NoCaseEstablished, Assert.IsType<CommandOutput.CaseFeedback>(rig.Submit(Bertil, letter).Output).Meaning.Category);
        Assert.Null(rig.Session.ViewSolution());
        Assert.Equal(FeedbackCategory.NoCaseEstablished, Assert.IsType<CommandOutput.CaseFeedback>(rig.Submit(Anna).Output).Meaning.Category);
        Assert.Null(rig.Session.ViewSolution());

        // A later, better submission is evaluated on its own selection only (R31.10).
        Assert.Equal(FeedbackCategory.CaseSupported, Assert.IsType<CommandOutput.CaseFeedback>(rig.Submit(Anna, knife, letter).Output).Meaning.Category);
        Assert.NotNull(rig.Session.ViewSolution());
    }

    [Fact]
    public void Only_the_selected_records_are_evaluated_so_an_acquired_but_unsubmitted_record_changes_nothing()
    {
        var rig = new Rig();
        var knife = rig.AcquireRecord(Knife);
        _ = rig.AcquireRecord(Letter, AcquisitionMethod.Copy);
        var diary = rig.AcquireRecord(Diary, AcquisitionMethod.Photograph, Page1);

        // Selecting the knife alone is not enough even though the letter is acquired, and the contradicting diary page, acquired and unsubmitted, does nothing.
        Assert.Equal(FeedbackCategory.SupportIncomplete, Assert.IsType<CommandOutput.CaseFeedback>(rig.Submit(Anna, knife).Output).Meaning.Category);

        // Submitted, the contradicting page defeats the otherwise sufficient selection.
        var letterRecord = rig.Fixture.State.Records.Single(r => r.OriginalSource == Letter).Id;
        var defeated = rig.Submit(Anna, knife, letterRecord, diary);
        Assert.Equal(FeedbackCategory.SupportIncomplete, Assert.IsType<CommandOutput.CaseFeedback>(defeated.Output).Meaning.Category);
        Assert.Null(rig.Session.ViewSolution());
    }

    [Fact]
    public void An_invalid_submission_is_rejected_without_calling_the_evaluator_or_changing_anything()
    {
        var rig = new Rig();
        var knife = rig.AcquireRecord(Knife);
        var before = Fingerprint(rig.Fixture.State);
        var storeBefore = rig.Store.Capture();
        var location = EntityId.Authored(EntityKind.Location, Authored("test:location/kitchen"));
        var unknownRecord = new RecordId(EntityIdentity.From(new GeneratedId(CareerId.Parse(CareerHex).Value, 9_999)));

        var invalid = new[]
        {
            rig.Submit((Submission?)null),
            rig.Submit(new Submission([], [knife])),
            rig.Submit(new Submission([Anna, Bertil], [knife])),
            rig.Submit(new Submission([null!], [knife])),
            rig.Submit(new Submission([location], [knife])),
            rig.Submit(new Submission([Anna], [knife, unknownRecord])),
            rig.Submit(new Submission([Anna], [knife, null!])),
        };
        foreach (var result in invalid)
        {
            Assert.False(result.IsAccepted);
            Assert.Equal(RejectionReason.InvalidRequest, result.Reason);
            Assert.Empty(result.Events);
            Assert.Null(result.Output);
        }

        Assert.Equal(0, rig.Evaluator.Calls);
        Assert.Equal(before, Fingerprint(rig.Fixture.State));
        Assert.Equal(storeBefore, rig.Store.Capture());
        Assert.Equal(invalid.Length, rig.Fixture.Diagnostics.Details.Count(d => d.StartsWith(nameof(SubmitCase), StringComparison.Ordinal)));
    }

    [Fact]
    public void A_session_without_a_case_evaluation_and_a_stale_session_reject_the_command_alike()
    {
        var bare = new Rig(withEvaluation: false);
        var knife = bare.AcquireRecord(Knife);
        var result = bare.Submit(Anna, knife);
        Assert.Equal(RejectionReason.NotAvailable, result.Reason);
        Assert.Null(bare.Session.ViewSolution());

        var rig = new Rig();
        var stale = rig.Session.Execute(new SubmitCase(new CommandId(1), new SessionToken(Guid.NewGuid()), new Submission([Anna], [])));
        Assert.Equal(RejectionReason.StaleSession, stale.Reason);
        Assert.Equal(0, rig.Evaluator.Calls);
    }

    [Fact]
    public void Restoring_the_case_start_backup_makes_the_solution_inaccessible_again()
    {
        var rig = new Rig();
        var atStart = rig.Store.Capture();
        var knife = rig.AcquireRecord(Knife);
        var letter = rig.AcquireRecord(Letter, AcquisitionMethod.Copy);
        rig.Submit(Anna, knife, letter);
        Assert.NotNull(rig.Session.ViewSolution());

        rig.Store.Restore(atStart);
        Assert.Null(rig.Session.ViewSolution());

        rig.Submit(Anna, knife, letter);
        rig.Store.RestoreCaseStartBackup();
        Assert.Null(rig.Session.ViewSolution());
    }

    [Fact]
    public void A_submission_does_not_change_the_Journal_or_the_investigation_state()
    {
        var rig = new Rig();
        var knife = rig.AcquireRecord(Knife);
        var journalBefore = rig.Session.Journal(new ViewerContext.Player()).Records.Count;
        var before = Fingerprint(rig.Fixture.State);
        rig.Submit(Anna, knife);
        Assert.Equal(journalBefore, rig.Session.Journal(new ViewerContext.Player()).Records.Count);
        Assert.Equal(before, Fingerprint(rig.Fixture.State));
    }
}
