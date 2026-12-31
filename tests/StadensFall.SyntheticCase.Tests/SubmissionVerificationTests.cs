using System.Reflection;
using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Investigation;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 2.32 (M01-W06), submissions: core verification of the case evaluation on both synthetic definitions, through the real pipeline and the <see cref="GameSession"/> command
/// boundary. Every test builds its own world and performs only player actions (harness verbs and <c>SubmitCase</c>). The smoke checks of task 2.31 are not repeated here.
/// <para>
/// Statements are not evidence at M01 (known limitation 2 of 2.31): the evaluator reads acquired records only. The harness verb <c>ask</c> that records statements goes through the session
/// command <c>RecordAuthoredStatement</c> (Owner decision 2026-12-30), a minimal M01 command that 3.10 replaces or absorbs, and is used only by the statement tests of this task.
/// </para>
/// </summary>
public sealed class SubmissionVerificationTests
{
    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    [Theory]
    [MemberData(nameof(Names))]
    public void Rejected_supplementation_and_successful_submissions_give_their_own_closed_category_and_only_success_unlocks_the_solution(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        rig.Do(plan.Presence, plan.Key); // r1 the opportunity, r2 the means

        // Nothing that makes a case: rejected. The result carries one event with the category and nothing else.
        var rejected = rig.Submit(plan.Right, "r1");
        Assert.Equal(FeedbackCategory.NoCaseEstablished, Rig.Category(rejected));
        Assert.Equal(new DomainEvent.CaseSubmitted(FeedbackCategory.NoCaseEstablished), Assert.Single(rejected.Events));
        Assert.Null(rig.Session.ViewSolution());

        // Something that supports a case, but not enough: supplementation.
        var supplement = rig.Submit(plan.Right, "r2");
        Assert.Equal(FeedbackCategory.SupportIncomplete, Rig.Category(supplement));
        Assert.Equal(new DomainEvent.CaseSubmitted(FeedbackCategory.SupportIncomplete), Assert.Single(supplement.Events));
        Assert.Null(rig.Session.ViewSolution());

        // The means and the opportunity together: successful, and only now is the solution obtainable (not shown by the submission itself).
        var success = rig.Submit(plan.Right, "r1", "r2");
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(success));
        Assert.Equal(new DomainEvent.CaseSubmitted(FeedbackCategory.CaseSupported), Assert.Single(success.Events));
        Assert.NotNull(rig.Session.ViewSolution());

        // Negative control: the same suspect and the same records evaluated again give the same answer, so the three results above are not the effect of an earlier submission.
        Assert.Equal(FeedbackCategory.NoCaseEstablished, Rig.Category(rig.Submit(plan.Right, "r1")));
        Assert.Equal(FeedbackCategory.SupportIncomplete, Rig.Category(rig.Submit(plan.Right, "r2")));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_wrong_suspicion_does_not_fail_the_case_and_a_later_correct_submission_can_still_succeed(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        rig.Do(plan.Presence, plan.Key); // r1, r2

        // The incorrect suspect, with support that applies to anyone, is a request for supplementation. With nothing that applies, a rejection. Neither is terminal.
        Assert.Equal(FeedbackCategory.SupportIncomplete, Rig.Category(rig.Submit(plan.Wrong, "r2")));
        Assert.Equal(FeedbackCategory.NoCaseEstablished, Rig.Category(rig.Submit(plan.Wrong, "r1")));

        // Even the records that make the correct suspect succeed never make the incorrect one succeed, and the solution stays locked.
        var wrongWithFullRoute = Rig.Category(rig.Submit(plan.Wrong, "r1", "r2"));
        Assert.NotEqual(FeedbackCategory.CaseSupported, wrongWithFullRoute);
        Assert.Null(rig.Session.ViewSolution());

        // The investigation continues: the preserved records are intact and the Player can still read, acquire and submit.
        Assert.Equal(2, rig.World.Investigation.Records.Count);
        Assert.True(rig.Session.Execute(new InspectSource(rig.NextId(), rig.World.Token, rig.SourceId(plan.PresenceSource))).IsAccepted);
        rig.Do(plan.Motive); // r3
        Assert.Equal(3, rig.World.Investigation.Records.Count);

        // A later, correct submission succeeds, and only then the solution is obtainable.
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Right, "r1", "r2")));
        Assert.NotNull(rig.Session.ViewSolution());
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void An_uncollected_source_is_not_in_the_journal_cannot_be_submitted_and_adds_nothing_to_a_submission(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;

        // The means is only read, not preserved. The opportunity is preserved (r1).
        var reading = rig.Do($"inspect {plan.KeySource}", plan.Presence);
        Assert.Contains("Du läser: ", reading, StringComparison.Ordinal);
        var journal = rig.Session.Journal(new ViewerContext.Player());
        var entry = Assert.Single(journal.Records);
        Assert.Equal(rig.SourceId(plan.PresenceSource), entry.OriginalSource);
        Assert.DoesNotContain(rig.Spec.Sources.Single(s => s.Alias == plan.KeySource).Text, Rig.Exposed(journal), StringComparison.Ordinal);

        // What was only read has no effect on the evaluation: the opportunity alone is still a rejection, not a request for supplementation.
        Assert.Equal(FeedbackCategory.NoCaseEstablished, Rig.Category(rig.Submit(plan.Right, "r1")));

        // A record that was never acquired cannot be submitted. This is an invalid request: nothing is evaluated and nothing changes.
        var recordsBefore = rig.World.Investigation.Records.ToList();
        var invalid = rig.SubmitIds([rig.Person(plan.Right)], [rig.Id("r1"), Rig.NeverAcquired()]);
        Assert.Equal(RejectionReason.InvalidRequest, invalid.Reason);
        Assert.Equal(RejectionMessages.For(RejectionReason.InvalidRequest), invalid.Message!.Text);
        Assert.Equal(recordsBefore, rig.World.Investigation.Records);
        Assert.Null(rig.Session.ViewSolution());

        // Control: once the means is preserved as well, the same suspect succeeds. The earlier result was therefore caused by the missing preservation.
        rig.Do(plan.Key); // r2
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Right, "r1", "r2")));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_source_that_becomes_unavailable_can_no_longer_be_read_or_acquired_while_the_earlier_record_stays_intact(string name)
    {
        // Interpretation: the only reachable change of a source is a direct call (as at 2.24, test-only, see Rig.MakeInaccessible), because scheduler-driven changes are tasks 6.x.
        var rig = new Rig(name);
        var plan = rig.Plan;
        rig.Do(plan.Key); // r1: preserved before the change
        var keyId = rig.SourceId(plan.KeySource);
        var presenceId = rig.SourceId(plan.PresenceSource);
        var before = Assert.Single(rig.Session.Journal(new ViewerContext.Player()).Records);
        var categoryBefore = Rig.Category(rig.Submit(plan.Right, "r1"));

        rig.MakeInaccessible(keyId);
        rig.MakeInaccessible(presenceId);

        // Neither source can be read or acquired. The answer is the one that an unknown source gets, so the Player cannot probe for a source that exists.
        var unknown = EntityId.Authored(EntityKind.Record, AuthoredId.Parse($"{rig.Namespace}:record/finns-inte").Value);
        var probe = rig.Session.Execute(new InspectSource(rig.NextId(), rig.World.Token, unknown));
        Assert.False(probe.IsAccepted);
        foreach (var source in new[] { keyId, presenceId })
        {
            var read = rig.Session.Execute(new InspectSource(rig.NextId(), rig.World.Token, source));
            Assert.False(read.IsAccepted);
            Assert.Equal(probe.Reason, read.Reason);
            Assert.Equal(probe.Message, read.Message);
        }

        var acquire = rig.Session.Execute(new Acquire(rig.NextId(), rig.World.Token, presenceId, AcquisitionMethod.Photograph, rig.World.Player));
        Assert.False(acquire.IsAccepted);
        Assert.Equal(probe.Reason, acquire.Reason);
        Assert.Equal(probe.Message, acquire.Message);
        Assert.Single(rig.World.Investigation.Records);

        // The earlier acquisition is a self-contained snapshot: the same journal entry, and the same evaluation when it is submitted.
        Assert.Equal(before, Assert.Single(rig.Session.Journal(new ViewerContext.Player()).Records));
        Assert.Equal(categoryBefore, Rig.Category(rig.Submit(plan.Right, "r1")));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_successful_submission_needs_no_reconstruction_notes_or_further_collection(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;

        // The submission type has only a suspect list and a record selection. It has no member for a reconstruction, a timeline, a method or a hypothesis.
        Assert.Equal(
            ["SupportingRecords", "SuspectIds"],
            typeof(Submission).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.DeclaringType == typeof(Submission) && p.Name != "EqualityContract").Select(p => p.Name).Order(StringComparer.Ordinal));

        // Two preserved records, no note, most sources never touched: success, and a conclusion without any notes of the prosecutor.
        rig.Do(plan.Presence, plan.Key);
        var result = rig.Submit(plan.Right, "r1", "r2");
        var meaning = Rig.Meaning(result);
        Assert.Equal(FeedbackCategory.CaseSupported, meaning.Category);
        Assert.Empty(meaning.Notes);
        Assert.Empty(rig.World.Investigation.Notes);
        Assert.True(rig.World.Investigation.Records.Count < rig.Spec.Sources.Count);
        Assert.Empty(rig.World.Statements.Entries);
        Assert.Empty(rig.World.Investigation.Presentations);
        Assert.NotNull(rig.Session.ViewSolution());
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void An_invalid_submission_with_zero_or_several_suspects_is_rejected_without_evaluation_or_state_change(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        rig.Do(plan.Presence, plan.Key); // r1, r2: a submission that would succeed for the correct suspect
        var records = new[] { rig.Id("r1"), rig.Id("r2") };
        var location = EntityId.Authored(EntityKind.Location, AuthoredId.Parse(rig.Spec.ConsultationLocationId).Value);
        var journalBefore = Rig.Exposed(rig.Session.Journal(new ViewerContext.Player()));
        var recordsBefore = rig.World.Investigation.Records.ToList();

        var invalid = new (string Why, IReadOnlyList<EntityId> Suspects)[]
        {
            ("no suspect", []),
            ("two suspects", [rig.Person(plan.Right), rig.Person(plan.Wrong)]),
            ("the same suspect twice", [rig.Person(plan.Right), rig.Person(plan.Right)]),
            ("a suspect that is not a person", [location]),
        };
        foreach (var (why, suspects) in invalid)
        {
            var result = rig.SubmitIds(suspects, records);
            Assert.False(result.IsAccepted, why);
            Assert.Equal(RejectionReason.InvalidRequest, result.Reason);
            Assert.Empty(result.Events);
            Assert.Null(result.Output);
            Assert.Null(rig.Session.ViewSolution());

            // The evaluator itself refuses the same input. The command boundary did not throw, so it did not call the evaluator.
            if (suspects.Count != 1)
            {
                var held = records.Select(r => rig.World.Investigation.FindRecord(r)!).ToList();
                Assert.Throws<ArgumentException>(() => new CaseEvaluator().Evaluate(new Submission(suspects, [.. records]), held, rig.World.Rules));
            }
        }

        // Nothing changed: the same records, the same journal, no note, no presentation, no statement, the solution locked.
        Assert.Equal(recordsBefore, rig.World.Investigation.Records);
        Assert.Equal(journalBefore, Rig.Exposed(rig.Session.Journal(new ViewerContext.Player())));
        Assert.Empty(rig.World.Investigation.Notes);
        Assert.Empty(rig.World.Investigation.Presentations);
        Assert.Empty(rig.World.Statements.Entries);

        // Control: the valid submission of the same records is evaluated and succeeds, so the rejections above were caused by the suspect list alone.
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Right, "r1", "r2")));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Supplementation_and_rejection_are_the_same_for_a_correct_and_an_incorrect_suspect_so_feedback_is_no_oracle(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        rig.Do(plan.Presence, plan.Key); // r1 (opportunity only), r2 (means only)

        // The means alone is authored supplementation that applies to every suspect: every person gets exactly the same feedback, the correct one included.
        var supplements = rig.World.People.Keys.Select(person => Rig.Meaning(rig.Submit(person, "r2"))).ToList();
        Assert.All(supplements, m => Assert.Equal(FeedbackCategory.SupportIncomplete, m.Category));
        Assert.All(supplements, m => Assert.Equal(supplements[0], m));

        // The opportunity alone is a rejection for every person, with the same feedback.
        var rejections = rig.World.People.Keys.Select(person => Rig.Meaning(rig.Submit(person, "r1"))).ToList();
        Assert.All(rejections, m => Assert.Equal(FeedbackCategory.NoCaseEstablished, m.Category));
        Assert.All(rejections, m => Assert.Equal(rejections[0], m));

        // Neither answer ever unlocked anything.
        Assert.Null(rig.Session.ViewSolution());
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_duplicate_copy_of_a_source_changes_nothing_and_does_not_corroborate(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        rig.Do(plan.Motive, plan.Interview, plan.Interview); // r1 motive, r2 interview, r3 a second copy of the same interview

        Assert.NotEqual(rig.Id("r2"), rig.Id("r3"));
        Assert.Equal(rig.Record("r2").OriginalSource, rig.Record("r3").OriginalSource);
        Assert.Equal(rig.Record("r2").Payload, rig.Record("r3").Payload);

        // The two copies contain one and the same item.
        Assert.Equal(
            rig.World.Rules.ItemsContainedIn([rig.Record("r2")]).Select(i => i.Id.ToString()),
            rig.World.Rules.ItemsContainedIn([rig.Record("r2"), rig.Record("r3")]).Select(i => i.Id.ToString()));

        // The submission with the duplicate gets exactly the feedback of the one without it: supplementation, not success, with the same notes.
        var without = Rig.Meaning(rig.Submit(plan.Right, "r1", "r2"));
        var with = Rig.Meaning(rig.Submit(plan.Right, "r1", "r2", "r3"));
        Assert.Equal(FeedbackCategory.SupportIncomplete, without.Category);
        Assert.Equal(without, with);
        Assert.Null(rig.Session.ViewSolution());

        // Control: a genuinely independent source of the same kind of support does change the result.
        rig.Do(plan.Independent); // r4
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Right, "r1", "r2", "r4")));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_declared_dependency_such_as_a_summary_of_an_interview_is_not_corroboration(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        rig.Do(plan.Motive, plan.Interview, "archive-acquire sammanfattning", plan.Independent); // r1 motive, r2 interview, r3 summary of it, r4 independent

        // The summary repeats the interview: with it the support is still only one origin, so the evaluation asks for more.
        Assert.False(rig.World.Rules.AreIndependent(rig.World.Rules.ItemsContainedIn([rig.Record("r2")]).Single(), rig.World.Rules.ItemsContainedIn([rig.Record("r3")]).Single()));
        Assert.Equal(FeedbackCategory.SupportIncomplete, Rig.Category(rig.Submit(plan.Right, "r1", "r2", "r3")));
        Assert.Null(rig.Session.ViewSolution());

        // Controls: an independent source corroborates the interview, and the summary is a real item (not dismissed): with the independent source it corroborates too.
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Right, "r1", "r2", "r4")));
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Right, "r1", "r3", "r4")));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_distinct_item_of_the_same_source_is_a_distinct_input_while_a_repeated_capture_of_one_area_is_not(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        var photo = $"photo {plan.AreaSource}";
        rig.Do($"{photo} {plan.Area2}", $"{photo} {plan.Area1}", $"{photo} {plan.Area1}"); // r1 area 2, r2 area 1, r3 area 1 again

        string[] Items(params string[] records) =>
            [.. rig.World.Rules.ItemsContainedIn(records.Select(rig.Record)).Select(i => i.Id.ToString()).Order(StringComparer.Ordinal)];

        // Each area holds its own item, and both items have one root origin (the source).
        var first = Assert.Single(Items("r1"));
        var second = Assert.Single(Items("r2"));
        Assert.NotEqual(first, second);
        Assert.Equal(Items("r2"), Items("r2", "r3")); // a repeated capture of the same area adds no item

        // Both items count: the combined selection holds both (the second item is not discarded because its source was already used).
        Assert.Equal(new[] { first, second }.Order(StringComparer.Ordinal), Items("r1", "r2"));
    }

    [Fact]
    public void A_distinct_item_of_the_same_source_changes_the_outcome_where_the_content_needs_it_and_a_partial_capture_does_not_supply_the_rest()
    {
        // Skog: the strong motive is in quarter 1 of the cash book and quarter 2 holds only a weaker one. A partial photograph of quarter 2 does not supply quarter 1, a second
        // photograph of quarter 1 (a distinct item of the same source) does, and a photograph of the whole book does as well. Hamn has no authored combination that depends on a
        // second item of one source, so for it the claim is proved at item level in the previous test and in SyntheticContentTests.
        var rig = new Rig("skog");
        rig.Do("photo kassabok kvartal-2", "copy vagbomslogg", "copy forhor-britt"); // r1 partial (weaker motive), r2 presence, r3 independent presence

        Assert.Equal(FeedbackCategory.SupportIncomplete, Rig.Category(rig.Submit("bo", "r1", "r2", "r3")));
        Assert.Null(rig.Session.ViewSolution());

        rig.Do("photo kassabok kvartal-1", "photo kassabok"); // r4 the other area, r5 the whole book
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit("bo", "r1", "r4", "r2", "r3")));
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit("bo", "r5", "r2", "r3")));

        // The partial photograph itself holds only the item of its own area.
        Assert.Single(rig.World.Rules.ItemsContainedIn([rig.Record("r1")]));
        Assert.Equal(2, rig.World.Rules.ItemsContainedIn([rig.Record("r5")]).Count);
    }

    [Fact]
    public void A_partial_capture_holds_only_the_items_of_its_area_on_both_definitions()
    {
        foreach (var name in new[] { "hamn", "skog" })
        {
            var rig = new Rig(name);
            var plan = rig.Plan;
            rig.Do($"photo {plan.AreaSource} {plan.Area2}", $"photo {plan.AreaSource}"); // r1 partial, r2 whole

            var partial = rig.World.Rules.ItemsContainedIn([rig.Record("r1")]);
            var whole = rig.World.Rules.ItemsContainedIn([rig.Record("r2")]);
            Assert.Single(partial);
            Assert.True(whole.Count >= 2, name);
            Assert.Contains(partial[0], whole);
            Assert.NotNull(rig.Record("r1").Payload.Area);
            Assert.Null(rig.Record("r2").Payload.Area);
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Evaluate_returns_only_rejected_supplementation_or_successful_over_every_selection_of_acquired_records_and_every_person(string name)
    {
        // The result set of the evaluator is closed: Continue and ClosedFailed belong to the case lifecycle (R33) and are not members of the enum.
        Assert.Equal(["Rejected", "Successful", "SupplementationRequested"], Enum.GetNames<OutcomeKind>().Order(StringComparer.Ordinal));
        Assert.DoesNotContain("Continue", Enum.GetNames<OutcomeKind>());
        Assert.DoesNotContain("ClosedFailed", Enum.GetNames<OutcomeKind>());
        Assert.Equal(["CaseSupported", "NoCaseEstablished", "SupportIncomplete"], Enum.GetNames<FeedbackCategory>().Order(StringComparer.Ordinal));

        // Acquire a broad, mixed set of records through the harness: both capture areas, a secured item, the interview, the mixed and the contradicting documents, the
        // archive summary and ordinary things.
        var rig = new Rig(name);
        var lines = name == "hamn"
            ? new[]
            {
                "photo besoksbok sida-1", "photo besoksbok sida-2", "secure nyckel", "copy forhor-gunnel", "copy forhor-tore", "copy hotellkvitto", "copy skuldbrev",
                "archive-acquire sammanfattning", "copy anslagstavla",
            }
            : new[]
            {
                "photo kassabok kvartal-1", "photo kassabok kvartal-2", "secure stugnyckel", "copy vagbomslogg", "copy forhor-britt", "copy forhor-arne", "copy motesprotokoll",
                "archive-acquire sammanfattning", "copy anslag",
            };
        rig.Do(lines);
        var all = rig.World.Investigation.Records.ToList();
        Assert.Equal(lines.Length, all.Count);

        var allowed = new HashSet<OutcomeKind> { OutcomeKind.Rejected, OutcomeKind.SupplementationRequested, OutcomeKind.Successful };
        var seenForRight = new HashSet<OutcomeKind>();
        var right = rig.Person(rig.Plan.Right);
        var wrong = rig.World.People.Values.Where(p => !p.Equals(right)).ToList();
        var evaluations = 0;
        for (var mask = 0; mask < 1 << all.Count; mask++)
        {
            var selection = all.Where((_, index) => (mask & (1 << index)) != 0).ToList();
            foreach (var person in rig.World.People.Values)
            {
                var outcome = rig.Evaluate(person, selection);
                evaluations++;
                Assert.Contains(outcome.Kind, allowed);
                if (person.Equals(right))
                {
                    seenForRight.Add(outcome.Kind);
                }
                else
                {
                    Assert.NotEqual(OutcomeKind.Successful, outcome.Kind);
                }
            }

            // The same selection through the command boundary for every incorrect suspect: never success (the solution stays locked, asserted after the loop).
            foreach (var person in wrong)
            {
                var result = rig.SubmitIds([person], selection.Select(r => r.Id));
                Assert.NotEqual(FeedbackCategory.CaseSupported, Rig.Category(result));
            }
        }

        // The sweep is not vacuous: the correct suspect gets all three outcomes, and a selection of nothing is rejected.
        Assert.Equal(allowed.Order(), seenForRight.Order());
        Assert.Equal(OutcomeKind.Rejected, rig.Evaluate(right, []).Kind);
        Assert.Equal(512 * rig.World.People.Count, evaluations);
        Assert.Null(rig.Session.ViewSolution());
    }
}
