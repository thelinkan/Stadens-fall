using StadensFall.Application.Commands;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 2.34 (Owner decision 2026-12-30, gate question 1, option (a)): the minimal M01 command <see cref="RecordAuthoredStatement"/> records an authored, disclosed statement through
/// the one serialised <see cref="GameSession"/> path. Acceptance, rejection without a change, idempotence and use at the boundary are checked on both synthetic definitions, through
/// the real content pipeline (nothing mocked). The interview semantics (cooperation, mood, time cost, transcripts, omission statements) are not tested here because the command has
/// none: they belong to tasks 3.10 and 7.5.
/// </summary>
public sealed class AuthoredStatementCommandTests
{
    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    private static RecordAuthoredStatement Command(Rig rig, AuthoredNarrative entry) =>
        Command(rig, new Reference<PersonKind>(entry.Person), Topic(entry.Topic));

    private static RecordAuthoredStatement Command(Rig rig, Reference<PersonKind> person, PropositionId topic) =>
        new(rig.NextId(), rig.World.Token, person, topic);

    private static PropositionId Topic(string id) => new(AuthoredId.Parse(id).Value);

    private static AuthoredNarrative Disclosing(Rig rig) => rig.World.Narratives.First(n => n.Discloses);

    private static AuthoredNarrative Withholding(Rig rig) => rig.World.Narratives.First(n => !n.Discloses);

    private static (int Statements, int Records, int Notes, int Presentations) Fingerprint(Rig rig) =>
        (rig.World.Statements.Count, rig.World.Investigation.Records.Count(), rig.World.Investigation.Notes.Count(), rig.World.Investigation.Presentations.Count());

    [Theory]
    [MemberData(nameof(Names))]
    public void An_authored_disclosing_entry_is_recorded_as_a_statement_that_the_player_has_heard(string name)
    {
        var rig = new Rig(name);
        var entry = Disclosing(rig);

        var result = rig.Session.Execute(Command(rig, entry));

        Assert.True(result.IsAccepted);
        var recorded = Assert.IsType<DomainEvent.StatementRecorded>(Assert.Single(result.Events));
        var heard = Assert.IsType<CommandOutput.StatementHeard>(result.Output);
        Assert.Equal(recorded.Statement, heard.Statement);

        // The statement is built from the authored entry only: speaker, assertions, mode and entry identity, and the session time.
        var statement = Assert.Single(rig.World.Statements.Entries);
        Assert.Equal(recorded.Statement, statement.Id);
        Assert.Equal(entry.Person, statement.Speaker.Target);
        Assert.Equal(entry.Asserts.AsEnumerable(), statement.Content.AsEnumerable());
        Assert.Equal(entry.Mode, statement.AssertionMode);
        Assert.Equal(StatementKind.Assertion, statement.Kind);
        Assert.Equal(new PniEntryId(AuthoredId.Parse(entry.EntryId).Value), statement.PermittedBy);
        Assert.Equal(rig.World.Clock.Now, statement.TimeMade);
        Assert.True(rig.World.KnownStatements.Knows(statement.Id));

        // Because the Player has heard it, the statement can be presented.
        Assert.True(rig.Session.Execute(new PresentStatement(rig.NextId(), rig.World.Token, statement.Id, new Reference<PersonKind>(rig.Person(rig.Spec.People[0].Alias)))).IsAccepted);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Asking_the_same_person_about_the_same_topic_again_records_nothing_new(string name)
    {
        var rig = new Rig(name);
        var entry = Disclosing(rig);
        var first = rig.Session.Execute(Command(rig, entry));
        var before = Fingerprint(rig);
        var statement = Assert.Single(rig.World.Statements.Entries);

        var again = rig.Session.Execute(Command(rig, entry));

        Assert.True(again.IsAccepted);
        Assert.Empty(again.Events);
        Assert.Equal(Assert.IsType<CommandOutput.StatementHeard>(first.Output).Statement, Assert.IsType<CommandOutput.StatementHeard>(again.Output).Statement);
        Assert.Equal(before, Fingerprint(rig));
        Assert.Same(statement, Assert.Single(rig.World.Statements.Entries));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_withholding_unknown_or_missing_entry_is_rejected_without_a_change_and_with_one_and_the_same_answer(string name)
    {
        var rig = new Rig(name);
        var withheld = Withholding(rig);
        var otherTopic = rig.World.Narratives.Select(n => n.Topic).First(t => !rig.World.Narratives.Any(n => n.Person == withheld.Person && n.Topic == t));
        var nobody = new Reference<PersonKind>(EntityId.Authored(EntityKind.Person, AuthoredId.Parse($"{rig.Namespace}:person/ingen").Value));
        var before = Fingerprint(rig);

        var results = new[]
        {
            rig.Session.Execute(Command(rig, withheld)),
            rig.Session.Execute(Command(rig, nobody, Topic(withheld.Topic))),
            rig.Session.Execute(Command(rig, rig.World.Player, Topic(withheld.Topic))),
            rig.Session.Execute(Command(rig, new Reference<PersonKind>(withheld.Person), Topic($"{rig.Namespace}:prop/ingen"))),

            // A person and a topic that both exist, but no entry joins them.
            rig.Session.Execute(Command(rig, new Reference<PersonKind>(withheld.Person), Topic(otherTopic))),
        };

        Assert.All(results, r =>
        {
            Assert.False(r.IsAccepted);
            Assert.Equal(RejectionReason.NotAvailable, r.Reason);
            Assert.Empty(r.Events);
            Assert.Null(r.Output);
        });
        Assert.Single(results.Select(r => r.Message!.Text).Distinct());
        Assert.Equal(before, Fingerprint(rig));
        Assert.Empty(rig.World.Statements.Entries);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_missing_argument_or_another_session_is_rejected_without_a_change(string name)
    {
        var rig = new Rig(name);
        var entry = Disclosing(rig);
        var before = Fingerprint(rig);

        var noPerson = rig.Session.Execute(new RecordAuthoredStatement(rig.NextId(), rig.World.Token, null!, Topic(entry.Topic)));
        var noTopic = rig.Session.Execute(new RecordAuthoredStatement(rig.NextId(), rig.World.Token, new Reference<PersonKind>(entry.Person), null!));
        var stale = rig.Session.Execute(new RecordAuthoredStatement(rig.NextId(), new SessionToken(Guid.NewGuid()), new Reference<PersonKind>(entry.Person), Topic(entry.Topic)));

        Assert.Equal(RejectionReason.InvalidRequest, noPerson.Reason);
        Assert.Equal(RejectionReason.InvalidRequest, noTopic.Reason);
        Assert.Equal(RejectionReason.StaleSession, stale.Reason);
        Assert.Equal(before, Fingerprint(rig));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_session_without_authored_narratives_rejects_the_command_and_changes_nothing(string name)
    {
        var rig = new Rig(name);
        var entry = Disclosing(rig);
        var statements = new StatementLog();
        var session = new GameSession(
            rig.World.Token,
            rig.World.Clock,
            rig.World.Investigation,
            statements,
            new SequentialGeneratedIdSource(CareerId.Parse("0123456789abcdef0123456789abcdef").Value, 50));

        var result = session.Execute(Command(rig, entry));

        Assert.Equal(RejectionReason.NotAvailable, result.Reason);
        Assert.Empty(statements.Entries);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_result_and_the_events_expose_no_relevance_truth_mode_or_authored_entry(string name)
    {
        var rig = new Rig(name);

        // Every person who discloses, including the mistaken and the lying one.
        foreach (var entry in rig.World.Narratives.Where(n => n.Discloses))
        {
            var result = rig.Session.Execute(Command(rig, entry));
            Assert.True(result.IsAccepted);
            var exposed = Rig.Exposed(result);
            Assert.DoesNotContain(entry.EntryId, exposed, StringComparison.Ordinal);
            Assert.DoesNotContain(entry.Topic, exposed, StringComparison.Ordinal);
            foreach (var forbidden in new[] { "Belief", "Observation", "Report", "Contrary", "Omission", "relevan", "Relevan", "AssertionMode", "PermittedBy" })
            {
                Assert.DoesNotContain(forbidden, exposed, StringComparison.Ordinal);
            }
        }

        // The Journal, the only player projection of the investigation, holds no statement.
        var journal = rig.Session.Journal(new StadensFall.Application.Queries.ViewerContext.Player());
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
