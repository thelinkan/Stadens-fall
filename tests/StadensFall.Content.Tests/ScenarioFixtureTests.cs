using System.Text.Json.Nodes;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Packaging;
using StadensFall.Content.Validation;
using Xunit;
using static StadensFall.Content.Tests.FixtureSet;
using static StadensFall.Content.Tests.FixtureValidation;

namespace StadensFall.Content.Tests;

/// <summary>
/// The semantic validators of task 2.9 (identity and provenance, physical attributes against a content-defined vocabulary, generation controls, narrative
/// information and cover stories, protected information, typed behaviours and their capabilities) exercised through real content packages under
/// <c>tests/fixtures/content/scenario-valid</c>, loaded by <see cref="ContentValidator"/>. The positive fixture is the package set as it stands on disk.
/// Each negative test changes one thing in a copy of it (structurally, so the test does not depend on the layout of a file) and expects the diagnostic that
/// belongs to it.
/// </summary>
public sealed class ScenarioFixtureTests
{
    private const string People = "town/definitions/people.json";
    private const string Narrative = "case/definitions/narrative.json";
    private const string Truth = "case/protected/truth.json";
    private const string Vocabulary = "appearance/definitions/vocabulary.json";
    private const string Catalogue = "test:catalogue/appearance";
    private const string Anna = "test:person/anna";
    private const string Bertil = "test:person/bertil";
    private const string Cecilia = "test:person/cecilia";
    private const string AnnaAlibi = "test:pni/anna-alibi";
    private const string AnnaCover = "test:cover/anna-alibi";
    private const string BertilSilent = "test:pni/bertil-silent";
    private const string AnnaWasHome = "test:prop/anna-was-home";
    private const string RealCulprit = "test:prop/real-culprit";

    private static FixtureSet Fixture() => FixtureSet.Load("scenario-valid");

    private static FixtureSet Person(FixtureSet set, string id, Action<JsonObject> edit) => set.EditDefinition(People, id, edit);

    private static FixtureSet Entry(FixtureSet set, string id, Action<JsonObject> edit) => set.EditDefinition(Narrative, id, edit);

    private static IEnumerable<string> CodesOf(FixtureSet set) => Errors(Validate(set)).Select(e => e.Code);

    private static Diagnostic Only(FixtureSet set, string code)
    {
        var errors = Errors(Validate(set));
        var found = errors.Where(e => e.Code == code).ToList();
        Assert.True(found.Count == 1, $"Expected exactly one {code}. Errors: {string.Join(" | ", errors)}");
        return found[0];
    }

    // ---- the positive fixture ------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_fixture_on_disk_and_its_in_memory_copy_validate_without_errors_and_cover_all_the_new_kinds()
    {
        var onDisk = Validator().ValidateContentRoot(new DirectoryPackageSource(TestSupport.FixtureDirectory("scenario-valid")));
        Assert.Empty(Errors(onDisk));
        Assert.Equal(3, onDisk.Candidates.Count);
        var kinds = onDisk.Candidates.SelectMany(p => p.Definitions).Select(d => d.Kind).Distinct().Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["attribute_vocabulary", "case_relevance", "cover_story", "information_entry", "mystery", "narrative_entry", "person", "proposition", "template"], kinds);

        var inMemory = Validate(Fixture());
        Assert.Empty(Errors(inMemory));
        Assert.Equal(onDisk.Diagnostics.Select(d => d.Code).Where(c => c != DiagnosticCodes.FileNotCanonical), inMemory.Diagnostics.Select(d => d.Code).Where(c => c != DiagnosticCodes.FileNotCanonical));
    }

    [Fact]
    public void An_authored_person_with_generated_attributes_and_unknown_slots_is_valid_and_reports_nothing_about_identity()
    {
        // bertil: authored identity, reviewed generated provenance, generated height and hairstyle, unknown eye colour and shoe size.
        var result = Validate(Fixture());
        Assert.DoesNotContain(result.Diagnostics, d => d.Subject.EntityId == Bertil && d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is DiagnosticCodes.ScenAttributeOutsideVocabulary or DiagnosticCodes.ScenPersonWithoutAttributes);
    }

    // ---- identity and provenance (contracts 3.7) -----------------------------------------------------------------------------------------------------------

    [Fact]
    public void An_authored_identity_with_runtime_provenance_is_REF_009()
    {
        var error = Only(Person(Fixture(), Bertil, p => p["provenance"] = "runtime_generated"), DiagnosticCodes.RefAuthoredIdentityRuntimeProvenance);
        Assert.Equal(Bertil, error.Subject.EntityId);
    }

    [Fact]
    public void A_generated_identity_in_authored_content_is_REF_006_whatever_the_provenance()
    {
        const string generated = "gen:0123456789abcdef0123456789abcdef:7";
        Assert.Contains(DiagnosticCodes.RefGeneratedIdentity, CodesOf(Person(Fixture(), Cecilia, p => p["id"] = generated)));
        Assert.Contains(DiagnosticCodes.RefGeneratedIdentity, CodesOf(Person(Fixture(), Cecilia, p => { p["id"] = generated; p["provenance"] = "runtime_generated"; })));
    }

    [Fact]
    public void A_template_used_where_an_entity_is_required_is_REF_011_and_not_a_wrong_kind()
    {
        var set = Entry(Fixture(), AnnaAlibi, e => e["person"] = "test:template/shopkeeper");
        var error = Only(set, DiagnosticCodes.RefTemplateUsedAsEntity);
        Assert.EndsWith("/person", error.Subject.Pointer, StringComparison.Ordinal);
        Assert.DoesNotContain(CodesOf(set), c => c == DiagnosticCodes.RefWrongKind);
    }

    // ---- physical attributes and the content-defined vocabulary (contracts 3.7) -----------------------------------------------------------------------

    [Fact]
    public void A_person_without_attributes_that_is_not_marked_unknown_is_SCEN_010()
    {
        var error = Only(Person(Fixture(), Cecilia, p => p.Remove("attributes_unknown")), DiagnosticCodes.ScenPersonWithoutAttributes);
        Assert.Equal(Cecilia, error.Subject.EntityId);
    }

    [Fact]
    public void A_known_value_outside_the_vocabulary_names_attribute_value_and_vocabulary_and_an_unknown_value_never_does()
    {
        var eye = Only(Person(Fixture(), Anna, p => p["attributes"]!["eye_colour"] = J("""{"known":"violett"}""")), DiagnosticCodes.ScenAttributeOutsideVocabulary);
        Assert.Contains("EyeColour", eye.Message, StringComparison.Ordinal);
        Assert.Contains("violett", eye.Message, StringComparison.Ordinal);
        Assert.Contains(Catalogue, eye.Message, StringComparison.Ordinal);

        var height = Only(Person(Fixture(), Bertil, p => p["attributes"]!["height_cm"] = J("""{"known":250}""")), DiagnosticCodes.ScenAttributeOutsideVocabulary);
        Assert.Contains("HeightCm", height.Message, StringComparison.Ordinal);

        // A shoe size that is not on the step of the vocabulary, and the end of an approximation, are checked too.
        var shoe = Only(Person(Fixture(), Anna, p => p["attributes"]!["shoe_size"] = J("""{"around":41.3}""")), DiagnosticCodes.ScenAttributeOutsideVocabulary);
        Assert.Contains("ShoeSize", shoe.Message, StringComparison.Ordinal);
        var between = Only(Person(Fixture(), Bertil, p => p["attributes"]!["height_cm"] = J("""{"between":[150,300]}""")), DiagnosticCodes.ScenAttributeOutsideVocabulary);
        Assert.Contains("300", between.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Changing_the_vocabulary_content_changes_the_result_without_changing_the_engine()
    {
        // The same persons, one word removed from the catalogue: anna's eye colour is no longer allowed.
        var set = Fixture().EditDefinition(Vocabulary, Catalogue, v => v["eye_colours"] = J("""["brun","grön"]"""));
        var error = Only(set, DiagnosticCodes.ScenAttributeOutsideVocabulary);
        Assert.Equal(Anna, error.Subject.EntityId);
    }

    [Fact]
    public void A_person_with_attributes_needs_a_vocabulary_reference_and_the_missing_one_is_REF_001_once()
    {
        var error = Only(Person(Fixture(), Bertil, p => p.Remove("vocabulary")), DiagnosticCodes.RefMissing);
        Assert.Equal(Bertil, error.Subject.EntityId);
        Assert.EndsWith("/vocabulary", error.Subject.Pointer, StringComparison.Ordinal);
    }

    [Fact]
    public void Attributes_together_with_the_statement_that_they_are_unknown_is_SCEN_012()
    {
        var set = Person(Fixture(), Cecilia, p =>
        {
            p["vocabulary"] = Catalogue;
            p["attributes"] = J("""
                { "birth": {"unknown":true}, "height_cm": {"unknown":true}, "weight_kg": {"unknown":true}, "eye_colour": {"unknown":true},
                  "hair_colour": {"unknown":true}, "hairstyle": {"unknown":true}, "shoe_size": {"unknown":true} }
                """);
        });
        Only(set, DiagnosticCodes.ScenAttributesAndUnknown);
    }

    [Fact]
    public void An_invalid_vocabulary_is_SCEN_013()
    {
        Only(Fixture().EditDefinition(Vocabulary, Catalogue, v => v["height_cm"] = J("""{"min":210,"max":140}""")), DiagnosticCodes.ScenVocabularyInvalid);
        Only(Fixture().EditDefinition(Vocabulary, Catalogue, v => v["shoe_size"] = J("""{"min":30,"max":50,"step":0}""")), DiagnosticCodes.ScenVocabularyInvalid);
    }

    // ---- generation controls (R23, contracts 3.9) ------------------------------------------------------------------------------------------------------------

    private static JsonObject Generation(JsonObject person) => person["generation"]!.AsObject();

    [Fact]
    public void A_case_relevant_person_needs_an_explicit_control_for_every_slot_and_a_background_person_does_not()
    {
        var error = Only(Person(Fixture(), Anna, p => Generation(p).Remove("weight_kg")), DiagnosticCodes.ScenControlRequired);
        Assert.Contains("weight_kg", error.Message, StringComparison.Ordinal);
        Assert.Equal(Anna, error.Subject.EntityId);

        // bertil is a background person with uncontrolled slots in the positive fixture and is accepted.
        Assert.DoesNotContain(Validate(Fixture()).Diagnostics, d => d.Code == DiagnosticCodes.ScenControlRequired);

        // Relevance is a statement and is never inferred: a protected person needs the controls too.
        Assert.Contains(DiagnosticCodes.ScenControlRequired, CodesOf(Person(Fixture(), Bertil, p => p["relevance"] = "protected")));
    }

    [Fact]
    public void A_fixed_control_needs_a_value_but_an_explicit_absence_counts_as_one()
    {
        var error = Only(Person(Fixture(), Anna, p => Generation(p)["height_cm"] = J("""{"mode":"fixed"}""")), DiagnosticCodes.ScenFixedWithoutValue);
        Assert.Contains("height_cm", error.Message, StringComparison.Ordinal);

        // hairstyle is an explicit absence: Fixed preserves it.
        Assert.Empty(Errors(Validate(Person(Fixture(), Anna, p => Generation(p)["hairstyle"] = J("""{"mode":"fixed"}""")))));
    }

    [Fact]
    public void A_constrained_control_needs_a_valid_constraint_inside_the_vocabulary()
    {
        Only(Person(Fixture(), Anna, p => Generation(p)["height_cm"] = J("""{"mode":"constrained","constraint":{"min":190,"max":170}}""")), DiagnosticCodes.ScenInvalidConstraint);
        Only(Person(Fixture(), Anna, p => Generation(p)["height_cm"] = J("""{"mode":"constrained","constraint":{"min":100,"max":170}}""")), DiagnosticCodes.ScenInvalidConstraint);
        // 'allowed' on a numeric property, and an allowed word that the vocabulary does not have.
        Assert.Contains(DiagnosticCodes.ScenInvalidConstraint, CodesOf(Person(Fixture(), Anna, p => Generation(p)["height_cm"] = J("""{"mode":"constrained","constraint":{"allowed":["x"]}}"""))));
        var text = Only(Person(Fixture(), Anna, p => Generation(p)["hair_colour"] = J("""{"mode":"constrained","constraint":{"allowed":["blond","rosa"]}}""")), DiagnosticCodes.ScenInvalidConstraint);
        Assert.Contains("rosa", text.Message, StringComparison.Ordinal);
        // A valid text constraint on an unknown value is fine.
        Assert.Empty(Errors(Validate(Person(Fixture(), Anna, p => Generation(p)["hair_colour"] = J("""{"mode":"constrained","constraint":{"allowed":["blond","grå"]}}""")))));
    }

    [Fact]
    public void A_fixed_fact_that_conflicts_with_a_permission_names_the_value_and_the_control_R23_5()
    {
        // generated + an authored value
        var conflict = Only(Person(Fixture(), Anna, p => p["attributes"]!["weight_kg"] = J("""{"known":70}""")), DiagnosticCodes.ScenFixedFactConflictsWithPermission);
        Assert.Contains("weight_kg", conflict.Message, StringComparison.Ordinal);
        Assert.Contains(conflict.Related, r => r.Role == "generation_control" && r.Location.Pointer!.EndsWith("/generation/weight_kg", StringComparison.Ordinal));

        // generated + an explicit absence
        Only(Person(Fixture(), Anna, p => p["attributes"]!["weight_kg"] = J("""{"absent":true}""")), DiagnosticCodes.ScenFixedFactConflictsWithPermission);

        // a value outside the constraint that permits generation
        Only(Person(Fixture(), Anna, p => p["attributes"]!["height_cm"] = J("""{"known":200}""")), DiagnosticCodes.ScenFixedFactConflictsWithPermission);

        // attributes stated unknown together with controls for them
        Only(Person(Fixture(), Cecilia, p => p["generation"] = J("""{"hairstyle":{"mode":"generated"}}""")), DiagnosticCodes.ScenFixedFactConflictsWithPermission);
    }

    [Fact]
    public void Excluded_and_intentionally_unknown_never_carry_a_generated_value()
    {
        // bertil's hairstyle was generated (attribute-level provenance) and is then declared Excluded.
        Only(Person(Fixture(), Bertil, p => p["generation"] = J("""{"hairstyle":{"mode":"excluded"}}""")), DiagnosticCodes.ScenGeneratedValueForbidden);
        // anna's hair colour is IntentionallyUnknown and is also listed as generated.
        Assert.Contains(DiagnosticCodes.ScenGeneratedValueForbidden, CodesOf(Person(Fixture(), Anna, p => p["generated_attributes"] = J("""["hair_colour"]"""))));
        // An authored value on an Excluded property is allowed: authored content is not generation.
        Assert.Empty(Errors(Validate(Person(Fixture(), Anna, p => { p["attributes"]!["hairstyle"] = J("""{"known":"kort"}"""); }))));
    }

    [Fact]
    public void Intentionally_unknown_requires_Known_Unknown_and_not_a_value_or_an_explicit_absence()
    {
        Only(Person(Fixture(), Anna, p => p["attributes"]!["hair_colour"] = J("""{"known":"brun"}""")), DiagnosticCodes.ScenIntentionallyUnknownHasValue);
        Only(Person(Fixture(), Anna, p => p["attributes"]!["hair_colour"] = J("""{"absent":true}""")), DiagnosticCodes.ScenIntentionallyUnknownHasValue);
    }

    [Fact]
    public void Malformed_controls_are_schema_violations_and_the_four_cases_stay_distinct()
    {
        // Two modes in one control, a constraint on a fixed control and an unknown mode are not shaped like any of the five meanings.
        Assert.Contains(DiagnosticCodes.SchemaViolation, CodesOf(Person(Fixture(), Anna, p => Generation(p)["birth"] = J("""{"mode":"fixed","constraint":{"from":"1970-01-01"}}"""))));
        Assert.Contains(DiagnosticCodes.SchemaViolation, CodesOf(Person(Fixture(), Anna, p => Generation(p)["birth"] = J("""{"mode":"invented"}"""))));
        Assert.Contains(DiagnosticCodes.SchemaViolation, CodesOf(Person(Fixture(), Anna, p => Generation(p)["birth"] = J("""{"mode":"constrained"}"""))));
        // Unknown and absent are two different tagged forms and a slot holds exactly one.
        Assert.Contains(DiagnosticCodes.SchemaViolation, CodesOf(Person(Fixture(), Anna, p => p["attributes"]!["weight_kg"] = J("""{"unknown":true,"absent":true}"""))));
        // A missing slot is neither a permission nor an unknown: the attribute set has to name every slot.
        Assert.Contains(DiagnosticCodes.SchemaViolation, CodesOf(Person(Fixture(), Anna, p => p["attributes"]!.AsObject().Remove("weight_kg"))));
    }

    // ---- narrative information (contracts 3.8) ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void ContraryTo_belongs_to_an_authored_lie_only()
    {
        // A mistaken belief is a belief entry. With a ContraryTo it is reported, and it is never turned into a lie.
        var error = Only(Entry(Fixture(), AnnaAlibi, e => e["mode"] = "belief"), DiagnosticCodes.ScenContraryToWithoutLie);
        Assert.Equal(AnnaAlibi, error.Subject.EntityId);
        // Withholding needs and may have no ContraryTo.
        Assert.DoesNotContain(Validate(Fixture()).Diagnostics, d => d.Subject.EntityId == BertilSilent && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void An_exemption_on_an_observation_is_SCEN_002()
    {
        Only(Entry(Fixture(), AnnaAlibi, e => { e["mode"] = "observation"; e.Remove("contrary_to"); }), DiagnosticCodes.ScenExemptionOnObservation);
    }

    [Fact]
    public void An_exemption_must_cover_every_assertion_of_its_one_entry()
    {
        var set = Fixture()
            .AddDefinition(Narrative, """{"id":"test:prop/anna-left-late","kind":"proposition","visibility":"public"}""");
        set = Entry(set, AnnaAlibi, e => e["asserts"]!.AsArray().Add(J("""{"proposition":"test:prop/anna-left-late","polarity":"denies"}""")));
        var error = Only(set, DiagnosticCodes.ScenExemptionNotCoveringAssertions);
        Assert.Contains("anna-left-late", error.Message, StringComparison.Ordinal);
        Assert.Contains(error.Related, r => r.Role == "cover_story");
    }

    [Fact]
    public void A_cover_story_is_scoped_to_the_assertions_and_the_entry_that_use_it()
    {
        // The other polarity is a different assertion: the cover story does not cover the listed one and covers one that the entry does not list.
        var polarity = Entry(Fixture(), AnnaAlibi, e => e["asserts"] = J("""[{"proposition":"test:prop/anna-was-home","polarity":"denies"}]"""));
        var codes = CodesOf(polarity).ToList();
        Assert.Contains(DiagnosticCodes.ScenCoverStoryScope, codes);
        Assert.Contains(DiagnosticCodes.ScenExemptionNotCoveringAssertions, codes);

        // A cover story that belongs to another entry cannot be borrowed.
        var other = Fixture().EditDefinition(Narrative, AnnaCover, c => c["entry"] = BertilSilent);
        Assert.Contains(DiagnosticCodes.ScenCoverStoryScope, CodesOf(other));
    }

    [Fact]
    public void An_exemption_never_bypasses_protected_information()
    {
        var protectedAssertion = """[{"proposition":"test:prop/real-culprit","polarity":"denies"}]""";
        var set = Entry(Fixture(), AnnaAlibi, e => { e["asserts"] = J(protectedAssertion); e.Remove("contrary_to"); });
        set = set.EditDefinition(Narrative, AnnaCover, c => c["covers"] = J(protectedAssertion));
        var error = Only(set, DiagnosticCodes.ScenExemptionBypassesProtected);
        Assert.Contains("real-culprit", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Protected_and_public_propositions_are_kept_on_separate_access_paths_D14()
    {
        // A protected proposition in the public definitions, and a public one in the protected entry point.
        var inPublic = Fixture().EditDefinition(Narrative, AnnaWasHome, p => p["visibility"] = "protected");
        Assert.Contains(DiagnosticCodes.ScenProtectedPlacement, CodesOf(inPublic));
        var inProtected = Fixture().EditDefinition(Truth, RealCulprit, p => p["visibility"] = "public");
        Assert.Contains(DiagnosticCodes.ScenProtectedPlacement, CodesOf(inProtected));
    }

    // ---- references: REF-001 once, schema codes for the rest (Owner decision 5) -------------------------------------------------------------------------------

    [Fact]
    public void A_missing_required_reference_is_REF_001_only_and_not_also_a_schema_violation()
    {
        var errors = Errors(Validate(Entry(Fixture(), AnnaAlibi, e => e.Remove("person"))));
        var missing = Assert.Single(errors, e => e.Code == DiagnosticCodes.RefMissing);
        Assert.EndsWith("/person", missing.Subject.Pointer, StringComparison.Ordinal);
        Assert.Equal(AnnaAlibi, missing.Subject.EntityId);
        Assert.DoesNotContain(errors, e => e.Code == DiagnosticCodes.SchemaViolation);

        // A required member that is not a reference stays an ordinary schema violation.
        var schema = Errors(Validate(Entry(Fixture(), AnnaAlibi, e => e.Remove("permission"))));
        Assert.Contains(schema, e => e.Code == DiagnosticCodes.SchemaViolation && e.Subject.Pointer!.EndsWith("/permission", StringComparison.Ordinal));
        Assert.DoesNotContain(schema, e => e.Code == DiagnosticCodes.RefMissing);
    }

    [Fact]
    public void An_unresolved_reference_is_REF_001_and_a_wrong_kind_is_REF_002_without_a_second_scenario_error()
    {
        var unresolved = Errors(Validate(Entry(Fixture(), AnnaAlibi, e => e["knowledge_exemption"] = "test:cover/missing")));
        Assert.Single(unresolved, e => e.Code == DiagnosticCodes.RefMissing);
        Assert.DoesNotContain(unresolved, e => e.Layer == DiagnosticLayer.Scen);

        var wrong = Errors(Validate(Entry(Fixture(), AnnaAlibi, e => e["knowledge_exemption"] = AnnaWasHome)));
        Assert.Single(wrong, e => e.Code == DiagnosticCodes.RefWrongKind);
        Assert.DoesNotContain(wrong, e => e.Layer == DiagnosticLayer.Scen);
    }

    // ---- typed behaviours and capabilities --------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_condition_of_the_closed_language_needs_no_declared_capability_and_the_behaviour_capability_rule_is_tested_as_a_pure_rule()
    {
        // Task 3.12: the disclosure condition is engine-defined (contracts 3.13), not a registry behaviour, so it needs no capability in the manifest. The capability rule of a typed behaviour
        // (SFC-DEP-010) stays a pure rule with its own tests (SemanticRulesTests, BehaviourRegistryTests): no content kind uses a registry behaviour at present.
        var set = Fixture().EditManifest("case", m => m with { RequiredCapabilities = [] });
        Assert.DoesNotContain(Errors(Validate(set)), e => e.Code == DiagnosticCodes.DepBehaviourCapabilityNotDeclared);
        Assert.Empty(Errors(Validate(set)));
    }

    [Fact]
    public void A_required_capability_that_the_engine_does_not_provide_still_rejects_the_package()
    {
        var errors = Errors(Validate(Fixture(), engineHasCapability: false));
        var error = Assert.Single(errors, e => e.Code == DiagnosticCodes.DepUnsupportedCapability);
        Assert.Contains(InterviewCapability, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_typed_condition_or_parameters_that_do_not_fit_are_diagnostics_and_content_cannot_define_code()
    {
        // Task 3.12: the condition language is closed in the schema itself (contracts 3.13), so a type that the engine does not define is refused by the schema layer.
        var unknownType = Errors(Validate(Entry(Fixture(), AnnaAlibi, e => e["condition"]!["type"] = "run_script")));
        Assert.Contains(unknownType, e => e.Code == DiagnosticCodes.SchemaViolation);
        var badParameters = Errors(Validate(Entry(Fixture(), AnnaAlibi, e => e["condition"]!["parameters"] = J("""{"code":"x"}"""))));
        Assert.Contains(badParameters, e => e.Code == DiagnosticCodes.SchemaViolation);
    }
}
