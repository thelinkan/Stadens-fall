using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 3.10 (replaces the tests of the M01 stand-in <c>RecordAuthoredStatement</c>, Owner decision 2026-12-30, gate question 1, option (a)): the interview commit <see cref="CommitInterviewTurn"/>
/// records what was said through the one serialised <see cref="GameSession"/> path. Acceptance, recording from the authored entry only, idempotence, the populate-known-statements integration
/// (<see cref="PresentStatement"/>), rejection without a change and use at the boundary are checked on both synthetic definitions through the real content pipeline (nothing mocked; the scripted
/// provider only for the harness path).
/// </summary>
public sealed class InterviewCommitTests
{
    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    private static AuthoredNarrative Disclosing(Rig rig) => rig.World.Narratives.First(n => n.Discloses);

    private static AuthoredNarrative Withholding(Rig rig) => rig.World.Narratives.First(n => !n.Discloses);

    private static (int Statements, int Records, int Notes, int Presentations, int Transcript) Fingerprint(Rig rig) =>
        (rig.World.Statements.Count, rig.World.Investigation.Records.Count(), rig.World.Investigation.Notes.Count(), rig.World.Investigation.Presentations.Count(), rig.World.Interviews.Transcripts.Turns.Count);

    [Theory]
    [MemberData(nameof(Names))]
    public void An_authored_disclosing_entry_is_recorded_as_a_statement_that_the_player_has_heard(string name)
    {
        var rig = new Rig(name);
        var entry = Disclosing(rig);

        var result = rig.Commit(entry.Person, entry.Topic);

        Assert.True(result.IsAccepted);
        var recorded = Assert.Single(result.Events.OfType<DomainEvent.StatementRecorded>());
        Assert.Contains(result.Events, e => e is DomainEvent.InterviewTurnCommitted);
        Assert.Equal(recorded.Statement, Assert.Single(Assert.IsType<CommandOutput.TurnCommitted>(result.Output).NewStatements));

        // The statement is built from the authored entry only: speaker, assertions, mode and entry identity, and the session time.
        var statement = Assert.Single(rig.World.Statements.Entries);
        Assert.Equal(recorded.Statement, statement.Id);
        Assert.Equal(entry.Person, statement.Speaker.Target);
        Assert.Equal(entry.Asserts.AsEnumerable(), statement.Content.AsEnumerable());
        Assert.Equal(entry.Mode, statement.AssertionMode);
        Assert.Equal(StatementKind.Assertion, statement.Kind);
        Assert.Equal(new PniEntryId(AuthoredId.Parse(entry.EntryId).Value), statement.PermittedBy);
        Assert.Equal(rig.World.Clock.Now, statement.TimeMade);
        Assert.Equal(MeaningIndependentCertainty.Default, statement.StatedCertainty);
        Assert.True(rig.World.KnownStatements.Knows(statement.Id));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void PresentStatement_is_accepted_for_a_statement_of_the_players_interview_and_rejected_identically_for_one_the_player_has_not_heard(string name)
    {
        var rig = new Rig(name);
        var entry = Disclosing(rig);
        var heardBy = new Reference<PersonKind>(rig.Person(rig.Spec.People[0].Alias));
        Assert.True(rig.Commit(entry.Person, entry.Topic).IsAccepted);
        var heard = Assert.Single(rig.World.Statements.Entries);

        // A statement that exists in the log but that no interview of the Player produced (another speaker, never learned), and one that does not exist at all.
        var unheardId = new StatementId(EntityIdentity.From(new GeneratedId(CareerId.Parse("0123456789abcdef0123456789abcdef").Value, 7_001)));
        Assert.Equal(StatementAppendOutcome.Appended, rig.World.Statements.Append(new Statement(unheardId, rig.World.Player, StatementKind.Assertion, entry.Asserts, Known.Unknown<TimeKnown>(), rig.World.Clock.Now, Certainty.Low, AssertionMode.Report)));
        var neverId = new StatementId(EntityIdentity.From(new GeneratedId(CareerId.Parse("0123456789abcdef0123456789abcdef").Value, 7_002)));

        Assert.True(rig.Session.Execute(new PresentStatement(rig.NextId(), rig.World.Token, heard.Id, heardBy)).IsAccepted);
        var unheard = rig.Session.Execute(new PresentStatement(rig.NextId(), rig.World.Token, unheardId, heardBy));
        var never = rig.Session.Execute(new PresentStatement(rig.NextId(), rig.World.Token, neverId, heardBy));
        Assert.False(unheard.IsAccepted);
        Assert.Equal(never.Reason, unheard.Reason);
        Assert.Equal(never.Message, unheard.Message);
        Assert.False(rig.World.KnownStatements.Knows(unheardId));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Committing_the_same_turn_again_or_asking_the_same_topic_again_records_no_second_statement(string name)
    {
        var rig = new Rig(name);
        var entry = Disclosing(rig);
        var first = rig.Commit(entry.Person, entry.Topic, "turn-a");
        var before = Fingerprint(rig);
        var statement = Assert.Single(rig.World.Statements.Entries);

        var sameTurn = rig.Commit(entry.Person, entry.Topic, "turn-a");
        Assert.True(sameTurn.IsAccepted);
        Assert.Empty(sameTurn.Events);
        Assert.Equal(Assert.IsType<CommandOutput.TurnCommitted>(first.Output).NewStatements, Assert.IsType<CommandOutput.TurnCommitted>(sameTurn.Output).NewStatements);
        Assert.Equal(before, Fingerprint(rig));

        // Another turn about the same entry: it is said again and lands in the transcript, but the statement log keeps the earlier statement (provisional, Owner question in the tracker).
        var again = rig.Commit(entry.Person, entry.Topic, "turn-b");
        Assert.True(again.IsAccepted);
        Assert.Empty(again.Events.OfType<DomainEvent.StatementRecorded>());
        Assert.Same(statement, Assert.Single(rig.World.Statements.Entries));
        Assert.Equal(before.Transcript + 1, rig.World.Interviews.Transcripts.Turns.Count);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_withholding_unknown_or_missing_entry_records_no_statement_and_teaches_the_player_nothing(string name)
    {
        var rig = new Rig(name);
        var withheld = Withholding(rig);
        var otherTopic = rig.World.Narratives.Select(n => n.Topic).First(t => !rig.World.Narratives.Any(n => n.Person == withheld.Person && n.Topic == t));

        // The withholding entry, a topic that the person has no entry for, and a topic that nobody has: each is an ordinary accepted turn with a neutral answer. Nothing is recorded.
        foreach (var result in new[] { rig.Commit(withheld.Person, withheld.Topic), rig.Commit(withheld.Person, otherTopic), rig.Commit(withheld.Person, $"{rig.Namespace}:prop/ingen") })
        {
            Assert.True(result.IsAccepted);
            Assert.Empty(result.Events.OfType<DomainEvent.StatementRecorded>());
            Assert.Empty(Assert.IsType<CommandOutput.TurnCommitted>(result.Output).NewStatements);
        }

        Assert.Empty(rig.World.Statements.Entries);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_missing_argument_another_session_or_a_session_without_interviews_is_rejected_without_a_change(string name)
    {
        var rig = new Rig(name);
        var entry = Disclosing(rig);
        var before = Fingerprint(rig);
        var interpretation = new ValidatedInterpretation("Fråga", [new QuestionUnit(0, "Fråga", UnitIntent.Question, [], null, null, null)]);
        var plan = ResponsePlanner.Plan(rig.World.HoldingsOf(entry.Person), interpretation, [new TopicSelection(0, new PropositionId(AuthoredId.Parse(entry.Topic).Value))]);
        var delivered = new[] { new DeliveredUnit(0, DeliveryKind.AuthoredFragments, DeterministicWording.FallbackText(CooperationShaping.Shape(plan, null).Units[0])!) };
        var person = new Reference<PersonKind>(entry.Person);
        var context = new ValidationContext(["Fråga"]);

        var noPerson = rig.Session.Execute(new CommitInterviewTurn(rig.NextId(), rig.World.Token, new TurnCommitId("x"), null!, interpretation, plan, delivered, context));
        var noPlan = rig.Session.Execute(new CommitInterviewTurn(rig.NextId(), rig.World.Token, new TurnCommitId("x"), person, interpretation, null!, delivered, context));
        var stale = rig.Session.Execute(new CommitInterviewTurn(rig.NextId(), new SessionToken(Guid.NewGuid()), new TurnCommitId("x"), person, interpretation, plan, delivered, context));
        var bare = new GameSession(
            rig.World.Token,
            rig.World.Clock,
            rig.World.Investigation,
            new StatementLog(),
            new SequentialGeneratedIdSource(CareerId.Parse("0123456789abcdef0123456789abcdef").Value, 50));
        var noInterviews = bare.Execute(new CommitInterviewTurn(rig.NextId(), rig.World.Token, new TurnCommitId("x"), person, interpretation, plan, delivered, context));

        Assert.Equal(RejectionReason.InvalidRequest, noPerson.Reason);
        Assert.Equal(RejectionReason.InvalidRequest, noPlan.Reason);
        Assert.Equal(RejectionReason.StaleSession, stale.Reason);
        Assert.Equal(RejectionReason.NotAvailable, noInterviews.Reason);
        Assert.Equal(before, Fingerprint(rig));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_result_the_events_and_the_transcript_expose_no_relevance_truth_mode_or_authored_entry(string name)
    {
        var rig = new Rig(name);

        // Every person who discloses, including the mistaken and the lying one.
        foreach (var entry in rig.World.Narratives.Where(n => n.Discloses))
        {
            var result = rig.Commit(entry.Person, entry.Topic);
            Assert.True(result.IsAccepted);
            var exposed = Rig.Exposed(result);
            Assert.DoesNotContain(entry.EntryId, exposed, StringComparison.Ordinal);
            Assert.DoesNotContain(entry.Topic, exposed, StringComparison.Ordinal);
            foreach (var forbidden in new[] { "Belief", "Observation", "Report", "Contrary", "Omission", "relevan", "Relevan", "AssertionMode", "PermittedBy" })
            {
                Assert.DoesNotContain(forbidden, exposed, StringComparison.Ordinal);
            }

            var transcript = Rig.Exposed(rig.Session.Transcript(new ViewerContext.Player(), new Reference<PersonKind>(entry.Person)));
            Assert.DoesNotContain(entry.EntryId, transcript, StringComparison.Ordinal);
            Assert.DoesNotContain(entry.Topic, transcript, StringComparison.Ordinal);
            Assert.DoesNotContain("statement", transcript, StringComparison.OrdinalIgnoreCase);
        }

        // The Journal, the only player projection of the investigation, holds no statement.
        var journal = rig.Session.Journal(new ViewerContext.Player());
        Assert.Empty(journal.Records);
        Assert.Empty(journal.Notes);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Every_scripted_question_leaves_exactly_one_statement_per_disclosing_entry_and_none_for_a_withholding_one(string name)
    {
        var rig = new Rig(name);

        foreach (var question in rig.Spec.Questions)
        {
            rig.Harness.Execute($"ask {question.PersonAlias} {question.Question}");
            rig.Harness.Execute($"ask {question.PersonAlias} {question.Question}");
        }

        var expected = rig.Spec.Questions
            .Select(q => rig.World.Narratives.First(n => n.Person == rig.Person(q.PersonAlias) && n.Topic == q.TopicId))
            .Where(n => n.Discloses)
            .Select(n => n.EntryId)
            .Order()
            .ToList();
        Assert.NotEmpty(expected);
        Assert.Contains(rig.World.Narratives, n => !n.Discloses);
        Assert.Equal(expected, rig.World.Statements.Entries.Select(s => s.PermittedBy!.Id.Value).Order().ToList());
        Assert.All(rig.World.Statements.Entries, s => Assert.True(rig.World.KnownStatements.Knows(s.Id)));
    }
}
