using System.Reflection;
using System.Text.Json.Nodes;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Validation.Semantics;
using StadensFall.Core.Information;
using Xunit;
using static StadensFall.Content.Tests.FixtureSet;
using static StadensFall.Content.Tests.FixtureValidation;

namespace StadensFall.Content.Tests;

/// <summary>
/// The Owner decisions of 2026-12-28 on generation controls and relevance (contracts 3.9 and 3.9a, task 2.9), exercised through the fixture packages:
/// <c>intentionally_absent</c> as a control of its own, relevance as a default that a case-scoped overlay and a per-attribute override refine (effective
/// relevance is the most restrictive, a protected property never loses protection through a background classification), and the separation of generation
/// relevance from disclosure permissions.
/// </summary>
public sealed class GenerationRelevanceTests
{
    private const string People = "town/definitions/people.json";
    private const string Relevance = "case/definitions/relevance.json";
    private const string Narrative = "case/definitions/narrative.json";
    private const string Dagny = "test:person/dagny";
    private const string Bertil = "test:person/bertil";
    private const string Overlay = "test:relevance/scenario-fixture/dagny";
    private const string BertilSilent = "test:pni/bertil-silent";

    private static FixtureSet Fixture() => FixtureSet.Load("scenario-valid");

    private static FixtureSet Person(FixtureSet set, string id, Action<JsonObject> edit) => set.EditDefinition(People, id, edit);

    private static FixtureSet Case(FixtureSet set, Action<JsonObject> edit) => set.EditDefinition(Relevance, Overlay, edit);

    private static JsonObject Generation(JsonObject person) => person["generation"]!.AsObject();

    private static JsonObject Attributes(JsonObject person) => person["attributes"]!.AsObject();

    private static IEnumerable<string> CodesOf(FixtureSet set) => Errors(Validate(set)).Select(e => e.Code);

    private static Diagnostic Only(FixtureSet set, string code)
    {
        var errors = Errors(Validate(set));
        var found = errors.Where(e => e.Code == code).ToList();
        Assert.True(found.Count == 1, $"Expected exactly one {code}. Errors: {string.Join(" | ", errors)}");
        return found[0];
    }

    // ---- IntentionallyAbsent, IntentionallyUnknown and Excluded are three distinct controls (Owner decision 3) ---------------------------------------------------

    [Fact]
    public void The_positive_fixture_uses_all_six_controls_and_the_case_overlay_and_validates()
    {
        Assert.Empty(Errors(Validate(Fixture())));
    }

    [Fact]
    public void IntentionallyAbsent_preserves_a_known_absence_and_a_value_or_an_unknown_contradicts_it()
    {
        Only(Person(Fixture(), Dagny, p => Attributes(p)["hairstyle"] = J("""{"known":"kort"}""")), DiagnosticCodes.ScenIntentionallyAbsentHasNoAbsence);
        Only(Person(Fixture(), Dagny, p => Attributes(p)["hairstyle"] = J("""{"unknown":true}""")), DiagnosticCodes.ScenIntentionallyAbsentHasNoAbsence);
        Only(Person(Fixture(), Dagny, p => Attributes(p)["hairstyle"] = J("""{"around":"kort"}""")), DiagnosticCodes.ScenIntentionallyAbsentHasNoAbsence);
    }

    [Fact]
    public void IntentionallyAbsent_prohibits_filling_the_value_through_generation()
    {
        Only(Person(Fixture(), Dagny, p => p["generated_attributes"] = J("""["hairstyle"]""")), DiagnosticCodes.ScenGeneratedValueForbidden);
    }

    [Fact]
    public void IntentionallyUnknown_still_requires_unknown_and_an_explicit_absence_contradicts_it()
    {
        Only(Person(Fixture(), Dagny, p => Attributes(p)["eye_colour"] = J("""{"absent":true}""")), DiagnosticCodes.ScenIntentionallyUnknownHasValue);
    }

    [Fact]
    public void Excluded_prohibits_generation_only_and_establishes_neither_absence_nor_unknown()
    {
        // weight_kg is Excluded and unknown in the fixture. An explicit absence and an authored value are both accepted: Excluded says nothing about either.
        Assert.Empty(Errors(Validate(Person(Fixture(), Dagny, p => Attributes(p)["weight_kg"] = J("""{"absent":true}""")))));
        Assert.Empty(Errors(Validate(Person(Fixture(), Dagny, p => Attributes(p)["weight_kg"] = J("""{"known":70}""")))));
        // It still never carries a generated value.
        Only(Person(Fixture(), Dagny, p => p["generated_attributes"] = J("""["weight_kg"]""")), DiagnosticCodes.ScenGeneratedValueForbidden);
    }

    [Fact]
    public void An_intentionally_absent_control_is_a_closed_form()
    {
        Assert.Contains(DiagnosticCodes.SchemaViolation, CodesOf(Person(Fixture(), Dagny, p => Generation(p)["hairstyle"] = J("""{"mode":"intentionally_absent","constraint":{"allowed":["kal"]}}"""))));
    }

    // ---- relevance is a default, refined per property and per case (Owner decision 1) ------------------------------------------------------------------------

    [Fact]
    public void The_person_default_decides_when_nothing_refines_it()
    {
        // Dagny is a background person: a missing control is no error and carries no permission.
        Assert.Empty(Errors(Validate(Person(Fixture(), Dagny, p => Generation(p).Remove("shoe_size")))));
        // With a case_relevant default the same missing control is SFC-SCEN-025.
        var error = Only(Person(Fixture(), Dagny, p => { p["relevance"] = "case_relevant"; Generation(p).Remove("shoe_size"); }), DiagnosticCodes.ScenControlRequired);
        Assert.Contains("shoe_size", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_property_level_override_makes_one_property_require_a_control_and_not_the_others()
    {
        // bertil is background. His eye colour is stated protected, so only that slot needs a control.
        var error = Only(Person(Fixture(), Bertil, p => p["attribute_relevance"] = J("""{"eye_colour":"protected"}""")), DiagnosticCodes.ScenControlRequired);
        Assert.Contains("eye_colour", error.Message, StringComparison.Ordinal);
        Assert.EndsWith("/attributes/eye_colour", error.Subject.Pointer, StringComparison.Ordinal);
        // The same override with a control is accepted.
        Assert.Empty(Errors(Validate(Person(Fixture(), Bertil, p =>
        {
            p["attribute_relevance"] = J("""{"eye_colour":"protected"}""");
            p["generation"]!.AsObject()["eye_colour"] = J("""{"mode":"intentionally_unknown"}""");
        }))));
    }

    [Fact]
    public void A_case_scoped_overlay_makes_a_property_require_a_control_only_in_that_mystery_and_names_the_overlay()
    {
        // Without the overlay a missing height control is fine (the person is a background person).
        Assert.Empty(Errors(Validate(Person(Fixture().Remove(Relevance), Dagny, p => Generation(p).Remove("height_cm")))));

        // With the overlay (height_cm protected in this mystery) the same person has to carry the control.
        var error = Only(Person(Fixture(), Dagny, p => Generation(p).Remove("height_cm")), DiagnosticCodes.ScenControlRequired);
        Assert.Equal(Overlay, error.Subject.EntityId);
        Assert.EndsWith("/attribute_relevance/height_cm", error.Subject.Pointer, StringComparison.Ordinal);
        Assert.Contains("protected", error.Message, StringComparison.Ordinal);
        Assert.Contains(error.Related, r => r.Role == "person" && r.Location.EntityId == Dagny);

        // case_relevant in the overlay requires it too.
        Only(Person(Fixture(), Dagny, p => Generation(p).Remove("weight_kg")), DiagnosticCodes.ScenControlRequired);
    }

    [Fact]
    public void A_background_person_of_one_case_may_be_relevant_in_another_without_changing_the_person()
    {
        // The person definition is untouched (default background). The overlay of a different mystery would classify other properties. The person default is
        // never a campaign-wide classification: removing the overlay returns the person to its default.
        var withoutOverlay = Fixture().Remove(Relevance);
        Assert.Empty(Errors(Validate(Person(withoutOverlay, Dagny, p => Generation(p).Remove("height_cm")))));
        Assert.Empty(Errors(Validate(Person(Fixture(), Dagny, _ => { }))));
    }

    // ---- effective relevance is the most restrictive and protection is never lost (Owner decision 1) -----------------------------------------------------------

    [Fact]
    public void Effective_relevance_is_the_most_restrictive_of_the_declarations()
    {
        var where = new DiagnosticLocation("p", 1, "f.json", "/x");
        RelevanceDeclaration D(RelevanceLevel level, GenerationRelevance relevance) => new(level, relevance, where);
        Assert.Equal(GenerationRelevance.Background, RelevanceRules.Effective([]));
        Assert.Equal(GenerationRelevance.Protected, RelevanceRules.Effective([D(RelevanceLevel.PersonDefault, GenerationRelevance.Background), D(RelevanceLevel.CaseProperty, GenerationRelevance.Protected)]));
        Assert.Equal(GenerationRelevance.Protected, RelevanceRules.Effective([D(RelevanceLevel.PersonDefault, GenerationRelevance.Protected), D(RelevanceLevel.Property, GenerationRelevance.Background)]));
        Assert.Equal(GenerationRelevance.CaseRelevant, RelevanceRules.Effective([D(RelevanceLevel.PersonDefault, GenerationRelevance.Background), D(RelevanceLevel.CaseDefault, GenerationRelevance.CaseRelevant)]));
        Assert.False(RelevanceRules.RequiresControl(GenerationRelevance.Background));
        Assert.True(RelevanceRules.RequiresControl(GenerationRelevance.CaseRelevant));
        Assert.True(RelevanceRules.RequiresControl(GenerationRelevance.Protected));
    }

    [Fact]
    public void A_property_level_background_never_downgrades_a_protected_person_default()
    {
        var set = Person(Fixture(), Dagny, p => { p["relevance"] = "protected"; p["attribute_relevance"] = J("""{"weight_kg":"background"}"""); });
        var findings = Errors(Validate(set)).Where(e => e.Code == DiagnosticCodes.ScenRelevanceDowngrade && e.Subject.EntityId == Dagny).ToList();
        var error = Assert.Single(findings);
        Assert.EndsWith("/attribute_relevance/weight_kg", error.Subject.Pointer, StringComparison.Ordinal);
        Assert.Contains(error.Related, r => r.Role == "protected_classification" && r.Location.Pointer == definitionPointer(error, "/relevance"));

        // The property is still protected: the control requirement stays in force although the property says background.
        Assert.Contains(DiagnosticCodes.ScenControlRequired, CodesOf(Person(set, Dagny, p => Generation(p).Remove("weight_kg"))));

        static string definitionPointer(Diagnostic downgrade, string suffix) => downgrade.Subject.Pointer![..downgrade.Subject.Pointer!.IndexOf("/attribute_relevance", StringComparison.Ordinal)] + suffix;
    }

    [Fact]
    public void A_case_scoped_background_never_downgrades_a_protected_property_and_is_reported_on_the_overlay()
    {
        // The person says that height is protected. The mystery overlay says background for it.
        var set = Person(Fixture(), Dagny, p => p["attribute_relevance"] = J("""{"height_cm":"protected"}"""));
        set = Case(set, c => c["attribute_relevance"] = J("""{"height_cm":"background"}"""));
        var error = Assert.Single(Errors(Validate(set)), e => e.Code == DiagnosticCodes.ScenRelevanceDowngrade && e.Subject.EntityId == Overlay && e.Subject.Pointer!.EndsWith("/attribute_relevance/height_cm", StringComparison.Ordinal));
        Assert.Contains(error.Related, r => r.Role == "protected_classification" && r.Location.EntityId == Dagny);

        // A case-scoped person default of background does not lower a protected person default either.
        var general = Person(Fixture(), Dagny, p => p["relevance"] = "protected");
        Assert.Contains(Errors(Validate(general)), e => e.Code == DiagnosticCodes.ScenRelevanceDowngrade && e.Subject.EntityId == Overlay && e.Subject.Pointer == "/definitions/0/relevance");
    }

    [Fact]
    public void A_more_specific_protected_classification_of_a_background_default_is_the_intended_pattern_and_no_finding()
    {
        Assert.DoesNotContain(CodesOf(Person(Fixture(), Dagny, p => p["attribute_relevance"] = J("""{"hair_colour":"protected"}"""))), c => c == DiagnosticCodes.ScenRelevanceDowngrade);
        Assert.Empty(Errors(Validate(Fixture())));
    }

    [Fact]
    public void An_overlay_outside_the_package_of_its_mystery_is_SCEN_028()
    {
        var set = Fixture().EditManifest("case", m => m with { PackageType = StadensFall.Content.Manifest.PackageType.TownExtension });
        Assert.Contains(DiagnosticCodes.ScenRelevanceOverlayScope, CodesOf(set));
    }

    // ---- case-specific relevance is an explicit rule of scope (Owner decision of task 2.10, contracts 3.9a), through the validator -------------------------------

    private static List<Diagnostic> Downgrades(FixtureSet set) => [.. Errors(Validate(set)).Where(e => e.Code == DiagnosticCodes.ScenRelevanceDowngrade)];

    [Fact]
    public void A_background_person_default_with_a_protected_case_default_is_valid_and_the_property_is_protected_in_that_case()
    {
        // Dagny's default is background. The overlay classifies her as protected in this mystery: that raises protection, it is not a downgrade.
        var protectedInCase = Case(Fixture(), c => c["relevance"] = "protected");
        Assert.Empty(Errors(Validate(protectedInCase)));

        // Effective relevance is protected in the case of the overlay: a property without a control is SFC-SCEN-025, reported on the overlay.
        var error = Only(Person(protectedInCase, Dagny, p => Generation(p).Remove("shoe_size")), DiagnosticCodes.ScenControlRequired);
        Assert.Equal(Overlay, error.Subject.EntityId);
        Assert.EndsWith("/relevance", error.Subject.Pointer, StringComparison.Ordinal);
        Assert.Contains("shoe_size", error.Message, StringComparison.Ordinal);
        Assert.Contains("protected", error.Message, StringComparison.Ordinal);

        // In no other case: without the overlay the same missing control is accepted (the person is a background person).
        Assert.Empty(Errors(Validate(Person(Fixture().Remove(Relevance), Dagny, p => Generation(p).Remove("shoe_size")))));
    }

    [Fact]
    public void A_background_person_attribute_with_a_protected_case_default_is_valid_and_the_property_is_protected_in_that_case()
    {
        // The exact question: shoe size is background by the person's own attribute override, and the mystery says that the person is protected in this case.
        var set = Case(Person(Fixture(), Dagny, p => p["attribute_relevance"] = J("""{"shoe_size":"background"}""")), c => c["relevance"] = "protected");
        Assert.Empty(Errors(Validate(set)));
        Assert.Empty(Downgrades(set));

        var error = Only(Person(set, Dagny, p => Generation(p).Remove("shoe_size")), DiagnosticCodes.ScenControlRequired);
        Assert.Equal(Overlay, error.Subject.EntityId);
        Assert.Contains("shoe_size", error.Message, StringComparison.Ordinal);
        Assert.Contains("protected", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_background_person_default_with_a_protected_case_attribute_is_valid_and_protected_in_that_case()
    {
        // This is the fixture itself (height_cm is protected by the overlay, the person default is background). The control is enforced for the case only.
        Assert.Empty(Errors(Validate(Fixture())));
        Assert.Empty(Errors(Validate(Person(Fixture().Remove(Relevance), Dagny, p => Generation(p).Remove("height_cm")))));
        var error = Only(Person(Fixture(), Dagny, p => Generation(p).Remove("height_cm")), DiagnosticCodes.ScenControlRequired);
        Assert.EndsWith("/attribute_relevance/height_cm", error.Subject.Pointer, StringComparison.Ordinal);
    }

    [Fact]
    public void A_protected_person_default_with_a_background_case_default_is_rejected_once_on_the_overlay_and_stays_protected()
    {
        var set = Person(Fixture(), Dagny, p => p["relevance"] = "protected");
        // One finding for the whole overlay default, not one per attribute, at the overlay, relating the person's classification.
        var error = Assert.Single(Downgrades(set));
        Assert.Equal(Overlay, error.Subject.EntityId);
        Assert.EndsWith("/relevance", error.Subject.Pointer, StringComparison.Ordinal);
        Assert.Contains(error.Related, r => r.Role == "protected_classification" && r.Location.EntityId == Dagny && r.Location.Pointer!.EndsWith("/relevance", StringComparison.Ordinal));

        // Effective relevance stays protected: SFC-SCEN-025 is still enforced for a property without a control.
        var withoutControl = Person(set, Dagny, p => Generation(p).Remove("shoe_size"));
        Assert.Contains(Errors(Validate(withoutControl)), e => e.Code == DiagnosticCodes.ScenControlRequired && e.Subject.EntityId == Dagny && e.Message.Contains("shoe_size", StringComparison.Ordinal));
    }

    [Fact]
    public void A_protected_person_attribute_with_a_background_case_attribute_is_rejected_on_the_overlay_and_stays_protected()
    {
        // The overlay default is case_relevant here, so that the case attribute is the only background declaration.
        var set = Case(
            Person(Fixture(), Dagny, p => p["attribute_relevance"] = J("""{"hair_colour":"protected"}""")),
            c => { c["relevance"] = "case_relevant"; c["attribute_relevance"] = J("""{"hair_colour":"background"}"""); });
        var error = Assert.Single(Downgrades(set));
        Assert.Equal(Overlay, error.Subject.EntityId);
        Assert.EndsWith("/attribute_relevance/hair_colour", error.Subject.Pointer, StringComparison.Ordinal);
        Assert.Contains(error.Related, r => r.Role == "protected_classification" && r.Location.EntityId == Dagny);
        Assert.Contains("hair_colour", error.Message, StringComparison.Ordinal);

        // Still protected: a missing control is SFC-SCEN-025 on the person.
        Assert.Contains(Errors(Validate(Person(set, Dagny, p => Generation(p).Remove("hair_colour")))), e => e.Code == DiagnosticCodes.ScenControlRequired && e.Subject.EntityId == Dagny);
    }

    [Fact]
    public void A_protected_person_attribute_beside_a_background_case_default_is_not_a_downgrade_and_stays_protected()
    {
        // The overlay has to state a default. A default of background does not lower a more specific protected attribute override of the person: that attribute
        // stays protected in every case (the intended pattern of the previous tests). Only an attribute-level background of the overlay would be a downgrade.
        var set = Person(Fixture(), Dagny, p => p["attribute_relevance"] = J("""{"hair_colour":"protected"}"""));
        Assert.Empty(Errors(Validate(set)));
        Assert.Empty(Downgrades(set));

        // Owner decision (contracts 3.9a): the background case default is valid and the attribute keeps its protection in this case. The overlay is present in the
        // fixture, and removing the control of the protected attribute is exactly one SFC-SCEN-025 for that attribute; the other attributes (background) need none.
        var error = Only(Person(set, Dagny, p => Generation(p).Remove("hair_colour")), DiagnosticCodes.ScenControlRequired);
        Assert.Equal(Dagny, error.Subject.EntityId);
        Assert.Contains("hair_colour", error.Message, StringComparison.Ordinal);
        Assert.Contains("protected", error.Message, StringComparison.Ordinal);

        // The rule itself: the most restrictive of the person's protected attribute and the case's background default is protected.
        Assert.Equal(
            GenerationRelevance.Protected,
            RelevanceRules.Effective([Declared(RelevanceLevel.Property, GenerationRelevance.Protected), Declared(RelevanceLevel.CaseDefault, GenerationRelevance.Background)]));
    }

    [Fact]
    public void A_protected_case_default_with_a_background_case_attribute_is_rejected_on_the_overlay()
    {
        var set = Case(Fixture(), c => { c["relevance"] = "protected"; c["attribute_relevance"] = J("""{"height_cm":"background"}"""); });
        var error = Assert.Single(Downgrades(set));
        Assert.Equal(Overlay, error.Subject.EntityId);
        Assert.EndsWith("/attribute_relevance/height_cm", error.Subject.Pointer, StringComparison.Ordinal);
        Assert.Contains(error.Related, r => r.Role == "protected_classification" && r.Location.EntityId == Overlay && r.Location.Pointer!.EndsWith("/relevance", StringComparison.Ordinal));
    }

    // ---- the explicit scope rule for a downgrade (Owner decision of task 2.10, contracts 3.9a), pure ---------------------------------------------------------

    private static RelevanceDeclaration Declared(RelevanceLevel level, GenerationRelevance relevance) =>
        new(level, relevance, new DiagnosticLocation("p", 1, "f.json", "/" + level));

    [Theory]
    // background level, protected level, is a downgrade
    [InlineData(RelevanceLevel.CaseDefault, RelevanceLevel.PersonDefault, true)]
    [InlineData(RelevanceLevel.CaseDefault, RelevanceLevel.Property, false)] // a default never lowers a more specific protected attribute override
    [InlineData(RelevanceLevel.CaseProperty, RelevanceLevel.PersonDefault, true)]
    [InlineData(RelevanceLevel.CaseProperty, RelevanceLevel.Property, true)]
    [InlineData(RelevanceLevel.CaseProperty, RelevanceLevel.CaseDefault, true)]
    [InlineData(RelevanceLevel.Property, RelevanceLevel.PersonDefault, true)]
    // person scope with a protected case scope: case scope raises protection within its case and is never a downgrade
    [InlineData(RelevanceLevel.PersonDefault, RelevanceLevel.CaseDefault, false)]
    [InlineData(RelevanceLevel.PersonDefault, RelevanceLevel.CaseProperty, false)]
    [InlineData(RelevanceLevel.Property, RelevanceLevel.CaseDefault, false)]
    [InlineData(RelevanceLevel.Property, RelevanceLevel.CaseProperty, false)]
    // a more specific protected classification of a background default is the intended pattern, and a classification does not downgrade itself
    [InlineData(RelevanceLevel.PersonDefault, RelevanceLevel.Property, false)]
    [InlineData(RelevanceLevel.CaseDefault, RelevanceLevel.CaseProperty, false)]
    [InlineData(RelevanceLevel.PersonDefault, RelevanceLevel.PersonDefault, false)]
    [InlineData(RelevanceLevel.CaseProperty, RelevanceLevel.CaseProperty, false)]
    public void The_scope_rule_for_a_downgrade_over_every_pair_of_levels(RelevanceLevel background, RelevanceLevel protectedLevel, bool downgrade)
    {
        var low = Declared(background, GenerationRelevance.Background);
        var high = Declared(protectedLevel, GenerationRelevance.Protected);
        Assert.Equal(downgrade, RelevanceRules.IsDowngrade(low, high));
        Assert.Equal(downgrade ? 1 : 0, RelevanceRules.CheckNoDowngrade("test:person/p", "height_cm", [low, high]).Count);
        Assert.Equal(GenerationRelevance.Protected, RelevanceRules.Effective([low, high])); // effective relevance is the most restrictive in every case
    }

    [Fact]
    public void Only_a_background_under_a_protected_declaration_can_be_a_downgrade_and_a_case_relevant_one_never_is()
    {
        var protectedPerson = Declared(RelevanceLevel.PersonDefault, GenerationRelevance.Protected);
        Assert.False(RelevanceRules.IsDowngrade(Declared(RelevanceLevel.CaseDefault, GenerationRelevance.CaseRelevant), protectedPerson));
        Assert.False(RelevanceRules.IsDowngrade(Declared(RelevanceLevel.CaseDefault, GenerationRelevance.Protected), protectedPerson));
        Assert.False(RelevanceRules.IsDowngrade(Declared(RelevanceLevel.CaseDefault, GenerationRelevance.Background), Declared(RelevanceLevel.PersonDefault, GenerationRelevance.CaseRelevant)));
    }

    [Fact]
    public void The_protected_declaration_of_another_definition_is_context_and_only_the_background_declaration_is_reported()
    {
        var own = Declared(RelevanceLevel.PersonDefault, GenerationRelevance.Protected);
        var overlay = Declared(RelevanceLevel.CaseDefault, GenerationRelevance.Background);
        // The overlay is checked against the person's declaration: one finding, at the overlay, relating the person's declaration.
        var finding = Assert.Single(RelevanceRules.CheckNoDowngrade("test:person/p", "height_cm", [overlay], applying: [own]));
        Assert.Equal(overlay.Where, finding.Subject);
        Assert.Equal(own.Where, Assert.Single(finding.Related).Location);
        // Both default-level: the finding does not name the attribute.
        Assert.DoesNotContain("height_cm", finding.Message, StringComparison.Ordinal);
        // The person's declarations alone have nothing to report, and the context declarations are never findings of their own.
        Assert.Empty(RelevanceRules.CheckNoDowngrade("test:person/p", "height_cm", [own]));
    }

    // ---- relevance and disclosure are separate concepts (Owner decision 1) -----------------------------------------------------------------------------------------

    [Fact]
    public void Relevance_never_changes_what_a_narrative_entry_may_disclose_and_disclosure_never_changes_relevance()
    {
        static List<string> Narrative_(FixtureSet set) =>
            [.. Validate(set).Diagnostics.Where(d => d.Layer == DiagnosticLayer.Scen && d.Code is not DiagnosticCodes.ScenControlRequired and not DiagnosticCodes.ScenRelevanceDowngrade).Select(d => d.Code + d.Subject.EntityId)];

        // Relevance of the person changes (background, case_relevant, protected): the findings about the narrative entries are the same.
        var baseline = Narrative_(Fixture());
        foreach (var relevance in new[] { "background", "case_relevant", "protected" })
        {
            Assert.Equal(baseline, Narrative_(Person(Fixture(), Bertil, p => p["relevance"] = relevance)));
        }

        // The disclosure permission of an entry changes: the relevance findings (SFC-SCEN-025 and SFC-SCEN-026) are the same.
        static List<string> RelevanceFindings(FixtureSet set) =>
            [.. Validate(set).Diagnostics.Where(d => d.Code is DiagnosticCodes.ScenControlRequired or DiagnosticCodes.ScenRelevanceDowngrade).Select(d => d.Code + d.Subject.EntityId + d.Subject.Pointer)];
        var protectedBertil = Person(Fixture(), Bertil, p => p["relevance"] = "protected");
        var disclose = RelevanceFindings(protectedBertil);
        Assert.NotEmpty(disclose);
        var withheldOrDisclosed = Fixture().EditDefinition(Narrative, BertilSilent, e => e["permission"] = "disclose");
        withheldOrDisclosed = Person(withheldOrDisclosed, Bertil, p => p["relevance"] = "protected");
        Assert.Equal(disclose, RelevanceFindings(withheldOrDisclosed));
    }

    [Fact]
    public void The_relevance_rules_know_nothing_about_disclosure_and_the_pni_entry_has_no_relevance()
    {
        var rules = typeof(RelevanceRules).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        var types = rules.SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType)).Select(t => t.FullName ?? string.Empty);
        Assert.DoesNotContain(types, n => n.Contains("Disclosure", StringComparison.Ordinal) || n.Contains("PniEntry", StringComparison.Ordinal) || n.Contains("GenerationControl", StringComparison.Ordinal));
        Assert.DoesNotContain(typeof(PniEntry).GetProperties(), p => p.PropertyType == typeof(GenerationRelevance) || p.Name.Contains("Relevance", StringComparison.Ordinal));
        Assert.DoesNotContain(typeof(GenerationControl).GetProperties(), p => p.PropertyType == typeof(GenerationRelevance));
    }

    [Fact]
    public void The_relevance_representation_is_marked_not_for_player_projection()
    {
        foreach (var type in new[] { typeof(GenerationRelevance), typeof(RelevanceLevel), typeof(RelevanceDeclaration) })
        {
            Assert.NotNull(type.GetCustomAttribute<NotForPlayerProjectionAttribute>());
        }
    }
}
