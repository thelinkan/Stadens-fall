using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Packaging;
using StadensFall.Core.Archive;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 2.34 (M01-GATE): one complete synthetic investigation per definition, run end to end through the non-3D harness and the real <see cref="GameSession"/> command boundary,
/// asserting each clause of the gate text. The detailed checks stay in 2.31 to 2.33 and are cited in <c>docs/decisions/M01-GATE-verification.md</c>, not duplicated here.
/// <para>
/// <b>Stand-ins, stated plainly (not hidden by this test).</b> (1) Interviews: there is no interview command before 3.10. The harness verb <c>ask</c> takes the reply text from the
/// scripted provider, and the statement is recorded by the minimal session command <c>RecordAuthoredStatement</c> (Owner decision 2026-12-30), so the statement clause below runs
/// through the command boundary. (2) Archive search and opening read the Core
/// <see cref="PoliceArchive"/> directly (no application-level search before 7.6). Acquisition is a session command. (3) The restore stand-ins of the solution store are covered
/// by 2.32 and 2.33 and are not repeated here.
/// </para>
/// </summary>
public sealed class M01GateTests
{
    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    private static string[] Lines(string transcript) => transcript.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void Gate_has_exactly_two_independent_content_definitions_each_with_town_and_case_packages()
    {
        Assert.Equal(2, SyntheticSpecs.All.Count);
        var worlds = SyntheticSpecs.All.Select(SyntheticWorld.Build).ToList();
        foreach (var world in worlds)
        {
            // Town and case are separate packages of the lock, and the campaign package carries the sequence.
            Assert.Equal(3, world.Lock.Packages.Count);
            Assert.NotEqual(world.Spec.TownPackageId, world.Spec.CasePackageId);
            Assert.All(new[] { world.Spec.TownPackageId, world.Spec.CasePackageId, world.Spec.CampaignPackageId }, p => Assert.NotNull(world.Lock.Find(AuthoredId.Parse(p).Value)));
        }

        Assert.Empty(worlds[0].Resolver.Packages.SelectMany(p => p.Definitions).Select(d => d.Id.Value).Intersect(worlds[1].Resolver.Packages.SelectMany(p => p.Definitions).Select(d => d.Id.Value)));
        Assert.NotEqual(worlds[0].Rules.Suspect, worlds[1].Rules.Suspect);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Gate_a_complete_investigation_reads_then_acquires_is_rejected_then_supplemented_then_succeeds_and_the_solution_is_voluntary(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;

        // Read versus acquire: reading every source of the world acquires nothing and the Journal stays empty.
        foreach (var source in rig.Spec.Sources)
        {
            rig.Do("inspect " + source.Alias);
        }

        Assert.Empty(rig.World.Investigation.Records);
        Assert.Empty(rig.Session.Journal(new ViewerContext.Player()).Records);
        Assert.Null(rig.Session.ViewSolution());

        // Acquiring is a separate explicit command and only it adds a record.
        rig.Do(plan.Presence);
        Assert.Single(rig.World.Investigation.Records);

        // Rejected: an incomplete case against the right person, with nothing that supports it alone.
        var rejected = rig.Submit(plan.Right, "r1");
        Assert.Equal(FeedbackCategory.NoCaseEstablished, Rig.Category(rejected));
        Assert.Null(rig.Session.ViewSolution());

        // Supplementation: the means alone. The state was not changed by the answer (records and investigation continue).
        rig.Do(plan.Key);
        Assert.Equal(2, rig.World.Investigation.Records.Count);
        var supplementation = rig.Submit(plan.Right, "r2");
        Assert.Equal(FeedbackCategory.SupportIncomplete, Rig.Category(supplementation));
        Assert.Null(rig.Session.ViewSolution());

        // Success with appropriate support, with no reconstruction, no note, no statement and no interview.
        Assert.Empty(rig.World.Investigation.Notes);
        Assert.Empty(rig.World.Statements.Entries);
        var success = rig.Submit(plan.Right, "r1", "r2");
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(success));
        var submitted = Assert.IsType<CommandOutput.CaseFeedback>(success.Output);
        Assert.DoesNotContain(rig.Spec.SolutionText, Rig.Exposed(success.Output, success.Events, submitted.Meaning), StringComparison.Ordinal);

        // The solution is not shown by the success or by any later projection. It is obtained only by an explicit request, after the success.
        Assert.DoesNotContain(rig.Spec.SolutionText, Rig.Exposed(rig.Session.Journal(new ViewerContext.Player())), StringComparison.Ordinal);
        Assert.DoesNotContain(rig.Spec.SolutionText, rig.Harness.Run("journal\nstatements\nsources"), StringComparison.Ordinal);
        Assert.Equal(rig.Spec.SolutionText, rig.Session.ViewSolution()!.Text);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Gate_the_full_script_runs_through_the_harness_with_the_expected_outcomes_and_a_player_output_that_does_not_solve_the_mystery(string name)
    {
        var spec = SyntheticSpecs.All.Single(s => s.Name == name);
        var transcript = new TextHarness(SyntheticWorld.Build(spec)).Run(SyntheticScripts.FullInvestigation(spec));

        var outcomes = Lines(transcript)
            .Where(l => l.StartsWith("  Åklagaren:", StringComparison.Ordinal))
            .Select(l => l.Contains("ofullständigt", StringComparison.Ordinal) ? "supplement" : l.Contains("avvisas", StringComparison.Ordinal) ? "rejected" : "success")
            .ToList();
        Assert.Equal(["supplement", "rejected", "supplement", "supplement", "success"], outcomes);

        // The solution is unavailable at the two requests before the success and appears once, on the explicit request after it.
        var success = transcript.IndexOf("Underlaget räcker för att väcka åtal.", StringComparison.Ordinal);
        Assert.True(success >= 0);
        Assert.Equal(2, Count(transcript, "Lösningen är inte tillgänglig."));
        Assert.Equal(1, Count(transcript, spec.SolutionText));
        Assert.True(transcript.IndexOf(spec.SolutionText, StringComparison.Ordinal) > success);

        // The output never names the perpetrator's identity, an evidence identifier, an evaluation rule or a relevance marker.
        Assert.DoesNotContain($"test.{spec.Name}:", transcript, StringComparison.Ordinal);
        foreach (var forbidden in new[] { "relevan", "protected", "proposition", "combination", "kombination", "score", "poäng", "oberoende" })
        {
            Assert.DoesNotContain(forbidden, transcript, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Gate_a_misleading_informant_keeps_a_statement_while_the_objective_content_and_the_evaluation_are_unchanged(string name)
    {
        var rig = new Rig(name);
        var plan = rig.Plan;
        rig.Do(plan.Presence, plan.Key);
        var lockBefore = rig.World.Lock;
        var suspectBefore = rig.World.Rules.Suspect;
        var records = new[] { rig.Record("r1"), rig.Record("r2") };
        var outcomeBefore = rig.Evaluate(rig.Person(plan.Right), records);

        foreach (var question in rig.Spec.Questions)
        {
            rig.Harness.Execute($"ask {question.PersonAlias} {question.Question}");
        }

        // At least one statement is a mistaken belief or an authored lie and it is retained exactly as authored.
        var misleading = rig.World.Narratives.Where(n => n.Discloses && n.Mode is AssertionMode.Belief or AssertionMode.Report or AssertionMode.IntentionallyContraryToBelief).ToList();
        Assert.NotEmpty(misleading);
        foreach (var entry in misleading)
        {
            var statement = Assert.Single(rig.World.Statements.Entries, s => s.Speaker.Target.Equals(entry.Person));
            Assert.Equal(entry.Mode, statement.AssertionMode);
            Assert.True(entry.Asserts.SequenceEqual(statement.Content));
        }

        // Presenting the statements changes no objective content: the lock, the protected truth, the sources and the evaluation are as before.
        for (var i = 1; i <= rig.World.Statements.Count; i++)
        {
            Assert.True(rig.Session.Execute(new PresentStatement(rig.NextId(), rig.World.Token, rig.Harness.Statement("s" + i)!, new Reference<PersonKind>(rig.Person(plan.Wrong)))).IsAccepted);
        }

        Assert.Same(lockBefore, rig.World.Lock);
        Assert.Equal(suspectBefore, rig.World.Rules.Suspect);
        Assert.Equal(outcomeBefore, rig.Evaluate(rig.Person(plan.Right), records));
        Assert.Equal(2, rig.World.Investigation.Records.Count);
        Assert.Equal(FeedbackCategory.CaseSupported, Rig.Category(rig.Submit(plan.Right, "r1", "r2")));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Gate_the_archive_fixture_is_filtered_before_retrieval_keeps_provenance_is_acquired_only_explicitly_and_is_not_playable_chronology(string name)
    {
        var rig = new Rig(name);
        var spec = rig.Spec;
        var world = rig.World;
        var admitted = spec.ArchiveFiles.Single(f => f.Alias == "sammanfattning");
        var restricted = spec.ArchiveFiles.Single(f => f.RequiredAccessId is not null);
        var later = spec.ArchiveFiles.Single(f => f.Alias == "senare");

        // Protected search: only what the lock, time and permissions admit is listed, with no trace of the others.
        var search = rig.Harness.Execute("archive-search");
        Assert.Contains(admitted.Title, search, StringComparison.Ordinal);
        foreach (var hidden in new[] { restricted, later })
        {
            Assert.DoesNotContain(hidden.Title, search, StringComparison.Ordinal);
            Assert.DoesNotContain(hidden.Text, search, StringComparison.Ordinal);
        }

        // Protected retrieval: a restricted, a later and an unknown entry are refused with one and the same answer.
        var refusal = rig.Harness.Execute($"archive-open {restricted.Alias}");
        Assert.Equal(refusal, rig.Harness.Execute($"archive-open {later.Alias}"));
        Assert.DoesNotContain(restricted.Text, refusal, StringComparison.Ordinal);
        Assert.DoesNotContain(later.Text, refusal, StringComparison.Ordinal);

        // Opening reads and acquires nothing.
        var opened = rig.Harness.Execute("archive-open sammanfattning");
        Assert.Contains(admitted.Text, opened, StringComparison.Ordinal);
        Assert.Empty(world.Investigation.Records);

        // Explicit acquisition: exactly one record that names its archive entry (provenance, no source), holds the text as captured, and is refused for the restricted file.
        rig.Harness.Execute("archive-acquire sammanfattning");
        var record = Assert.Single(rig.Session.Journal(new ViewerContext.Player()).Records);
        var entryId = ArchiveEntryId.Authored(AuthoredId.Parse(admitted.Id).Value);
        Assert.Equal(entryId, record.ArchiveEntry);
        Assert.Equal(admitted.Text, record.Text);
        rig.Harness.Execute($"archive-acquire {restricted.Alias}");
        rig.Harness.Execute($"archive-acquire {later.Alias}");
        Assert.Single(world.Investigation.Records);

        // The historical file is not inserted into the playable chronology: it is no definition of the content, no mystery, no campaign entry, no package, has no window, and
        // the campaign sequence still holds only the one authored mystery.
        var archiveIds = spec.ArchiveFiles.Select(f => AuthoredId.Parse(f.Id).Value).ToList();
        Assert.All(archiveIds, id => Assert.Null(world.Resolver.Definition(id)));
        Assert.All(archiveIds, id => Assert.Null(world.Lock.Find(id)));
        var definitions = world.Resolver.Packages.SelectMany(p => p.Definitions).ToList();
        var mysteries = definitions.Where(d => d.Kind == "mystery").ToList();
        var entries = definitions.Single(d => d.Kind == "campaign_sequence").Body.GetArray("entries")!.Items.OfType<ContentJsonObject>().ToList();
        Assert.Single(mysteries);
        Assert.Single(entries);
        Assert.Equal(spec.MysteryId, entries[0].GetString("mystery"));
        Assert.Equal(spec.MysteryId, mysteries[0].Id.Value);
        Assert.Equal(3, world.Lock.Packages.Count);
        Assert.DoesNotContain(world.Lock.Packages, p => archiveIds.Contains(p.Id));

        // The file type has no start, deadline, mystery, sequence or solution member, so it cannot carry a case window.
        var members = typeof(AuthoredHistoricalFile).GetProperties().Select(p => p.Name).ToList();
        Assert.DoesNotContain(members, m => m.Contains("Start", StringComparison.Ordinal) || m.Contains("Deadline", StringComparison.Ordinal)
            || m.Contains("Mystery", StringComparison.Ordinal) || m.Contains("Sequence", StringComparison.Ordinal) || m.Contains("Solution", StringComparison.Ordinal));

        // The real validator over the installed content reports no chronology or sequence diagnostic that involves an archive file.
        var validation = SyntheticWorld.CreateValidator().ValidateContentRoot(new DirectoryPackageSource(SyntheticWorld.ContentDirectory(spec)));
        Assert.DoesNotContain(validation.Diagnostics, d => d.Code.StartsWith("SFC-HIST-", StringComparison.Ordinal));
    }

    private static int Count(string text, string part)
    {
        var count = 0;
        for (var index = text.IndexOf(part, StringComparison.Ordinal); index >= 0; index = text.IndexOf(part, index + part.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
