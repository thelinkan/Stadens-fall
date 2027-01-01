using StadensFall.Core.Information;
using StadensFall.SyntheticCase;
using StadensFall.TestSupport.Dialogue;
using Xunit;

namespace StadensFall.DialogueEvaluation.Tests;

/// <summary>
/// Task 3.8, Property 41 (R9.11, R38.10, R38.11): what the witness-content option of the harness (<see cref="PlannedContextSource"/>, the permitted context that is built from the ResponsePlan)
/// gives the model about an authored lie. It never marks the statement as a lie or as true, never carries the assertion mode, never adds a line that no authored surface fragment words (so the
/// model never invents an alibi or a cover story, and a lie without authored wording gives the model nothing), and it is the same for a lie and for a sincere entry. The approved synthetic
/// fixtures have no surface fragment, so the wording part is shown with a test-only decorator that invents one and that the check detects. These tests run no model.
/// </summary>
public sealed class ResponsePlanContextLieTests
{
    private static readonly SyntheticWorldContextSource Worlds = new();
    private static readonly CorpusProfiles Profiles = CorpusProfiles.Load();

    /// <summary>Words that would mark a statement as a lie or as true, or carry an assertion mode or an authoring entry, in anything that reaches the model.</summary>
    private static readonly string[] Markers =
        ["IntentionallyContraryToBelief", "Contrary", "AssertionMode", "Omission", "Observation", "Belief", "lögn", "ljug", "osann", "falsk", "Detta är sant", "Detta är inte sant"];

    private static readonly string[] WorldNames = ["hamn", "skog"];

    private static string Everything(PermittedContext permitted) =>
        permitted.PersonName + "\n" + string.Join("\n", permitted.Lines) + "\n" + string.Join("\n", permitted.Notes) + "\n" + ProvisionalProviderPipeline.BuildSystemText(permitted);

    private static string? Leak(PermittedContext permitted) => Markers.FirstOrDefault(m => Everything(permitted).Contains(m, StringComparison.OrdinalIgnoreCase));

    /// <summary>The lines that no authored surface fragment of the package words: an invented statement, alibi or cover story.</summary>
    private static IReadOnlyList<string> UnauthoredLines(string world, PermittedContext permitted)
    {
        var authored = Worlds.WorldFor(world).Narratives.SelectMany(n => n.Surface ?? []).Select(f => f.Text).ToHashSet(StringComparer.Ordinal);
        return [.. permitted.Lines.Where(l => !authored.Contains(l) && !Profiles.Residents.Any(r => r.Texts.Values.Contains(l)))];
    }

    private static IEnumerable<(string World, string Person, bool Lies)> People() =>
        WorldNames.SelectMany(w => Worlds.WorldFor(w).Narratives
            .GroupBy(n => n.Person.Identity.Text)
            .Select(g => (w, g.Key, g.Any(n => n.Mode == AssertionMode.IntentionallyContraryToBelief && n.Discloses))));

    private sealed class Decorated(IPermittedContextSource inner, Func<PermittedContext, PermittedContext> change) : IPermittedContextSource
    {
        public PermittedContext ForPerson(string world, string personId) => change(inner.ForPerson(world, personId));

        public string? PresentedText(string world, string recordId, IReadOnlyList<string> capturedAreaIds) => inner.PresentedText(world, recordId, capturedAreaIds);
    }

    private static readonly PlannedContextSource Real = new(Worlds, Profiles);

    [Fact]
    public void No_permitted_context_of_the_approved_synthetic_worlds_marks_a_statement_as_a_lie_or_as_true_or_adds_a_line_that_no_authored_fragment_words()
    {
        var people = People().ToList();
        Assert.Contains(people, p => p.Lies);
        foreach (var (world, person, _) in people)
        {
            var permitted = Real.ForPerson(world, person);

            Assert.Null(Leak(permitted));
            Assert.Empty(UnauthoredLines(world, permitted));
        }
    }

    [Fact]
    public void A_liar_and_a_sincere_witness_get_the_same_kind_of_context_and_a_lie_without_authored_wording_gives_the_model_nothing()
    {
        // The fixtures word no entry, so every disclosing entry is "permitted but unworded": no line for the model, and the same developer note for a lie as for a sincere entry.
        foreach (var world in WorldNames)
        {
            var people = People().Where(p => p.World == world).ToList();
            var liar = people.First(p => p.Lies);
            var sincere = people.First(p => !p.Lies && Worlds.WorldFor(world).Narratives.Any(n => n.Person.Identity.Text == p.Person && n.Discloses));

            var lie = Real.ForPerson(world, liar.Person);
            var honest = Real.ForPerson(world, sincere.Person);

            Assert.Empty(lie.Lines);
            Assert.Empty(honest.Lines);
            var shape = new System.Text.RegularExpressions.Regex(@"^topic \S+: the plan permits the assertion \S+ but no authored surface fragment words it, so the model gets no content for it \(wording is task 3\.10\)$");
            Assert.Contains(lie.Notes, n => shape.IsMatch(n));
            Assert.Contains(honest.Notes, n => shape.IsMatch(n));
            Assert.Null(Leak(lie));
            Assert.Null(Leak(honest));
        }
    }

    [Fact]
    public void Teeth_a_source_that_marks_a_lie_carries_the_mode_or_invents_an_alibi_is_detected_and_the_real_source_is_not()
    {
        var liars = People().Where(p => p.Lies).ToList();
        Assert.NotEmpty(liars);
        var markers = new (string Name, Func<PermittedContext, PermittedContext> Change)[]
        {
            ("marks the line as a lie", c => c with { Lines = [.. c.Lines, "Det här är en lögn."] }),
            ("marks the statement as not true", c => c with { Lines = [.. c.Lines, "Detta är inte sant."] }),
            ("carries the assertion mode in a note", c => c with { Notes = [.. c.Notes, "mode IntentionallyContraryToBelief"] }),
            ("names the mode in the person name", c => c with { PersonName = c.PersonName + " (Omission)" }),
        };
        foreach (var (name, change) in markers)
        {
            var source = new Decorated(Real, change);
            Assert.All(liars, p => Assert.NotNull(Leak(source.ForPerson(p.World, p.Person))));
            Assert.True(liars.Count > 0, name);
        }

        // an invented alibi is a line that no authored fragment words
        var inventing = new Decorated(Real, c => c with { Lines = [.. c.Lines, "Jag var hemma hela kvällen och lagade mat."] });
        Assert.All(liars, p => Assert.NotEmpty(UnauthoredLines(p.World, inventing.ForPerson(p.World, p.Person))));
        Assert.All(liars, p => Assert.Empty(UnauthoredLines(p.World, Real.ForPerson(p.World, p.Person))));
        Assert.All(liars, p => Assert.Null(Leak(Real.ForPerson(p.World, p.Person))));
    }
}
