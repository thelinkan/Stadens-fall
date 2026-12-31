using StadensFall.SyntheticCase;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// Task 2.31: the text harness runs the full investigation loop through the command boundary, on both synthetic definitions, deterministically. These are smoke-level checks that the loop
/// works end to end and that the harness does not give the mystery away. The detailed core verification (every outcome, every restriction) is task 2.32, and the gate run is task 2.34.
/// </summary>
public sealed class TextHarnessTests
{
    public static TheoryData<string> Names => [.. SyntheticSpecs.All.Select(s => s.Name)];

    private static SyntheticSpec SpecOf(string name) => SyntheticSpecs.All.Single(s => s.Name == name);

    private static string Run(SyntheticSpec spec, string script) => new TextHarness(SyntheticWorld.Build(spec)).Run(script);

    [Theory]
    [MemberData(nameof(Names))]
    public void The_same_script_on_a_fresh_world_gives_an_identical_transcript(string name)
    {
        var spec = SpecOf(name);
        foreach (var script in new[] { SyntheticScripts.FullInvestigation(spec), SyntheticScripts.AlternativeRoute(spec) })
        {
            var first = Run(spec, script);
            var second = Run(spec, script);
            Assert.Equal(first, second);
            Assert.NotEmpty(first);
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_full_loop_reaches_rejection_supplementation_and_success_and_unlocks_the_solution_only_after_success(string name)
    {
        var spec = SpecOf(name);
        var transcript = Run(spec, SyntheticScripts.FullInvestigation(spec));

        Assert.Contains("Åklagaren: Underlaget räcker inte för att väcka åtal.", transcript, StringComparison.Ordinal);
        Assert.Contains("Åklagaren: Underlaget är ofullständigt.", transcript, StringComparison.Ordinal);
        Assert.Contains("Åklagaren: Underlaget räcker för att väcka åtal.", transcript, StringComparison.Ordinal);
        Assert.Contains("Anmärkning: ", transcript, StringComparison.Ordinal);

        // The solution is unavailable at every request before the success and is shown only on the request after it.
        var success = transcript.IndexOf("Underlaget räcker för att väcka åtal.", StringComparison.Ordinal);
        var firstReveal = transcript.IndexOf("Lösning: ", StringComparison.Ordinal);
        Assert.True(success >= 0 && firstReveal > success, "The solution text appears before the successful submission.");
        Assert.Equal(2, CountOf(transcript, "Lösningen är inte tillgänglig."));
        Assert.Equal(1, CountOf(transcript, "Lösning: "));
        Assert.Contains(spec.SolutionText, transcript, StringComparison.Ordinal);
        Assert.Equal(1, CountOf(transcript, spec.SolutionText));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_full_script_gives_the_expected_sequence_of_qualitative_outcomes_for_both_definitions(string name)
    {
        // Wrong suspect with real support (supplementation, no correctness oracle), the right suspect with an item that supports nothing alone (rejection), a means without
        // an opportunity (supplementation), an authored contradiction that weakens one route (supplementation plus one authored note), and finally a sufficient route.
        var spec = SpecOf(name);
        var transcript = Run(spec, SyntheticScripts.FullInvestigation(spec));

        var outcomes = transcript.Split('\n')
            .Where(l => l.StartsWith("  Åklagaren:", StringComparison.Ordinal))
            .Select(l => l.Contains("ofullständigt", StringComparison.Ordinal) ? "supplement" : l.Contains("avvisas", StringComparison.Ordinal) ? "rejected" : "success")
            .ToList();
        Assert.Equal(["supplement", "rejected", "supplement", "supplement", "success"], outcomes);
        Assert.Equal(1, CountOf(transcript, "Anmärkning: "));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_alternative_route_succeeds_with_the_contradicting_document_in_the_submission(string name)
    {
        var spec = SpecOf(name);
        var transcript = Run(spec, SyntheticScripts.AlternativeRoute(spec));

        Assert.Contains("Åklagaren: Underlaget räcker för att väcka åtal.", transcript, StringComparison.Ordinal);
        Assert.Contains("Lösning: ", transcript, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_two_definitions_run_through_the_same_harness_with_different_results_on_the_same_actions(string name)
    {
        // The same verbs, the other content: the transcripts differ and nothing in the harness is specific to one case.
        var spec = SpecOf(name);
        var other = SyntheticSpecs.All.Single(s => s.Name != name);
        Assert.NotEqual(Run(spec, SyntheticScripts.FullInvestigation(spec)), Run(other, SyntheticScripts.FullInvestigation(other)));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Reading_preserves_nothing_and_preserving_is_a_separate_explicit_action(string name)
    {
        var spec = SpecOf(name);
        var first = spec.Sources[0].Alias;
        var harness = new TextHarness(SyntheticWorld.Build(spec));

        harness.Execute($"inspect {first}");
        Assert.Contains("Journalen är tom.", harness.Execute("journal"), StringComparison.Ordinal);

        harness.Execute($"copy {first}");
        Assert.DoesNotContain("Journalen är tom.", harness.Execute("journal"), StringComparison.Ordinal);
        Assert.Single(harness.World.Investigation.Records);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_player_facing_output_never_shows_identifiers_relevance_or_the_hidden_rules(string name)
    {
        var spec = SpecOf(name);
        var transcript = Run(spec, SyntheticScripts.FullInvestigation(spec));

        Assert.DoesNotContain($"test.{name}:", transcript, StringComparison.Ordinal);
        foreach (var forbidden in new[] { "relevan", "protected", "proposition", "combination", "kombination", "score", "poäng", "oberoende" })
        {
            Assert.DoesNotContain(forbidden, transcript, StringComparison.OrdinalIgnoreCase);
        }

        // Every source is listed in the same form: the listing has one line per source and marks none.
        var listing = new TextHarness(SyntheticWorld.Build(spec)).Execute("sources").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(spec.Sources.Count, listing.Length);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void The_archive_is_filtered_before_retrieval_and_opening_it_acquires_nothing(string name)
    {
        var spec = SpecOf(name);
        var harness = new TextHarness(SyntheticWorld.Build(spec));
        var restricted = spec.ArchiveFiles.Single(f => f.RequiredAccessId is not null);
        var later = spec.ArchiveFiles.Single(f => f.Alias == "senare");

        var search = harness.Execute("archive-search");
        Assert.DoesNotContain(restricted.Title, search, StringComparison.Ordinal);
        Assert.DoesNotContain(later.Title, search, StringComparison.Ordinal);
        Assert.Contains(spec.ArchiveFiles.Single(f => f.Alias == "sammanfattning").Title, search, StringComparison.Ordinal);

        // A restricted, a later and an unknown entry give one and the same answer.
        var refusal = harness.Execute($"archive-open {restricted.Alias}");
        Assert.Equal(refusal, harness.Execute($"archive-open {later.Alias}"));
        Assert.Contains("Det går inte att göra just nu.", refusal, StringComparison.Ordinal);

        harness.Execute("archive-open sammanfattning");
        Assert.Contains("Journalen är tom.", harness.Execute("journal"), StringComparison.Ordinal);
        Assert.Contains("arkivpost sammanfattning", harness.Execute("archive-acquire sammanfattning") + harness.Execute("journal"), StringComparison.Ordinal);
        Assert.Contains("Det går inte att göra just nu.", harness.Execute($"archive-acquire {restricted.Alias}"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_misleading_informant_keeps_a_statement_and_the_authored_content_decides_what_it_asserts()
    {
        var harness = new TextHarness(SyntheticWorld.Build(SyntheticSpecs.Hamn));
        harness.Execute("ask tore Vem såg du vid Båthuset?");

        var statement = Assert.Single(harness.World.Statements.Entries);
        Assert.Equal(StadensFall.Core.Information.AssertionMode.Belief, statement.AssertionMode);
        Assert.Equal("test.hamn:prop/siv-vid-bathuset", Assert.Single(statement.Content).Proposition.Id.Value);

        // Asking again changes nothing, and an unscripted question, a withholding person and a person without an entry record nothing.
        harness.Execute("ask tore Vem såg du vid Båthuset?");
        harness.Execute("ask siv Var du vid Båthuset?");
        harness.Execute("ask olle Var du vid Båthuset?");
        Assert.Single(harness.World.Statements.Entries);
        Assert.Contains("svarar inte på det", harness.Execute("ask olle Var du vid Båthuset?"), StringComparison.Ordinal);
    }

    private static int CountOf(string text, string part)
    {
        var count = 0;
        for (var index = text.IndexOf(part, StringComparison.Ordinal); index >= 0; index = text.IndexOf(part, index + part.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
