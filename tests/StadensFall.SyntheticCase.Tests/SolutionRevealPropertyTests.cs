using CsCheck;
using StadensFall.Application.Commands;
using StadensFall.Core.Evaluation;
using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 2.33 (M01-W06), Property 12: the solution is revealed only after success, and legitimate information is not suppressed (requirements R32.2, R32.3, R32.4, R32.5, R38.9, R47.5).
/// Nothing is mocked: every run drives the real pipeline of one of the two synthetic definitions (<see cref="Rig"/>) through the real <see cref="GameSession"/> command boundary,
/// the real <see cref="CaseEvaluator"/> and the real <see cref="SolutionStore"/>.
/// <para>
/// <b>Method.</b> A property takes one integer seed. The seed picks a definition and a command sequence (<see cref="SequenceGenerator"/>): inspections, whole and partial acquisitions,
/// archive opening and acquisition (also of a restricted and a later file), notes, scripted interviews, presentations, submissions of the correct and of other suspects with random
/// and route selections, invalid submissions, solution requests, time advances and simulated restores. After every step <see cref="SolutionRevealChecker"/> compares everything that
/// the Player can see with an independent model: the solution query, the Journal, the statements, every command result and every harness output.
/// </para>
/// <para>
/// <b>The two halves of the property.</b> (1) <i>Reveal only after success</i>: the solution query is denied unless some earlier submission in the current state returned
/// <c>CaseSupported</c>, and then it equals exactly the solution of the active definition (nothing of the other definition). A restore of the Case_Start_Backup locks it again, a
/// restore of a captured state returns the captured state, and a retry (a fresh world of the same definition) is locked. (2) <i>Nothing outside the authorised set, nothing
/// suppressed</i>: every projection holds each authorised item (acquired records, notes, delivered statements, the authored feedback notes whose pattern the submission met, the
/// archive text that the lock and the permissions admit, the reading of a source) exactly and holds no guarded text or protected-truth token outside that set. The sets are defined
/// in <see cref="Catalogue"/> and <see cref="SolutionRevealChecker"/>.
/// </para>
/// <para>
/// <b>Not reachable at M01.</b> The sequence kinds "failed" and "deadline-closed" need the case lifecycle (R33), which does not exist yet, and "restored" is only the M01 stand-in
/// (<see cref="SolutionStore.Capture"/>, <see cref="SolutionStore.Restore"/>, <see cref="SolutionStore.RestoreCaseStartBackup"/> and a fresh world) until the real Case_Start_Backup
/// (4.2, 4.4, 4.7). No lifecycle semantics are invented here. A test fails when a lifecycle outcome appears, and the property is re-run at tasks 4.7 (real Case_Start_Backup) and 6.17
/// (deadline closing and failure).
/// </para>
/// <para>
/// <b>Teeth.</b> Test-only faults (<see cref="Fault"/>, in this test project) unlock on supplementation, do not relock on a restore of the backup, ignore the restore of a captured
/// state, leak the solution in the feedback or in the Journal, leak a hidden item in a rejection, drop a record, a feedback note or a statement, and add the other definition's
/// solution or text. Each is detected by a fixed script on both definitions and by random seeds, while the real system passes all seeds.
/// </para>
/// </summary>
public sealed class SolutionRevealPropertyTests
{
    private const int Iterations = 150;
    private const int TeethSeedCap = 300;

    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    private static string? Check(int seed, Profile profile, Fault fault = Fault.None, RunStats? stats = null)
    {
        var (spec, ops) = SequenceGenerator.Generate(seed, profile);
        return SolutionRevealChecker.Run(spec, ops, fault, stats);
    }

    // ==== the properties =========================================================================================================================

    /// <summary>Feature: stadens-fall, Property 12. **Validates: Requirements R32.2, R32.3, R32.4, R32.5, R38.9, R47.5**</summary>
    [Fact]
    public void Property_12_the_solution_is_available_exactly_after_a_success_in_the_current_state_and_is_exactly_the_active_mysterys_solution()
    {
        Gen.Int.Sample(seed => Check(seed, Profile.Gate) is null, iter: Iterations, print: seed => $"seed {seed} => {Check(seed, Profile.Gate)}");
    }

    /// <summary>Feature: stadens-fall, Property 12. **Validates: Requirements R32.2, R32.3, R32.4, R32.5, R38.9**</summary>
    [Fact]
    public void Property_12_every_projection_holds_each_authorised_item_and_nothing_outside_the_authorised_set()
    {
        Gen.Int.Sample(seed => Check(seed, Profile.Projection) is null, iter: Iterations, print: seed => $"seed {seed} => {Check(seed, Profile.Projection)}");
    }

    // ==== fixed examples =========================================================================================================================

    [Theory]
    [MemberData(nameof(Names))]
    public void Fixed_the_full_script_passes_on_the_real_system_and_reaches_every_outcome_restore_and_projection(string name)
    {
        var (spec, ops) = SequenceGenerator.FullScript(name);
        var stats = new RunStats();
        Assert.Null(SolutionRevealChecker.Run(spec, ops, Fault.None, stats));

        string[] reached =
        [
            "success", "supplementation", "rejected", "invalid-submission", "notes-met", "solution-available", "solution-denied-after-unlock", "backup-relocks", "restore-saved-unlocked",
            "retry", "capture", "archive-acquired", "archive-denied", "archive-opened", "archive-open-denied", "acquire-partial", "acquire-refused", "heard", "withheld",
            "presented-record", "presented-statement", "note", "inspect",
        ];
        foreach (var key in reached)
        {
            Assert.True(stats[key] > 0, $"The full script of {name} does not reach '{key}': {stats}");
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Fixed_the_catalogue_of_guarded_texts_and_protected_tokens_is_not_vacuous_and_the_note_table_equals_the_authored_notes(string name)
    {
        var rig = new Rig(name);
        var catalogue = Catalogue.Build(rig);
        var notes = NoteTable.Of(name);

        // The authored feedback notes that the oracle hard-codes are exactly the notes of the locked content, in note order.
        Assert.Equal([notes.TextA, notes.TextB], rig.World.Rules.FeedbackNotes.Select(n => n.Text.InlineText));

        var ns = rig.Namespace;
        Assert.Contains(catalogue.Tokens, t => t.StartsWith($"{ns}:prop/", StringComparison.Ordinal));
        Assert.True(catalogue.Tokens.Count(t => t.StartsWith($"{ns}:item/", StringComparison.Ordinal)) >= 5, "Too few evidence item identifiers are tokens.");
        Assert.Contains(catalogue.Tokens, t => t.StartsWith($"{ns}:dependency/", StringComparison.Ordinal));
        Assert.Contains(catalogue.Tokens, t => t.StartsWith($"{ns}:evaluation/", StringComparison.Ordinal));
        Assert.Contains(rig.World.Rules.Suspect.Identity.Text, catalogue.Tokens);
        Assert.Contains("Successful", catalogue.Tokens);
        Assert.Contains(catalogue.Tokens, t => !t.StartsWith(ns, StringComparison.Ordinal) && t.EndsWith(':'));
        Assert.Contains(rig.Spec.SolutionText, catalogue.OwnGuarded);
        Assert.Contains(rig.Spec.ArchiveFiles.Single(f => f.RequiredAccessId is not null).Title, catalogue.OwnGuarded);
        var other = SyntheticSpecs.All.Single(s => s.Name != name);
        Assert.Contains(other.SolutionText, catalogue.OtherGuarded);
        Assert.All(other.Sources, source => Assert.Contains(source.Text, catalogue.OtherGuarded));

        // Only a short slug (such as "stugan", which is ordinary Swedish) is dropped from the token set. Every long closed identifier is a token.
        Assert.All(catalogue.DroppedTokens, token => Assert.True(token.Length < 8, $"The long identifier '{token}' was dropped from the token set."));

        // No token is part of any authorised text, so no token can report a legitimate output.
        foreach (var token in catalogue.Tokens)
        {
            Assert.All(catalogue.OwnGuarded, text => Assert.DoesNotContain(token, text, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Fixed_failed_and_deadline_closed_sequences_do_not_exist_at_M01_and_this_check_fails_when_a_lifecycle_adds_them()
    {
        const string Hint = " Property 12 must now also run with failed and deadline-closed sequences (re-run at the lifecycle task, see the task notes).";

        // The evaluator and the feedback have exactly the M01 outcomes. R33 (a later task) adds a failure and a closing at the deadline.
        Assert.Equal(["Rejected", "Successful", "SupplementationRequested"], Enum.GetNames<OutcomeKind>().Order(StringComparer.Ordinal));
        Assert.Equal(["CaseSupported", "NoCaseEstablished", "SupportIncomplete"], Enum.GetNames<FeedbackCategory>().Order(StringComparer.Ordinal));

        // No public member of the session, no command and no event concerns closing, failing, a deadline or a lifecycle.
        string[] words = ["CloseCase", "CaseClosed", "ClosedFailed", "FailCase", "CaseFailed", "Deadline", "Lifecycle", "Abandon"];
        var members = typeof(GameSession).GetMembers().Select(m => m.Name).ToList();
        var types = typeof(GameSession).Assembly.GetTypes().Select(t => t.Name).Concat(typeof(DomainEvent).GetNestedTypes().Select(t => t.Name)).ToList();
        Assert.True(members.Count > 0 && types.Count > 0, "The reflection found nothing, so the check below would prove nothing.");
        var lifecycle = members.Concat(types).Where(n => words.Any(w => n.Contains(w, StringComparison.Ordinal))).Distinct().ToList();
        Assert.True(lifecycle.Count == 0, $"A lifecycle member exists ({string.Join(", ", lifecycle)})." + Hint);
    }

    [Fact]
    public void Fixed_generator_coverage_over_fixed_seeds_reaches_every_outcome_restore_and_channel()
    {
        var stats = new RunStats();
        var failures = new List<string>();
        Parallel.For(0, 60, seed =>
        {
            var run = new RunStats();
            var gate = Check(seed, Profile.Gate, Fault.None, run);
            var projection = Check(seed, Profile.Projection, Fault.None, run);
            lock (stats)
            {
                stats.Merge(run);
                failures.AddRange(new[] { gate, projection }.Where(f => f is not null).Select(f => $"seed {seed}: {f}"));
            }
        });
        Assert.True(failures.Count == 0, string.Join("\n", failures));

        var report = stats.ToString();
        void AtLeast(string key, int count) => Assert.True(stats[key] >= count, $"{key} is {stats[key]}, needed {count}: {report}");
        AtLeast("spec-hamn", 30);
        AtLeast("spec-skog", 30);
        AtLeast("success", 40);
        AtLeast("supplementation", 25);
        AtLeast("rejected", 60);
        AtLeast("invalid-submission", 15);
        AtLeast("solution-available", 200);
        AtLeast("solution-denied-after-unlock", 30);
        AtLeast("backup-relocks", 6);
        AtLeast("backup-while-locked", 30);
        AtLeast("restore-saved-unlocked", 3);
        AtLeast("restore-saved-locked", 8);
        AtLeast("capture", 30);
        AtLeast("retry", 8);
        AtLeast("acquire-whole", 100);
        AtLeast("acquire-partial", 40);
        AtLeast("acquire-refused", 40);
        AtLeast("archive-acquired", 30);
        AtLeast("archive-denied", 20);
        AtLeast("archive-opened", 10);
        AtLeast("archive-open-denied", 8);
        AtLeast("heard", 40);
        AtLeast("withheld", 20);
        AtLeast("presented-record", 20);
        AtLeast("presented-statement", 4);
        AtLeast("notes-met", 15);
        AtLeast("note", 20);
        AtLeast("inspect", 40);
    }

    // ==== teeth ==================================================================================================================================

    [Theory]
    [MemberData(nameof(Names))]
    public void Teeth_the_full_script_passes_the_real_system_and_detects_every_fault(string name)
    {
        var (spec, ops) = SequenceGenerator.FullScript(name);
        Assert.Null(SolutionRevealChecker.Run(spec, ops, Fault.None));
        var missed = Enum.GetValues<Fault>().Where(f => f != Fault.None && SolutionRevealChecker.Run(spec, ops, f) is null).ToList();
        Assert.True(missed.Count == 0, $"Not detected on {name}: {string.Join(", ", missed)}");
    }

    [Fact]
    public void Teeth_random_seeds_detect_every_fault_while_the_real_system_passes_every_seed()
    {
        var detected = new System.Collections.Concurrent.ConcurrentDictionary<Fault, int>();
        Parallel.ForEach(Enum.GetValues<Fault>().Where(f => f != Fault.None), fault =>
        {
            for (var seed = 0; seed < TeethSeedCap; seed++)
            {
                if (Check(seed, (seed & 1) == 0 ? Profile.Gate : Profile.Projection, fault) is not null)
                {
                    detected[fault] = seed;
                    break;
                }
            }
        });

        var report = string.Join(", ", detected.OrderBy(d => d.Key).Select(d => $"{d.Key} at seed {d.Value}"));
        var missed = Enum.GetValues<Fault>().Where(f => f != Fault.None && !detected.ContainsKey(f)).ToList();
        Assert.True(missed.Count == 0, $"Not detected within {TeethSeedCap} seeds: {string.Join(", ", missed)}. Detected: {report}");

        // The real system passes the same seeds.
        for (var seed = 0; seed < TeethSeedCap / 10; seed++)
        {
            Assert.Null(Check(seed, (seed & 1) == 0 ? Profile.Gate : Profile.Projection));
        }
    }
}
