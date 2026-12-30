using System.Text.Json.Nodes;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Packaging;
using StadensFall.Content.Validation;
using StadensFall.Core.Archive;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;
using static StadensFall.Content.Tests.FixtureSet;
using static StadensFall.Content.Tests.FixtureValidation;

namespace StadensFall.Content.Tests;

/// <summary>
/// Task 2.28 (OD-09, contracts 3.12): the minimal protected scenario-rule model of the Case_Evaluator, through real packages under <c>tests/fixtures/content/evaluation-valid</c>. The positive
/// fixture is the package as it stands on disk. Each negative test changes one thing in a copy of it and expects the (proposed) diagnostic of that check. The reader then turns the valid
/// package into <see cref="ScenarioRules"/> that the evaluator uses, so the content really is data and the engine holds no case logic.
/// </summary>
public sealed class EvaluationContentTests
{
    private const string World = "case/definitions/world.json";
    private const string Rules = "case/protected/evaluation.json";
    private const string Evaluation = "test:evaluation/main";

    private static FixtureSet Fixture() => FixtureSet.Load("evaluation-valid");

    private static List<string> CodesOf(FixtureSet set) => Errors(Validate(set)).Select(e => e.Code).ToList();

    private static FixtureSet EditEvaluation(FixtureSet set, Action<JsonObject> edit) => set.EditDefinition(Rules, Evaluation, edit);

    private static Diagnostic Only(FixtureSet set, string code)
    {
        var errors = Errors(Validate(set));
        var found = errors.Where(e => e.Code == code).ToList();
        Assert.True(found.Count == 1, $"Expected exactly one {code}. Errors: {string.Join(" | ", errors)}");
        return found[0];
    }

    // ---- the positive fixture and the reader ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_fixture_on_disk_and_its_in_memory_copy_validate_without_errors_and_the_new_kinds_are_present()
    {
        var onDisk = Validator().ValidateContentRoot(new DirectoryPackageSource(TestSupport.FixtureDirectory("evaluation-valid")));
        Assert.Empty(Errors(onDisk));
        var package = Assert.Single(onDisk.Candidates);
        var kinds = package.Definitions.Select(d => d.Kind).Distinct().Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["case_evaluation", "evidence_item", "mystery", "object", "origin_dependency", "person", "proposition", "record"], kinds);
        Assert.Empty(Errors(Validate(Fixture())));
        Assert.DoesNotContain(Validate(Fixture()).Diagnostics, d => d.Code.StartsWith("SFC-SCEN-03", StringComparison.Ordinal));
    }

    private static ScenarioRules ReadFixtureRules()
    {
        var result = Validate(Fixture());
        var package = Assert.Single(result.UsablePackages);
        var rules = ScenarioRulesReader.TryRead(package, id => package.Definitions.FirstOrDefault(d => d.Id.Value == id) is { } found && EntityKindNames.TryParse(found.Kind, out var kind) ? kind : null);
        return Assert.IsType<ScenarioRules>(rules);
    }

    private static AuthoredId A(string text) => AuthoredId.Parse(text).Value;

    private static EntityId Person(string local) => EntityId.Authored(EntityKind.Person, A("test:person/" + local));

    private static AcquiredRecord Record(long n, EntityKind kind, string source, string? area = null, AcquisitionMethod method = AcquisitionMethod.Photograph) =>
        new(
            new RecordId(EntityIdentity.From(new GeneratedId(CareerId.Parse("0123456789abcdef0123456789abcdef").Value, n))),
            method,
            EntityId.Authored(kind, A("test:" + (kind == EntityKind.Object ? "object" : "record") + "/" + source)),
            EntityId.Authored(EntityKind.Building, A("test:building/station")),
            new WorldInstant(1_000),
            new Reference<PersonKind>(Person("anna")),
            new RecordPayload("text", area is null ? null : new CaptureAreaId(A("test:area/" + area))));

    private static AcquiredRecord Archive(long n, string entry) =>
        new(
            new RecordId(EntityIdentity.From(new GeneratedId(CareerId.Parse("0123456789abcdef0123456789abcdef").Value, n))),
            AcquisitionMethod.Copy,
            null,
            EntityId.Authored(EntityKind.Building, A("test:building/station")),
            new WorldInstant(1_000),
            new Reference<PersonKind>(Person("anna")),
            new RecordPayload("arkivtext"),
            null,
            ArchiveEntryId.Authored(A("test:archive/" + entry)));

    private static EvaluationOutcome Evaluate(ScenarioRules rules, EntityId suspect, params AcquiredRecord[] records) =>
        new CaseEvaluator().Evaluate(new Submission([suspect], [.. records.Select(r => r.Id)]), records, rules);

    [Fact]
    public void The_reader_builds_scenario_rules_from_the_content_and_the_evaluator_applies_exactly_what_the_content_says()
    {
        var rules = ReadFixtureRules();
        Assert.Equal(Person("anna"), rules.Suspect);
        Assert.Equal(["route-a", "route-b"], rules.Combinations.Select(c => c.Id).ToArray());
        Assert.Equal(["means-only"], rules.Supplementation.Select(c => c.Id).ToArray());

        var knife = Record(1, EntityKind.Object, "knife");
        var page1 = Record(2, EntityKind.Record, "guest-register", "page-1");
        var page2 = Record(3, EntityKind.Record, "guest-register", "page-2");
        var interview = Record(4, EntityKind.Record, "interview-1");
        var summary = Archive(5, "summary-1");
        var alibi = Record(6, EntityKind.Record, "alibi-letter");

        // route-a: strong means and some support of the opportunity.
        Assert.Equal(OutcomeKind.Successful, Evaluate(rules, Person("anna"), knife, page1).Kind);

        // The contradiction weakens route-a only (an authored restriction of that combination).
        Assert.Equal(OutcomeKind.SupplementationRequested, Evaluate(rules, Person("anna"), knife, page2, alibi).Kind);

        // route-b needs two independent supports. An archive summary that depends on an interview is not independent of it, and two pages of one register are not either.
        Assert.Equal(OutcomeKind.Rejected, Evaluate(rules, Person("anna"), interview, summary).Kind);
        Assert.Equal(OutcomeKind.Rejected, Evaluate(rules, Person("anna"), Record(7, EntityKind.Record, "guest-register")).Kind);
        Assert.Equal(OutcomeKind.Successful, Evaluate(rules, Person("anna"), page2, interview).Kind);

        // The correct suspect is data: another suspect never succeeds on the same material.
        Assert.Equal(OutcomeKind.Rejected, Evaluate(rules, Person("bertil"), page1, interview).Kind);
        Assert.Equal(OutcomeKind.SupplementationRequested, Evaluate(rules, Person("bertil"), knife).Kind);
        Assert.Equal(Evaluate(rules, Person("bertil"), knife).Feedback, Evaluate(rules, Person("anna"), knife).Feedback);

        // The authored note appears only when its pattern is met by the submission.
        Assert.Empty(Evaluate(rules, Person("anna"), knife, page1).Feedback.Notes);
        var note = Assert.Single(Evaluate(rules, Person("anna"), knife, alibi).Feedback.Notes);
        Assert.Equal("En av handlingarna i underlaget talar emot slutsatsen.", note.Text.InlineText);
    }

    [Fact]
    public void Changing_the_content_changes_the_evaluation_without_changing_the_engine()
    {
        // The same persons and items, another correct suspect: the engine holds no case logic.
        var set = EditEvaluation(Fixture(), e => e["suspect"] = "test:person/bertil");
        var result = Validate(set);
        Assert.Empty(Errors(result));
        var package = Assert.Single(result.UsablePackages);
        var rules = ScenarioRulesReader.TryRead(package, id => package.Definitions.First(d => d.Id.Value == id) is { } found && EntityKindNames.TryParse(found.Kind, out var kind) ? kind : null)!;
        var knife = Record(1, EntityKind.Object, "knife");
        var page1 = Record(2, EntityKind.Record, "guest-register", "page-1");
        Assert.Equal(OutcomeKind.Successful, Evaluate(rules, Person("bertil"), knife, page1).Kind);
        Assert.Equal(OutcomeKind.SupplementationRequested, Evaluate(rules, Person("anna"), knife, page1).Kind);
    }

    [Fact]
    public void The_reader_gives_no_rules_for_a_package_without_exactly_one_case_evaluation_or_with_an_unknown_source()
    {
        var package = Assert.Single(Validate(Fixture()).UsablePackages);
        Assert.NotNull(ScenarioRulesReader.TryRead(package, _ => EntityKind.Record));
        Assert.Null(ScenarioRulesReader.TryRead(package, _ => null));

        // A mystery package without a case evaluation (the scenario fixture) gives no rules.
        var plain = Validate(FixtureSet.Load("scenario-valid")).UsablePackages.Single(p => p.Manifest.PackageType == StadensFall.Content.Manifest.PackageType.Mystery);
        Assert.Null(ScenarioRulesReader.TryRead(plain, _ => EntityKind.Record));
    }

    [Fact]
    public void The_schema_bound_on_requirements_per_combination_equals_the_core_bound()
    {
        var schema = File.ReadAllText(Path.Combine(TestSupport.RepositoryRoot(), "schemas", "content", "v1", "kind-case_evaluation.schema.json"));
        var parsed = (ContentJsonObject)ContentJsonReader.Read(System.Text.Encoding.UTF8.GetBytes(schema)).Root!;
        foreach (var name in new[] { "combination", "supplementation_combination" })
        {
            var max = (ContentJsonNumber)parsed.GetObject("$defs")!.GetObject(name)!.GetObject("properties")!.GetObject("requires")!.Get("maxItems")!;
            Assert.Equal(ScenarioRules.MaxRequirementsPerCombination, max.AsInt64());
        }
    }

    // ---- placement and scope (checks 2) ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void An_evidence_item_or_evaluation_outside_a_protected_entry_point_is_SFC_SCEN_006()
    {
        var item = """
            { "id": "test:item/misplaced", "kind": "evidence_item", "origin": { "source": "test:object/knife" },
              "relations": [ { "proposition": "test:prop/anna-had-means", "polarity": "supports", "strength": "indication" } ] }
            """;
        var set = Fixture().AddDefinition(World, item);
        var error = Only(set, DiagnosticCodes.ScenProtectedPlacement);
        Assert.Equal("test:item/misplaced", error.Subject.EntityId);
        Assert.Equal("definitions/world.json", error.Subject.File);
    }

    [Fact]
    public void A_second_evaluation_for_one_mystery_is_SFC_SCEN_030()
    {
        var second = """
            { "id": "test:evaluation/second", "kind": "case_evaluation", "mystery": "test:mystery/evaluation", "suspect": "test:person/anna",
              "combinations": [ { "id": "route", "requires": [ { "id": "r", "proposition": "test:prop/anna-had-means", "min_strength": "strong" } ] } ] }
            """;
        var error = Only(Fixture().AddDefinition(Rules, second), DiagnosticCodes.ScenEvaluationScope);
        Assert.Equal("test:evaluation/second", error.Subject.EntityId);
        Assert.Single(error.Related);
    }

    [Fact]
    public void An_evaluation_for_a_mystery_of_another_package_is_SFC_SCEN_030()
    {
        var set = Fixture();
        set.Write(
            "other/manifest.json",
            """
            { "backward_compatible_since": 1, "dependencies": [], "engine": { "min_version": "0.1.0" },
              "entry_points": { "definitions": [ "definitions/" ], "resources": [] },
              "integrity": { "algorithm": "sha256", "files": [], "package_digest": "0000000000000000000000000000000000000000000000000000000000000000" },
              "package_id": "test:pkg/other-case", "package_type": "mystery",
              "public_metadata": { "description": "Annat fall", "title": "Annat fall" },
              "required_capabilities": [], "revision": 1, "schema_version": 1 }
            """);
        set.Write("other/definitions/mystery.json", """{ "definitions": [ { "id": "test:mystery/other", "kind": "mystery", "start": "2032-01-15T08:00:00+01:00", "deadline": "2032-02-15T08:00:00+01:00" } ] }""");
        set.Replace("case/manifest.json", "\"dependencies\": []", "\"dependencies\": [ { \"min_revision\": 1, \"package\": \"test:pkg/other-case\" } ]");
        EditEvaluation(set, e => e["mystery"] = "test:mystery/other");
        Assert.Contains(DiagnosticCodes.ScenEvaluationScope, CodesOf(set));
    }

    // ---- shape (checks 4 and 5) ------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void An_item_that_supports_and_contradicts_one_proposition_or_states_a_polarity_twice_is_SFC_SCEN_031()
    {
        var both = Fixture().EditDefinition(Rules, "test:item/knife", i => i["relations"]!.AsArray().Add(J("""{ "proposition": "test:prop/anna-had-means", "polarity": "contradicts", "strength": "indication" }""")));
        Assert.Contains("both supports and contradicts", Only(both, DiagnosticCodes.ScenEvaluationInvalid).Message, StringComparison.Ordinal);

        var twice = Fixture().EditDefinition(Rules, "test:item/knife", i => i["relations"]!.AsArray().Add(J("""{ "proposition": "test:prop/anna-had-means", "polarity": "supports", "strength": "indication" }""")));
        Assert.Contains("twice", Only(twice, DiagnosticCodes.ScenEvaluationInvalid).Message, StringComparison.Ordinal);

        // supports and qualifies about one proposition is allowed: a qualification preserves a limitation.
        var qualified = Fixture().EditDefinition(Rules, "test:item/knife", i => i["relations"]!.AsArray().Add(J("""{ "proposition": "test:prop/anna-had-means", "polarity": "qualifies", "strength": "indication" }""")));
        Assert.Empty(CodesOf(qualified));
    }

    [Fact]
    public void An_area_on_an_archive_entry_origin_and_a_self_derivation_are_SFC_SCEN_031()
    {
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(Fixture().EditDefinition(Rules, "test:item/interview-summary", i => i["area"] = "test:area/page-1")));
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(Fixture().EditDefinition(Rules, "test:item/interview", i => i["derived_from"] = J("""["test:item/interview"]"""))));
    }

    [Fact]
    public void Two_dependencies_for_one_origin_are_SFC_SCEN_031_and_the_reused_identifiers_are_reported()
    {
        var twoDependencies = Fixture().AddDefinition(
            Rules,
            """{ "id": "test:dependency/second", "kind": "origin_dependency", "origin": { "archive_entry": "test:archive/summary-1" }, "depends_on": { "source": "test:record/alibi-letter" } }""");
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(twoDependencies));

        var reusedCombination = EditEvaluation(Fixture(), e => e["supplementation"]![0]!["id"] = "route-a");
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(reusedCombination));

        var reusedRule = EditEvaluation(Fixture(), e => e["counter_evidence"]!.AsArray().Add(J("""{ "id": "alibi", "trigger": { "proposition_pattern": { "proposition": "test:prop/anna-was-at-hotel", "polarity": "contradicts" } }, "target": { "submission": true }, "effect": "defeat" }""")));
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(reusedRule));
    }

    [Fact]
    public void An_independent_of_that_names_itself_or_another_combinations_requirement_is_SFC_SCEN_031()
    {
        var self = EditEvaluation(Fixture(), e => e["combinations"]![1]!["requires"]![1]!["independent_of"] = J("""["second"]"""));
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(self));
        var foreign = EditEvaluation(Fixture(), e => e["combinations"]![1]!["requires"]![1]!["independent_of"] = J("""["means"]"""));
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(foreign));
    }

    [Fact]
    public void A_counter_evidence_rule_with_an_empty_trigger_a_supporting_trigger_a_mismatched_effect_or_an_unknown_target_is_SFC_SCEN_031()
    {
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(EditEvaluation(Fixture(), e => e["counter_evidence"]![0]!["trigger"] = J("{}"))));
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(EditEvaluation(Fixture(), e => e["counter_evidence"]![0]!["trigger"]!["proposition_pattern"]!["polarity"] = "supports")));
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(EditEvaluation(Fixture(), e => e["counter_evidence"]![0]!["effect"] = "defeat")));
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(EditEvaluation(Fixture(), e => e["counter_evidence"]![0]!["target"] = J("""{ "submission": true }"""))));
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(EditEvaluation(Fixture(), e => e["counter_evidence"]![0]!["target"] = J("""{ "combinations": ["route-z"] }"""))));
        Assert.Contains(DiagnosticCodes.ScenEvaluationInvalid, CodesOf(EditEvaluation(Fixture(), e => e["counter_evidence"]![0]!["target"] = J("""{ "requirement": { "combination": "route-a", "requirement": "nothing" } }"""))));

        // A defeat that targets the submission, and a weaken that targets one requirement, are valid.
        Assert.Empty(CodesOf(EditEvaluation(Fixture(), e =>
        {
            e["counter_evidence"]![0]!["target"] = J("""{ "submission": true }""");
            e["counter_evidence"]![0]!["effect"] = "defeat";
        })));
        Assert.Empty(CodesOf(EditEvaluation(Fixture(), e => e["counter_evidence"]![0]!["target"] = J("""{ "requirement": { "combination": "route-a", "requirement": "means" } }"""))));
    }

    // ---- the closed schema (no numeric member) -----------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_schemas_are_closed_so_a_weight_score_count_threshold_or_percentage_is_an_unknown_member()
    {
        foreach (var member in new[] { "weight", "score", "count", "threshold", "percentage", "distance" })
        {
            var onItem = Fixture().EditDefinition(Rules, "test:item/knife", i => i[member] = 3);
            Assert.NotEmpty(CodesOf(onItem));
            var onRequirement = EditEvaluation(Fixture(), e => e["combinations"]![0]!["requires"]![0]![member] = 3);
            Assert.NotEmpty(CodesOf(onRequirement));
        }

        Assert.NotEmpty(CodesOf(Fixture().EditDefinition(Rules, "test:item/knife", i => i["relations"]![0]!["strength"] = "medium")));
        Assert.NotEmpty(CodesOf(Fixture().EditDefinition(Rules, "test:item/knife", i => i["origin"] = J("""{ "statement": "test:record/interview-1" }"""))));
    }

    // ---- cycles (check 6) --------------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_derivation_cycle_and_a_dependency_cycle_are_SFC_SCEN_032()
    {
        var derivation = Fixture()
            .EditDefinition(Rules, "test:item/interview", i => i["derived_from"] = J("""["test:item/interview-summary"]"""))
            .EditDefinition(Rules, "test:item/interview-summary", i => i["derived_from"] = J("""["test:item/interview"]"""));
        Assert.Equal(2, Errors(Validate(derivation)).Count(e => e.Code == DiagnosticCodes.ScenEvaluationDerivationCycle));

        var dependency = Fixture().AddDefinition(
            Rules,
            """{ "id": "test:dependency/back", "kind": "origin_dependency", "origin": { "source": "test:record/interview-1" }, "depends_on": { "archive_entry": "test:archive/summary-1" } }""");
        Assert.Equal(2, Errors(Validate(dependency)).Count(e => e.Code == DiagnosticCodes.ScenEvaluationDerivationCycle));
    }

    // ---- attainability (check 7), dead rules (check 9), correctness oracle (check 10) ------------------------------------------------------------------

    [Fact]
    public void A_requirement_that_no_authored_item_can_meet_and_an_unattainable_corroboration_are_SFC_SCEN_033()
    {
        var strongOpportunity = EditEvaluation(Fixture(), e => e["combinations"]![0]!["requires"]![1]!["min_strength"] = "strong");
        // page 1 supports the hotel proposition strongly, so this one is attainable.
        Assert.Empty(CodesOf(strongOpportunity));

        var unattainable = EditEvaluation(Fixture(), e => e["combinations"]![0]!["requires"]![0]!["min_strength"] = "strong");
        var withoutKnife = unattainable.EditDefinition(Rules, "test:item/knife", i => i["relations"]![0]!["strength"] = "indication");
        var error = Only(withoutKnife, DiagnosticCodes.ScenEvaluationUnattainable);
        Assert.Contains("'means'", error.Message, StringComparison.Ordinal);

        // Corroboration needs two independent roots. With the interview summary made dependent on the register too, no independent pair exists for route-b.
        var set = Fixture();
        foreach (var id in new[] { "test:item/register-page-1", "test:item/register-page-2", "test:item/interview-summary", "test:item/alibi" })
        {
            set.EditDefinition(Rules, id, i => i["origin"] = J("""{ "source": "test:record/interview-1" }"""));
            if (id != "test:item/alibi")
            {
                set.EditDefinition(Rules, id, i => i.Remove("area"));
            }
        }

        set.EditDefinition(Rules, "test:dependency/summary-of-interview", d => d["origin"] = J("""{ "archive_entry": "test:archive/unused" }"""));
        var pair = Validate(set);
        Assert.Contains(pair.Diagnostics, d => d.Code == DiagnosticCodes.ScenEvaluationUnattainable && d.Message.Contains("route-b", StringComparison.Ordinal));
    }

    [Fact]
    public void A_counter_evidence_rule_that_no_item_can_trigger_is_a_warning_and_not_an_error()
    {
        var set = EditEvaluation(Fixture(), e => e["counter_evidence"]![0]!["trigger"]!["proposition_pattern"]!["proposition"] = "test:prop/anna-had-means");
        var result = Validate(set);
        Assert.Empty(Errors(result));
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ScenEvaluationDeadRule);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
    }

    [Fact]
    public void Supplementation_that_applies_only_to_the_correct_suspect_is_a_correctness_oracle_and_SFC_SCEN_035()
    {
        var oracle = EditEvaluation(Fixture(), e => e["supplementation"]![0]!["suspects"] = J("""["test:person/anna"]"""));
        Assert.Equal("test:evaluation/main", Only(oracle, DiagnosticCodes.ScenEvaluationCorrectnessOracle).Subject.EntityId);

        // Applying to another person, to both, or to any suspect is no oracle.
        Assert.Empty(CodesOf(EditEvaluation(Fixture(), e => e["supplementation"]![0]!["suspects"] = J("""["test:person/bertil"]"""))));
        Assert.Empty(CodesOf(EditEvaluation(Fixture(), e => e["supplementation"]![0]!["suspects"] = J("""["test:person/anna","test:person/bertil"]"""))));
        Assert.Empty(CodesOf(Fixture()));

        // An evaluation without supplementation combinations has nothing that could reveal correctness.
        Assert.Empty(CodesOf(EditEvaluation(Fixture(), e => e.Remove("supplementation"))));
    }

    [Fact]
    public void An_unresolved_reference_is_the_reference_layers_finding_and_causes_no_cascade_of_scenario_rule_errors()
    {
        var set = EditEvaluation(Fixture(), e => e["suspect"] = "test:person/nobody");
        var codes = CodesOf(set);
        Assert.Contains(DiagnosticCodes.RefMissing, codes);
        Assert.DoesNotContain(codes, c => c.StartsWith("SFC-SCEN-03", StringComparison.Ordinal));
    }
}
