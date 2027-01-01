using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using Xunit;
using static StadensFall.Content.Tests.FixtureSet;
using static StadensFall.Content.Tests.FixtureValidation;

namespace StadensFall.Content.Tests;

/// <summary>
/// Task 3.6, Owner decision 2026-12-31 (contracts 3.13): the minimal content extension for dialogue. A proposition may carry Swedish topic <c>terms</c> and <c>referents</c>, a narrative entry may
/// carry authored <c>surface</c> fragments, and a person may carry an <c>initial_state</c>. The two codes SFC-SCEN-036 and SFC-SCEN-037 were approved by the Owner on 2027-01-01. None of the
/// new members grants a permission, states a fact or is read by any other rule, and the approved synthetic fixtures need none of them.
/// </summary>
public sealed class DialogueContentTests
{
    private const string People = "town/definitions/people.json";
    private const string Narrative = "case/definitions/narrative.json";
    private const string Alibi = "test:pni/anna-alibi";
    private const string Silent = "test:pni/bertil-silent";
    private const string Home = "test:prop/anna-was-home";
    private const string Anna = "test:person/anna";
    private const string Bertil = "test:person/bertil";

    private static FixtureSet Fixture() => FixtureSet.Load("scenario-valid");

    private static FixtureSet Proposition(FixtureSet set, Action<System.Text.Json.Nodes.JsonObject> edit) => set.EditDefinition(Narrative, Home, edit);

    private static FixtureSet Entry(FixtureSet set, string id, Action<System.Text.Json.Nodes.JsonObject> edit) => set.EditDefinition(Narrative, id, edit);

    private static IEnumerable<string> ErrorCodes(FixtureSet set) => Errors(Validate(set)).Select(e => e.Code);

    private static LoadedDefinitionView Definitions(FixtureSet set)
    {
        var result = Validate(set);
        return new LoadedDefinitionView(result.Candidates.SelectMany(p => p.Definitions).ToList());
    }

    private sealed class LoadedDefinitionView(List<StadensFall.Content.Loading.LoadedDefinition> all)
    {
        public StadensFall.Content.Loading.LoadedDefinition Get(string id) => all.First(d => d.Id.Value == id);

        public EntityKind? KindOf(string id) => all.FirstOrDefault(d => d.Id.Value == id) is { } d && EntityKindNames.TryParse(d.Kind, out var kind) ? kind : null;
    }

    private static AuthoredId Id(string text) => AuthoredId.Parse(text).Value;

    // ---- topic terms and referents ----

    [Fact]
    public void A_proposition_with_terms_and_referents_validates_and_reads_as_a_topic()
    {
        var set = Proposition(Fixture(), p =>
        {
            p["terms"] = J("""["Hemma","var hemma", "alibi"]""");
            p["referents"] = J($"""["{Bertil}"]""");
        });

        Assert.Empty(ErrorCodes(set));
        var view = Definitions(set);
        var topic = DialogueContentReader.ReadTopic(Id(Home), view.Get(Home).Body, view.KindOf)!;

        Assert.Equal(new PropositionId(Id(Home)), topic.Topic);
        Assert.Equal(3, topic.TermWords.Length);
        Assert.Equal([EntityId.Authored(EntityKind.Person, Id(Bertil))], topic.Referents.AsEnumerable());
        Assert.False(topic.IsProtected);
    }

    [Fact]
    public void A_proposition_without_terms_has_no_topic_definition()
    {
        var view = Definitions(Fixture());

        Assert.Null(DialogueContentReader.ReadTopic(Id(Home), view.Get(Home).Body, view.KindOf));
    }

    [Fact]
    public void A_term_with_no_word_or_a_repeated_term_is_SCEN_036()
    {
        var empty = Proposition(Fixture(), p => p["terms"] = J("""["hemma","?!"]"""));
        var repeated = Proposition(Fixture(), p => p["terms"] = J("""["Hemma","hemma!"]"""));

        Assert.Equal([DiagnosticCodes.ScenTopicTermInvalid], ErrorCodes(empty));
        Assert.Equal([DiagnosticCodes.ScenTopicTermInvalid], ErrorCodes(repeated));
    }

    [Fact]
    public void A_referent_that_is_not_an_entity_a_question_can_refer_to_is_a_reference_error()
    {
        var set = Proposition(Fixture(), p => p["referents"] = J("""["test:cover/anna-alibi"]"""));

        Assert.Contains(DiagnosticCodes.RefWrongKind, ErrorCodes(set));
    }

    // ---- stated certainty of the speaker (Owner decision 2027-01-01, option B; contracts 3.13) ----

    [Theory]
    [InlineData("low", Certainty.Low)]
    [InlineData("medium", Certainty.Medium)]
    [InlineData("high", Certainty.High)]
    [InlineData("certain", Certainty.Certain)]
    public void An_authored_stated_certainty_validates_and_reads_as_authored(string value, Certainty expected)
    {
        var set = Entry(Fixture(), Alibi, e => e["stated_certainty"] = value);

        Assert.Empty(ErrorCodes(set));
        Assert.Equal(expected, DialogueContentReader.ReadStatedCertainty(Definitions(set).Get(Alibi).Body));
    }

    [Fact]
    public void An_entry_without_a_stated_certainty_reads_none_so_the_recorded_default_applies()
    {
        Assert.Null(DialogueContentReader.ReadStatedCertainty(Definitions(Fixture()).Get(Alibi).Body));
    }

    [Fact]
    public void A_stated_certainty_that_is_not_one_of_the_four_levels_is_a_schema_error_and_never_repaired()
    {
        // The schema layer refuses it before the scenario layer reads the entry, so SFC-SCEN-037 (a malformed surface fragment) does not apply and no new code is needed.
        var set = Entry(Fixture(), Alibi, e => e["stated_certainty"] = "probably");

        Assert.Contains(DiagnosticCodes.SchemaViolation, ErrorCodes(set));
        Assert.DoesNotContain(DiagnosticCodes.ScenSurfaceInvalid, ErrorCodes(set));
    }

    [Fact]
    public void A_stated_certainty_changes_nothing_else_about_the_entry()
    {
        var plain = Fixture();
        var authored = Entry(Fixture(), Alibi, e => e["stated_certainty"] = "certain");

        Assert.Equal(ErrorCodes(plain), ErrorCodes(authored));
        Assert.Equal(
            DialogueContentReader.ReadSurface(Definitions(plain).Get(Alibi).Body).Select(f => f.Text),
            DialogueContentReader.ReadSurface(Definitions(authored).Get(Alibi).Body).Select(f => f.Text));
    }

    // ---- surface fragments ----

    private const string Surface = """
        [
          {"proposition":"test:prop/anna-was-home","polarity":"affirms","text":"Jag var hemma hela kvällen."},
          {"proposition":"test:prop/anna-was-home","polarity":"affirms","text":"Vi åt middag tidigt.","optional":true}
        ]
        """;

    [Fact]
    public void Authored_surface_fragments_validate_and_read_in_order_with_required_and_optional_apart()
    {
        var set = Entry(Fixture(), Alibi, e => e["surface"] = J(Surface));

        Assert.Empty(ErrorCodes(set));
        var fragments = DialogueContentReader.ReadSurface(Definitions(set).Get(Alibi).Body);

        Assert.Equal(["Jag var hemma hela kvällen.", "Vi åt middag tidigt."], fragments.Select(f => f.Text));
        Assert.Equal([false, true], fragments.Select(f => f.IsOptional));
        Assert.All(fragments, f => Assert.Equal(new Assertion(new PropositionId(Id(Home)), Polarity.Affirms), f.About));
    }

    [Fact]
    public void A_fragment_for_an_assertion_the_entry_does_not_list_is_SCEN_037()
    {
        var set = Entry(Fixture(), Alibi, e => e["surface"] = J("""[{"proposition":"test:prop/anna-was-home","polarity":"denies","text":"Jag var inte hemma."}]"""));

        Assert.Equal([DiagnosticCodes.ScenSurfaceInvalid], ErrorCodes(set));
    }

    [Fact]
    public void A_fragment_on_a_withholding_entry_is_SCEN_037_because_such_an_entry_lists_no_assertion()
    {
        var set = Entry(Fixture(), Silent, e => e["surface"] = J("""[{"proposition":"test:prop/anna-was-home","polarity":"affirms","text":"Jag säger inget."}]"""));

        Assert.Equal([DiagnosticCodes.ScenSurfaceInvalid], ErrorCodes(set));
    }

    [Fact]
    public void Two_required_fragments_for_one_assertion_are_SCEN_037_but_a_required_and_an_optional_one_are_not()
    {
        var twoRequired = Entry(Fixture(), Alibi, e => e["surface"] = J("""
            [{"proposition":"test:prop/anna-was-home","polarity":"affirms","text":"En."},{"proposition":"test:prop/anna-was-home","polarity":"affirms","text":"Två."}]
            """));

        Assert.Equal([DiagnosticCodes.ScenSurfaceInvalid], ErrorCodes(twoRequired));
        Assert.Empty(ErrorCodes(Entry(Fixture(), Alibi, e => e["surface"] = J(Surface))));
    }

    [Fact]
    public void A_fragment_that_is_blank_or_an_identifier_is_SCEN_037_because_wording_is_never_an_identifier()
    {
        var blank = Entry(Fixture(), Alibi, e => e["surface"] = J("""[{"proposition":"test:prop/anna-was-home","polarity":"affirms","text":"   "}]"""));
        var identifier = Entry(Fixture(), Alibi, e => e["surface"] = J("""[{"proposition":"test:prop/anna-was-home","polarity":"affirms","text":"test:prop/anna-was-home"}]"""));

        Assert.Equal([DiagnosticCodes.ScenSurfaceInvalid], ErrorCodes(blank));
        Assert.Equal([DiagnosticCodes.ScenSurfaceInvalid], ErrorCodes(identifier));
    }

    [Fact]
    public void A_surface_member_outside_the_form_is_a_schema_error()
    {
        var set = Entry(Fixture(), Alibi, e => e["surface"] = J("""[{"proposition":"test:prop/anna-was-home","polarity":"affirms","text":"Hej.","truth":true}]"""));

        Assert.Contains(ErrorCodes(set), c => c is DiagnosticCodes.SchemaViolation or DiagnosticCodes.SchemaNullOrUnknownMember);
    }

    // ---- initial state of a person ----

    [Fact]
    public void An_authored_initial_state_validates_and_reads_as_the_override_of_the_given_values_only()
    {
        var set = Fixture().EditDefinition(People, Anna, p => p["initial_state"] = J("""{"mood":4,"cooperation":0}"""));

        Assert.Empty(ErrorCodes(set));
        var state = DialogueContentReader.ReadInitialState(Definitions(set).Get(Anna).Body);

        Assert.Equal(new AuthoredInitialState(4, null, 0), state);
        var initial = InterpersonalScale.Initial(new Reference<PersonKind>(EntityId.Authored(EntityKind.Person, Id(Anna))), state);
        Assert.Equal((4, 2, 0), (initial.Mood.Value, initial.Trust.Value, initial.Cooperation.Value));
    }

    [Fact]
    public void A_person_without_an_initial_state_gets_none_and_so_the_neutral_default()
    {
        Assert.Null(DialogueContentReader.ReadInitialState(Definitions(Fixture()).Get(Anna).Body));
    }

    [Theory]
    [InlineData("""{"mood":5}""")]
    [InlineData("""{"trust":-1}""")]
    [InlineData("""{"cooperation":2.5}""")]
    [InlineData("""{"confession":3}""")]
    public void An_initial_state_outside_the_five_level_scale_or_the_form_is_a_schema_error(string state)
    {
        var set = Fixture().EditDefinition(People, Anna, p => p["initial_state"] = J(state));

        Assert.NotEmpty(ErrorCodes(set));
    }

    // ---- the extension changes nothing else ----

    [Fact]
    public void Adding_terms_surface_and_initial_state_changes_no_other_finding()
    {
        // An edited file is written back as ordinary JSON, which the development profile reports as a non-canonical warning. That warning is the edit itself, not a finding about the new members.
        static List<string> Codes(FixtureSet set) => [.. Validate(set).Diagnostics.Select(d => d.Code).Where(c => c != DiagnosticCodes.FileNotCanonical)];
        var edited = Fixture().EditDefinition(Narrative, Home, p => p["note"] = "Anna says that she was at home.");
        var extended = Fixture()
            .EditDefinition(Narrative, Home, p => p["terms"] = J("""["hemma"]"""))
            .EditDefinition(Narrative, Alibi, e => e["surface"] = J(Surface))
            .EditDefinition(People, Anna, p => p["initial_state"] = J("""{"trust":1}"""));

        Assert.Equal(Codes(edited), Codes(extended));
    }

    [Fact]
    public void The_two_new_codes_are_errors_of_the_scenario_layer()
    {
        Assert.Equal(DiagnosticSeverity.Error, DiagnosticCodes.DefaultSeverity(DiagnosticCodes.ScenTopicTermInvalid));
        Assert.Equal(DiagnosticSeverity.Error, DiagnosticCodes.DefaultSeverity(DiagnosticCodes.ScenSurfaceInvalid));
        Assert.Equal(DiagnosticLayer.Scen, DiagnosticCodes.LayerOf(DiagnosticCodes.ScenTopicTermInvalid));
        Assert.Equal(DiagnosticLayer.Scen, DiagnosticCodes.LayerOf(DiagnosticCodes.ScenSurfaceInvalid));
    }
}
