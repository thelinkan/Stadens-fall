using System.Reflection;
using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 2.32 (M01-W06), records, statements, the solution and hidden facts: core verification on both synthetic definitions, through the real pipeline and the
/// <see cref="GameSession"/> command boundary.
/// <para>
/// <b>Stand-ins, stated plainly.</b> (1) The solution-store tests that restore state use <see cref="SolutionStore.Capture"/>, <see cref="SolutionStore.Restore"/> and
/// <see cref="SolutionStore.RestoreCaseStartBackup"/> as the M01 stand-in for failure and retry: there is no case lifecycle yet (<c>ClosedFailed</c> belongs to R33) and no real
/// backup or restore (persistence wiring is deferred to 4.2, 4.4 and 4.7). No lifecycle semantics are invented here. (2) The statement tests use the harness verb <c>ask</c>, which
/// records the authored statement through the session command <c>RecordAuthoredStatement</c> (Owner decision 2026-12-30), a minimal M01 command that 3.10 replaces or absorbs
/// and that has no interview semantics. (3) A source that becomes unavailable is changed by a direct call as at 2.24 (<see cref="Rig.MakeInaccessible"/>).
/// </para>
/// </summary>
public sealed class RecordAndSolutionVerificationTests
{
    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    [Theory]
    [MemberData(nameof(Names))]
    public void An_acquired_record_is_a_preserved_snapshot_that_a_later_change_of_its_source_never_alters(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        rig.Do(plan.Presence, plan.Key); // r1 a photograph or copy, r2 the secured original
        var before = rig.Session.Journal(new ViewerContext.Player()).Records.ToList();
        Assert.Equal(2, before.Count);

        // The content of the source changes later in the world.
        rig.World.Clock.Advance(60_000);
        var now = rig.World.Clock.Now;
        var source = rig.World.Investigation.FindSource(rig.SourceId(plan.PresenceSource))!;
        source.Content.Record(new Dated<string>("Texten har ändrats efteråt.", TimeInterval.StartingAt(now), ValueSource.Authored), now);

        // Reading shows the new text. The earlier records are exactly as they were, and they evaluate as before.
        var reading = rig.Session.Execute(new InspectSource(rig.NextId(), rig.World.Token, source.Id));
        Assert.Equal("Texten har ändrats efteråt.", Assert.IsType<CommandOutput.SourceReading>(reading.Output).Text);
        Assert.Equal(before, rig.Session.Journal(new ViewerContext.Player()).Records);
        Assert.DoesNotContain("ändrats", Rig.Exposed(rig.Session.Journal(new ViewerContext.Player())), StringComparison.Ordinal);
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Right, "r1", "r2")));

        // A new acquisition is a new record that holds the new text. The first one keeps the old one, and the order and identities of the records are unchanged.
        var photo = rig.Session.Execute(new Acquire(rig.NextId(), rig.World.Token, source.Id, AcquisitionMethod.Photograph, rig.World.Player));
        Assert.True(photo.IsAccepted);
        var after = rig.Session.Journal(new ViewerContext.Player()).Records;
        Assert.Equal(3, after.Count);
        Assert.Equal(before, after.Take(2));
        Assert.Equal("Texten har ändrats efteråt.", after[2].Text);
        Assert.NotEqual(before[0].Text, after[2].Text);

        // The secured original is not secured twice, and the record of the first securing stays.
        var again = rig.Session.Execute(new Acquire(rig.NextId(), rig.World.Token, rig.SourceId(plan.KeySource), AcquisitionMethod.Secure, rig.World.Player));
        Assert.Equal(RejectionReason.AlreadyDone, again.Reason);
        Assert.Equal(3, rig.World.Investigation.Records.Count);
        Assert.Equal(Custody.SecuredAtStation, rig.World.Investigation.FindSource(rig.SourceId(plan.KeySource))!.Custody);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_misleading_informant_and_a_liar_keep_their_statements_and_presenting_them_changes_no_fact_or_evaluation(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        rig.Do(plan.Presence, plan.Key); // r1, r2
        var records = new[] { rig.Record("r1"), rig.Record("r2") };
        var outcomeBefore = rig.Evaluate(rig.Person(plan.Right), records);
        Assert.Equal(OutcomeKind.Successful, outcomeBefore.Kind);

        // Every scripted question is asked. A person whose authored entry discloses leaves one statement, built from the authored entry. A person who withholds leaves none.
        var disclosing = new List<(SpecQuestion Question, AuthoredNarrative Entry)>();
        foreach (var question in rig.Spec.Questions)
        {
            rig.Harness.Execute($"ask {question.PersonAlias} {question.Question}");
            var entry = rig.World.Narratives.First(n => n.Person == rig.Person(question.PersonAlias) && n.Topic == question.TopicId);
            if (entry.Discloses)
            {
                disclosing.Add((question, entry));
            }
            else
            {
                Assert.DoesNotContain(rig.World.Statements.Entries, s => s.Speaker.Target.Equals(entry.Person));
            }
        }

        var statements = rig.World.Statements.Entries.ToList();
        Assert.Equal(disclosing.Count, statements.Count);
        Assert.Contains(disclosing, d => d.Entry.Mode == AssertionMode.IntentionallyContraryToBelief);
        Assert.Contains(disclosing, d => d.Entry.Mode == AssertionMode.Observation);
        Assert.Contains(disclosing, d => d.Entry.Mode is AssertionMode.Belief or AssertionMode.Report);
        foreach (var (question, entry) in disclosing)
        {
            // The statement keeps what was said and how it was said (mistaken belief, hearsay, observation or intentional falsehood) exactly as authored.
            var statement = Assert.Single(statements, s => s.Speaker.Target.Equals(rig.Person(question.PersonAlias)));
            Assert.Equal(entry.Mode, statement.AssertionMode);
            Assert.True(entry.Asserts.SequenceEqual(statement.Content));
        }

        // Presenting every heard statement and every record to every person is accepted and records only the act.
        var presented = 0;
        foreach (var alias in Enumerable.Range(1, statements.Count).Select(i => "s" + i))
        {
            foreach (var person in rig.World.People.Values)
            {
                var result = rig.Session.Execute(new PresentStatement(rig.NextId(), rig.World.Token, rig.Harness.Statement(alias)!, new Reference<PersonKind>(person)));
                Assert.True(result.IsAccepted);
                presented++;
            }
        }

        foreach (var record in records)
        {
            Assert.True(rig.Session.Execute(new PresentRecord(rig.NextId(), rig.World.Token, record.Id, new Reference<PersonKind>(rig.Person(plan.Wrong)))).IsAccepted);
            presented++;
        }

        Assert.Equal(presented, rig.World.Investigation.Presentations.Count);

        // No statement was replaced, retracted or rewritten, and the evaluation of the records is exactly what it was: statements are not evidence at M01.
        Assert.Equal(statements.Count, rig.World.Statements.Count);
        Assert.True(statements.Zip(rig.World.Statements.Entries).All(pair => ReferenceEquals(pair.First, pair.Second)));
        Assert.Equal(outcomeBefore, rig.Evaluate(rig.Person(plan.Right), records));
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Right, "r1", "r2")));

        // Structural: no command can reach the objective facts (R9.2, R9.9). The mutator that a handler receives has no member of that type.
        Assert.DoesNotContain(typeof(ISessionMutator).GetProperties(), p => p.PropertyType == typeof(WorldFacts));
        Assert.DoesNotContain(typeof(ISessionMutator).GetMethods(), m => m.ReturnType == typeof(WorldFacts) || m.GetParameters().Any(x => x.ParameterType == typeof(WorldFacts)));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_solution_is_obtainable_only_by_request_after_a_successful_submission_and_is_never_part_of_any_result(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        var text = rig.Spec.SolutionText;

        // Locked from the start, through reading, preserving, interviewing, notes and presentations.
        Assert.Null(rig.Session.ViewSolution());
        var firstQuestion = rig.Spec.Questions[0];
        rig.Do($"inspect {plan.PresenceSource}", plan.Presence, plan.Key, plan.Motive, "note En anteckning.", "journal", $"ask {firstQuestion.PersonAlias} {firstQuestion.Question}");
        Assert.Null(rig.Session.ViewSolution());

        // Not by a rejection, a request for supplementation, an incorrect suspect with the full route, or an invalid submission.
        Assert.Equal(FeedbackCategory.NoCaseEstablished, Rig.Category(rig.Submit(plan.Right, "r1")));
        Assert.Null(rig.Session.ViewSolution());
        Assert.Equal(FeedbackCategory.SupportIncomplete, Rig.Category(rig.Submit(plan.Right, "r2")));
        Assert.Null(rig.Session.ViewSolution());
        Assert.NotEqual(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Wrong, "r1", "r2", "r3")));
        Assert.Null(rig.Session.ViewSolution());
        Assert.False(rig.SubmitIds([], [rig.Id("r1"), rig.Id("r2")]).IsAccepted);
        Assert.Null(rig.Session.ViewSolution());

        // The successful submission does not show it: neither the result, nor the event, nor the journal contains it. It is a separate request.
        var success = rig.Submit(plan.Right, "r1", "r2");
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(success));
        Assert.IsNotType<SolutionReveal>(success.Output);
        var exposed = Rig.Exposed(success, rig.Session.Journal(new ViewerContext.Player()));
        Assert.DoesNotContain(text[..40], exposed, StringComparison.Ordinal);

        // On request, after success, it is available, and it stays available. It is the text of this definition and not of the other one.
        var reveal = rig.Session.ViewSolution();
        Assert.Equal(text, reveal!.Text);
        Assert.Equal(reveal, rig.Session.ViewSolution());
        Assert.All(SyntheticSpecs.All.Where(s => s.Name != name), other => Assert.DoesNotContain(other.SolutionText[..40], reveal.Text, StringComparison.Ordinal));

        // A later insufficient submission neither hides nor adds anything.
        Assert.Equal(FeedbackCategory.NoCaseEstablished, Rig.Category(rig.Submit(plan.Right, "r1")));
        Assert.Equal(reveal, rig.Session.ViewSolution());
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_solution_store_is_locked_again_by_the_case_start_backup_and_a_retry_cannot_view_it(string name)
    {
        // M01 stand-in for failure and retry (see the class remarks): the store's own capture and restore, and a fresh world of the same definition as the restored case start.
        var rig = new Rig(name);
        var plan = rig.Plan;
        var store = rig.World.Solution;
        rig.Do(plan.Presence, plan.Key); // r1, r2
        var save = store.Capture();
        Assert.False(save.Unlocked);
        Assert.Equal(["Unlocked"], typeof(SolutionStoreState).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.Name != "EqualityContract").Select(p => p.Name));

        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Right, "r1", "r2")));
        Assert.NotNull(rig.Session.ViewSolution());
        var afterSuccess = store.Capture();
        Assert.True(afterSuccess.Unlocked);

        // Restoring the Case_Start_Backup locks it again, whatever it was, and rejections, supplementation and an incorrect suspect do not unlock it.
        store.RestoreCaseStartBackup();
        Assert.Null(rig.Session.ViewSolution());
        Assert.Equal(FeedbackCategory.NoCaseEstablished, Rig.Category(rig.Submit(plan.Right, "r1")));
        Assert.Equal(FeedbackCategory.SupportIncomplete, Rig.Category(rig.Submit(plan.Right, "r2")));
        Assert.NotEqual(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Wrong, "r1", "r2")));
        Assert.Null(rig.Session.ViewSolution());

        // A loaded save returns the state it captured: after the success it is unlocked, before it, locked.
        store.Restore(afterSuccess);
        Assert.NotNull(rig.Session.ViewSolution());
        store.Restore(save);
        Assert.Null(rig.Session.ViewSolution());

        // The retry succeeds again on its own merit.
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Right, "r1", "r2")));
        Assert.NotNull(rig.Session.ViewSolution());

        // A fresh world of the same definition (the restored case start) is locked and independent of the world that was solved.
        var fresh = SyntheticWorld.Build(rig.Spec);
        Assert.Null(fresh.Session.ViewSolution());
        Assert.False(fresh.Solution.IsUnlocked);
        Assert.NotNull(rig.Session.ViewSolution());
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Player_facing_queries_and_outputs_never_expose_protected_truth_rules_or_the_solution_before_success(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        var results = new List<CommandResult>();

        // Read, preserve and present every source, interview everyone, use the archive and submit several selections. Every command result is collected.
        foreach (var source in rig.Spec.Sources)
        {
            var id = rig.SourceId(source.Alias);
            results.Add(rig.Session.Execute(new InspectSource(rig.NextId(), rig.World.Token, id)));
            var method = source.Kind == SourceKind.Document ? AcquisitionMethod.Copy : AcquisitionMethod.Secure;
            results.Add(rig.Session.Execute(new Acquire(rig.NextId(), rig.World.Token, id, method, rig.World.Player)));
        }

        var asked = string.Join("\n", rig.Spec.Questions.Select(q => $"ask {q.PersonAlias} {q.Question}"));
        var transcript = rig.Do(
            asked,
            "statements",
            "journal",
            "archive-search",
            "archive-open sammanfattning",
            "archive-acquire sammanfattning",
            "present s1 " + rig.Spec.People[0].Alias,
            "present r1 " + rig.Spec.People[0].Alias,
            $"submit {plan.Right}");
        var all = rig.World.Investigation.Records.Select(r => r.Id).ToList();
        results.Add(rig.SubmitIds([rig.Person(plan.Wrong)], all));
        results.Add(rig.SubmitIds([rig.Person(plan.Right)], []));
        Assert.Null(rig.Session.ViewSolution());

        // The successful submission is collected last: even it must not carry the solution. Its records are the ones that preserve the means and the opportunity.
        var route = rig.World.Investigation.Records
            .Where(r => r.OriginalSource == rig.SourceId(plan.KeySource) || r.OriginalSource == rig.SourceId(plan.PresenceSource))
            .Select(r => r.Id)
            .ToList();
        var success = rig.SubmitIds([rig.Person(plan.Right)], route);
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(success));
        results.Add(success);

        // The journal is read last: it holds everything that the Player acquired.
        var journal = rig.Session.Journal(new ViewerContext.Player());
        var exposed = Rig.Exposed(journal, results, transcript);

        var forbidden = new List<string>
        {
            rig.Spec.SolutionText,
            rig.Spec.SolutionText[..40],
            rig.World.Rules.Suspect.Identity.Text,
            $"{rig.Namespace}:item/",
            $"{rig.Namespace}:prop/",
            $"{rig.Namespace}:evaluation/",
            $"{rig.Namespace}:dependency/",
            "Successful",
            "SupplementationRequested",
            "Strong",
            "Indication",
            "Supports",
            "Contradicts",
        };
        forbidden.AddRange(rig.World.Narratives.Select(n => n.EntryId));
        foreach (var text in forbidden)
        {
            Assert.DoesNotContain(text, exposed, StringComparison.Ordinal);
        }

        // Control that the scan can see: what the Player legitimately holds is in the exposed text (otherwise the absence above would prove nothing).
        Assert.Contains(rig.Spec.Sources.Single(s => s.Alias == plan.KeySource).Text, exposed, StringComparison.Ordinal);
        Assert.Contains("Åklagaren:", exposed, StringComparison.Ordinal);

        // No relevance, ranking, count or mark on a journal entry, and no protected member on any player-facing type.
        foreach (var type in new[] { typeof(JournalRecordEntry), typeof(JournalNoteEntry), typeof(JournalView), typeof(CommandResult), typeof(FeedbackMeaning) })
        {
            Assert.DoesNotContain(type.GetProperties(), p => p.GetCustomAttribute<NotForPlayerProjectionAttribute>() is not null || p.PropertyType.GetCustomAttribute<NotForPlayerProjectionAttribute>() is not null);
        }

        // Other viewers get an empty journal, so the Player's record is not available through another view.
        var colleague = rig.Session.Journal(new ViewerContext.Colleague(new Reference<PersonKind>(rig.Person(plan.Wrong))));
        var interviewee = rig.Session.Journal(new ViewerContext.Interviewee(new Reference<PersonKind>(rig.Person(plan.Wrong))));
        Assert.Empty(colleague.Records);
        Assert.Empty(interviewee.Records);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_source_that_is_only_read_and_every_archive_entry_that_is_not_acquired_are_absent_from_the_journal(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        rig.Do($"inspect {plan.KeySource}", $"inspect {plan.PresenceSource}", "archive-search", "archive-open sammanfattning");

        var journal = rig.Session.Journal(new ViewerContext.Player());
        Assert.Empty(journal.Records);
        Assert.Empty(journal.Notes);
        Assert.Empty(rig.World.Investigation.Records);

        // The archive entry stays out until it is acquired, and the acquired record names its archive origin and not a source.
        rig.Do("archive-acquire sammanfattning");
        var entry = Assert.Single(rig.Session.Journal(new ViewerContext.Player()).Records);
        Assert.NotNull(entry.ArchiveEntry);
        Assert.Null(entry.OriginalSource);
    }
}
