using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using Xunit;
using static StadensFall.Content.Tests.FixtureSet;
using static StadensFall.Content.Tests.FixtureValidation;

namespace StadensFall.Content.Tests;

/// <summary>
/// Task 3.12, Owner decision 2027-01-01 (contracts 3.13): the closed typed disclosure condition of a narrative entry in content. The schema accepts exactly the six forms within the limits (every other
/// shape is a schema violation), the reader turns them into the Core language and fails closed, <c>SFC-SCEN-039</c> and <c>SFC-SCEN-040</c> (approved) reject what the schema cannot,
/// <c>SFC-SCEN-041</c> (PROPOSED) validates the explicit <c>replaces</c>, and <c>SFC-SCEN-038</c> is condition-aware, reaches the dependency closure and is separated only by an explicit <c>replaces</c>.
/// The fixture condition of <c>scenario-valid</c> was migrated from the test-only <c>interview_held</c> to <c>event_occurred</c> (reported).
/// </summary>
public sealed class DisclosureConditionContentTests
{
    private const string Narrative = "case/definitions/narrative.json";
    private const string TownFile = "town/definitions/people.json";
    private const string Alibi = "test:pni/anna-alibi";
    private const string Admits = "test:pni/anna-admits";

    private static FixtureSet Fixture() => FixtureSet.Load("scenario-valid")
        .AddDefinition(Narrative, """{"id": "test:record/besoksbok", "kind": "record"}""")
        .AddDefinition(Narrative, """{"id": "test:object/nyckel", "kind": "object"}""");

    private static List<string> ErrorCodes(FixtureSet set) => [.. Errors(Validate(set)).Select(e => e.Code)];

    private static FixtureSet Conditioned(string conditionJson, string id = Alibi) =>
        Fixture().EditDefinition(Narrative, id, e => e["condition"] = J(conditionJson));

    private const string EventLeaf = """{"type": "event_occurred", "parameters": {"event": "test:event/forhor"}}""";
    private const string BookPage1 = """{"type": "presented_evidence", "parameters": {"origin": {"source": "test:record/besoksbok"}, "area": "test:area/sida-1"}}""";
    private const string KeyLeaf = """{"type": "presented_evidence", "parameters": {"origin": {"source": "test:object/nyckel"}}}""";

    /// <summary>A sincere entry of Anna about the same topic that asserts what the alibi is contrary to, so the two contradict each other when both apply. <paramref name="replaces"/> names the entry it replaces.</summary>
    private static FixtureSet WithAdmission(string? conditionJson, string id = Admits, string? replaces = null, string mode = "observation") => Fixture()
        .AddDefinition(Narrative, $$"""
            {"id": "{{id}}", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-was-home", "mode": "{{mode}}", "permission": "disclose",
             "authorship": "authored_by_mystery", "asserts": [{"proposition": "test:prop/real-culprit", "polarity": "affirms"}]{{(conditionJson is null ? string.Empty : ", \"condition\": " + conditionJson)}}{{(replaces is null ? string.Empty : ", \"replaces\": \"" + replaces + "\"")}}}
            """);

    private static string Prior(string entry) => """{"type": "prior_statement", "parameters": {"entry": "@"}}""".Replace("@", entry, StringComparison.Ordinal);

    private static string Shown(string entry) => """{"type": "presented_statement", "parameters": {"entry": "@"}}""".Replace("@", entry, StringComparison.Ordinal);

    private static string Event(string name) => """{"type": "event_occurred", "parameters": {"event": "@"}}""".Replace("@", name, StringComparison.Ordinal);

    private static string All(params string[] operands) => """{"type": "all", "parameters": {"operands": [@]}}""".Replace("@", string.Join(", ", operands), StringComparison.Ordinal);

    private static string Any(params string[] operands) => """{"type": "any", "parameters": {"operands": [@]}}""".Replace("@", string.Join(", ", operands), StringComparison.Ordinal);

    // ==== the schema ============================================================================================================================

    [Fact]
    public void The_fixture_condition_is_an_event_condition_and_the_fixture_is_valid()
    {
        Assert.Empty(ErrorCodes(Fixture()));
        Assert.Contains("\"event_occurred\"", FixtureSet.Load("scenario-valid").Text(Narrative), StringComparison.Ordinal);
        Assert.DoesNotContain("interview_held", FixtureSet.Load("scenario-valid").Text(Narrative), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("presented_evidence with a source and an area", BookPage1)]
    [InlineData("presented_evidence with a whole capture", KeyLeaf)]
    [InlineData("presented_evidence with an archive entry", """{"type": "presented_evidence", "parameters": {"origin": {"archive_entry": "test:archive/forhor-gunnel"}}}""")]
    [InlineData("event_occurred", EventLeaf)]
    public void Each_leaf_form_of_the_language_is_accepted(string form, string condition)
    {
        Assert.Empty(ErrorCodes(Conditioned(condition)));
        Assert.True(form.Length > 0);
    }

    [Fact]
    public void Explicit_conjunctions_and_alternatives_up_to_three_levels_are_accepted()
    {
        Assert.Empty(ErrorCodes(Conditioned(All(BookPage1, KeyLeaf))));
        Assert.Empty(ErrorCodes(Conditioned(Any(BookPage1, EventLeaf))));
        Assert.Empty(ErrorCodes(Conditioned(All(Any(BookPage1, KeyLeaf), EventLeaf))));
        Assert.Empty(ErrorCodes(Conditioned(All(Any(BookPage1, KeyLeaf), Any(EventLeaf, KeyLeaf)))));
    }

    [Theory]
    [InlineData("""{"type": "count_at_least", "parameters": {"n": 2}}""")]
    [InlineData("""{"type": "event_occurred", "parameters": {"event": "test:event/forhor", "count": 2}}""")]
    [InlineData("""{"type": "presented_evidence", "parameters": {"origin": {"source": "test:record/besoksbok"}, "min_strength": "strong"}}""")]
    [InlineData("""{"type": "presented_evidence", "parameters": {"origin": {"source": "test:record/besoksbok"}, "text": "sida 1"}}""")]
    [InlineData("""{"type": "presented_evidence", "parameters": {"origin": {"source": "test:record/besoksbok", "archive_entry": "test:archive/x"}}}""")]
    [InlineData("""{"type": "presented_evidence", "parameters": {"origin": {}}}""")]
    [InlineData("""{"type": "event_occurred", "parameters": {"event": "x = 1"}}""")]
    [InlineData("""{"type": "all", "parameters": {"operands": [{"type": "event_occurred", "parameters": {"event": "test:event/forhor"}}]}}""")]
    [InlineData("""{"type": "not", "parameters": {"operand": {"type": "event_occurred", "parameters": {"event": "test:event/forhor"}}}}""")]
    [InlineData("""{"type": "event_occurred", "parameters": {"event": "test:event/forhor"}, "cooperation": 3}""")]
    [InlineData("""{"type": "run_script", "parameters": {"code": "x"}}""")]
    [InlineData("""{"type": "presented_statement", "parameters": {"entry": "test:pni/anna-alibi", "count": 2}}""")]
    [InlineData("""{"type": "presented_statement", "parameters": {}}""")]
    [InlineData("""{"type": "presented_statement", "parameters": {"entry": "a free text quotation"}}""")]
    [InlineData("""{"type": "presented_statement", "parameters": {"entry": "test:pni/anna-alibi", "text": "du sa det"}}""")]
    [InlineData("""{"type": "presented_statement", "parameters": {"statement": "test:pni/anna-alibi"}}""")]
    [InlineData("""{"type": "presented_statement"}""")]
    [InlineData("""{"type": "prior_statement", "parameters": {}}""")]
    [InlineData("""{"type": "prior_statement", "parameters": {"entry": 3}}""")]
    [InlineData("""{"type": "presented_evidence", "parameters": {"origin": {"source": "test:record/besoksbok"}, "area": "not an id"}}""")]
    [InlineData("""{"type": "presented_evidence", "parameters": {"area": "test:area/sida-1"}}""")]
    [InlineData("""{"type": "presented_evidence", "parameters": {"origin": "test:record/besoksbok"}}""")]
    [InlineData("""{"type": "event_occurred", "parameters": {}}""")]
    [InlineData("""{"type": "event_occurred", "parameters": {"event": 3}}""")]
    [InlineData("""{"type": "all", "parameters": {"operands": []}}""")]
    [InlineData("""{"type": "all", "parameters": {"operands": "x"}}""")]
    [InlineData("""{"type": "all", "parameters": {"operands": [{"type": "event_occurred", "parameters": {"event": "test:event/a"}}, {"type": "run_script", "parameters": {}}]}}""")]
    [InlineData("""{"type": "any", "parameters": {"operands": [{"type": "event_occurred", "parameters": {"event": "test:event/a"}}, {"type": "event_occurred", "parameters": {"event": "test:event/b"}}], "threshold": 1}}""")]
    [InlineData("""{"type": "any", "parameters": {"operands": [{"type": "event_occurred", "parameters": {"event": "test:event/a"}}, {"type": "event_occurred", "parameters": {"event": "test:event/b"}}], "at_least": 1}}""")]
    [InlineData("""{"type": "all"}""")]
    [InlineData("""{"parameters": {"event": "test:event/forhor"}}""")]
    [InlineData("""{"type": "neither", "parameters": {"operands": []}}""")]
    [InlineData("""{"type": "event_occurred", "parameters": {"event": "test:event/forhor"}, "expression": "true"}""")]
    [InlineData("""[]""")]
    [InlineData("""true""")]
    [InlineData("""3""")]
    [InlineData("""null""")]
    [InlineData("""{"type": "presented_evidence", "parameters": {"origin": {"source": "test:record/besoksbok"}, "score": 0.5}}""")]
    [InlineData("""{"type": "presented_evidence", "parameters": {"origin": {"source": "test:record/besoksbok"}, "cooperation": "high"}}""")]
    public void A_form_outside_the_closed_language_is_a_schema_violation(string condition)
    {
        // Every shape outside the closed grammar is refused by the schema layer (a shape, a type or an identifier error), and is never silently read.
        Assert.Contains(ErrorCodes(Conditioned(condition)), code => code.StartsWith("SFC-SCHEMA-", StringComparison.Ordinal));
    }

    [Fact]
    public void More_than_three_levels_and_more_than_eight_operands_are_schema_violations()
    {
        var deep = All(All(All(All(EventLeaf, KeyLeaf), KeyLeaf), KeyLeaf), KeyLeaf);
        Assert.Contains(DiagnosticCodes.SchemaViolation, ErrorCodes(Conditioned(deep)));
        var nine = Any([.. Enumerable.Range(0, 9).Select(i => Event("test:event/e" + i))]);
        Assert.Contains(DiagnosticCodes.SchemaViolation, ErrorCodes(Conditioned(nine)));
    }

    [Fact]
    public void An_evidence_source_that_does_not_exist_or_is_not_evidence_is_a_reference_error()
    {
        var missing = ErrorCodes(Conditioned("""{"type": "presented_evidence", "parameters": {"origin": {"source": "test:record/finns-inte"}}}"""));
        Assert.Contains(DiagnosticCodes.RefMissing, missing);
        var wrongKind = ErrorCodes(Conditioned("""{"type": "presented_evidence", "parameters": {"origin": {"source": "test:person/anna"}}}"""));
        Assert.Contains(DiagnosticCodes.RefWrongKind, wrongKind);
        Assert.Contains(DiagnosticCodes.RefMissing, ErrorCodes(Conditioned(Prior("test:pni/finns-inte"))));
    }

    // ==== the reader ============================================================================================================================

    private static ContentJsonObject Body(string json) => (ContentJsonObject)ContentJsonReader.Read(System.Text.Encoding.UTF8.GetBytes($$"""{"condition": {{json}}}""")).Root!;

    private static EntityKind? Kind(string id) => id.Contains("record", StringComparison.Ordinal) ? EntityKind.Record : id.Contains("object", StringComparison.Ordinal) ? EntityKind.Object : null;

    [Fact]
    public void The_reader_builds_the_core_language_and_reads_nothing_into_an_absent_condition()
    {
        Assert.Null(DialogueContentReader.ReadCondition((ContentJsonObject)ContentJsonReader.Read("""{"id": "x"}"""u8.ToArray()).Root!, Kind));

        var page = Assert.IsType<DisclosureCondition.PresentedEvidence>(DialogueContentReader.ReadCondition(Body(BookPage1), Kind));
        Assert.Equal(EntityId.Authored(EntityKind.Record, AuthoredId.Parse("test:record/besoksbok").Value), Assert.IsType<EvidenceOrigin.Source>(page.Origin).Id);
        Assert.Equal("test:area/sida-1", page.Area!.ToString());

        var whole = Assert.IsType<DisclosureCondition.PresentedEvidence>(DialogueContentReader.ReadCondition(Body(KeyLeaf), Kind));
        Assert.Null(whole.Area);

        var combined = Assert.IsType<DisclosureCondition.AllOf>(DialogueContentReader.ReadCondition(Body(All(BookPage1, Any(EventLeaf, Prior(Alibi)))), Kind));
        Assert.Equal(2, combined.Operands.Length);
        Assert.IsType<DisclosureCondition.AnyOf>(combined.Operands[1]);
        Assert.Empty(combined.Problems());
        Assert.Equal(Alibi, Assert.Single(combined.MentionedPriors()).ToString());

        var shown = Assert.IsType<DisclosureCondition.PresentedStatement>(DialogueContentReader.ReadCondition(Body(Shown(Alibi)), Kind));
        Assert.Equal(Alibi, shown.Entry.ToString());
    }

    [Fact]
    public void The_reader_reads_the_one_entry_that_an_entry_replaces_and_nothing_into_an_absent_or_unreadable_member()
    {
        ContentJsonObject Entry(string json) => (ContentJsonObject)ContentJsonReader.Read(System.Text.Encoding.UTF8.GetBytes(json)).Root!;

        Assert.Equal(Alibi, DialogueContentReader.ReadReplaces(Entry($$"""{"id": "x", "replaces": "{{Alibi}}"}"""))!.ToString());
        Assert.Null(DialogueContentReader.ReadReplaces(Entry("""{"id": "x"}""")));
        Assert.Null(DialogueContentReader.ReadReplaces(Entry("""{"id": "x", "replaces": "not an id"}""")));
        Assert.Null(DialogueContentReader.ReadReplaces(Entry("""{"id": "x", "replaces": 3}""")));
    }

    [Theory]
    [InlineData("""{"type": "run_script", "parameters": {}}""")]
    [InlineData("""{"type": "presented_evidence", "parameters": {"origin": {"source": "test:person/anna"}}}""")]
    [InlineData("""{"type": "event_occurred", "parameters": {"event": "not an id"}}""")]
    [InlineData("""{"type": "all"}""")]
    [InlineData("""{"type": "all", "parameters": {"operands": [{"type": "all", "parameters": {"operands": [{"type": "all", "parameters": {"operands": [{"type": "all", "parameters": {"operands": []}}]}}]}}]}}""")]
    public void A_condition_that_does_not_read_is_unevaluable_and_never_unconditional(string condition)
    {
        var read = DialogueContentReader.ReadCondition(Body(condition), Kind);

        Assert.NotNull(read);
        Assert.Contains("unevaluable(", read!.Canonical(), StringComparison.Ordinal);
    }

    // ==== SFC-SCEN-039 and SFC-SCEN-040 (approved), SFC-SCEN-041 (proposed) ======================================================================

    [Fact]
    public void The_new_codes_are_errors_of_the_scenario_layer()
    {
        foreach (var code in new[] { DiagnosticCodes.ScenConditionInvalid, DiagnosticCodes.ScenPriorStatementInvalid, DiagnosticCodes.ScenReplacementInvalid })
        {
            Assert.Equal(DiagnosticSeverity.Error, DiagnosticCodes.DefaultSeverity(code));
            Assert.Equal(DiagnosticLayer.Scen, DiagnosticCodes.LayerOf(code));
        }

        Assert.Equal("SFC-SCEN-039", DiagnosticCodes.ScenConditionInvalid);
        Assert.Equal("SFC-SCEN-040", DiagnosticCodes.ScenPriorStatementInvalid);
        Assert.Equal("SFC-SCEN-041", DiagnosticCodes.ScenReplacementInvalid);
    }



    [Fact]
    public void A_condition_with_more_than_sixteen_nodes_or_a_repeated_operand_is_SCEN_039()
    {
        Func<string, string> group = name => Any([.. Enumerable.Range(0, 6).Select(i => Event("test:event/" + name + i))]);
        var large = All(group("a"), group("b"), group("c"));
        Assert.Equal([DiagnosticCodes.ScenConditionInvalid], ErrorCodes(Conditioned(large)));

        Assert.Equal([DiagnosticCodes.ScenConditionInvalid], ErrorCodes(Conditioned(All(EventLeaf, EventLeaf))));
        Assert.Empty(ErrorCodes(Conditioned(All(EventLeaf, KeyLeaf))));
    }

    [Fact]
    public void A_prior_statement_of_the_entry_itself_of_a_withholding_of_another_person_or_in_a_cycle_is_SCEN_040()
    {
        // itself
        Assert.Equal([DiagnosticCodes.ScenPriorStatementInvalid], ErrorCodes(Conditioned(Prior(Alibi))));

        // another person (Bertil's withholding exists in the fixture)
        var other = ErrorCodes(WithAdmission(All(KeyLeaf, Prior("test:pni/bertil-silent"))));
        Assert.Contains(DiagnosticCodes.ScenPriorStatementInvalid, other);

        // a withholding of the same person: nothing is ever said from it
        var withheld = Fixture().AddDefinition(Narrative, """
            {"id": "test:pni/anna-silent", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-was-home", "mode": "omission", "permission": "withhold", "authorship": "authored_by_mystery"}
            """);
        Assert.Contains(DiagnosticCodes.ScenPriorStatementInvalid, ErrorCodes(withheld.AddDefinition(Narrative, """
            {"id": "test:pni/anna-after-silence", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-was-home", "mode": "observation", "permission": "disclose", "authorship": "authored_by_mystery",
             "asserts": [{"proposition": "test:prop/real-culprit", "polarity": "affirms"}],
             "condition": {"type": "prior_statement", "parameters": {"entry": "test:pni/anna-silent"}}}
            """)));

        // two accounts that each follow the other
        var cycle = WithAdmission(Prior("test:pni/anna-admits-2"))
            .AddDefinition(Narrative, """
                {"id": "test:pni/anna-admits-2", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-was-home", "mode": "observation", "permission": "disclose", "authorship": "authored_by_mystery",
                 "asserts": [{"proposition": "test:prop/real-culprit", "polarity": "affirms"}],
                 "condition": {"type": "prior_statement", "parameters": {"entry": "test:pni/anna-admits"}}}
                """);
        Assert.Contains(DiagnosticCodes.ScenPriorStatementInvalid, ErrorCodes(cycle));
    }

    // ==== SFC-SCEN-038: condition-aware, with an authorised change, across the closure ===========================================================

    [Fact]
    public void A_lie_and_a_contradicting_account_that_can_apply_together_are_rejected_whatever_their_conditions()
    {
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(WithAdmission(null)));
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(WithAdmission(BookPage1)));
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(WithAdmission(All(BookPage1, KeyLeaf))));
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(WithAdmission(Any(EventLeaf, KeyLeaf))));
    }

    [Fact]
    public void An_explicit_replaces_with_a_condition_of_its_own_separates_the_two_and_a_prior_statement_is_optional()
    {
        // The decisive evidence alone permits the changed account: the earlier account need never have been spoken.
        Assert.Empty(ErrorCodes(WithAdmission(BookPage1, replaces: Alibi)));
        Assert.Empty(ErrorCodes(WithAdmission(All(Any(BookPage1, KeyLeaf), EventLeaf), replaces: Alibi)));
        Assert.Empty(ErrorCodes(WithAdmission(Any(BookPage1, KeyLeaf), replaces: Alibi)));

        // A prior statement may still be part of the condition (optional), and so may a presented statement of the replaced account.
        Assert.Empty(ErrorCodes(WithAdmission(All(BookPage1, Prior(Alibi)), replaces: Alibi)));
        Assert.Empty(ErrorCodes(WithAdmission(All(BookPage1, Shown(Alibi)), replaces: Alibi)));
        Assert.Empty(ErrorCodes(WithAdmission(Shown(Alibi), replaces: Alibi)));
    }

    [Fact]
    public void A_prior_statement_is_no_longer_the_separation_only_an_explicit_replaces_is()
    {
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(WithAdmission(All(BookPage1, Prior(Alibi)))));
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(WithAdmission(All(BookPage1, Shown(Alibi)))));
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(WithAdmission(Any(BookPage1, Prior(Alibi)))));

        // A replacement of some OTHER entry does not separate the two either.
        var other = WithAdmission(BookPage1, replaces: "test:pni/anna-other")
            .AddDefinition(Narrative, """
                {"id": "test:pni/anna-other", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-was-home", "mode": "observation", "permission": "disclose", "authorship": "authored_by_mystery",
                 "asserts": [{"proposition": "test:prop/real-culprit", "polarity": "affirms"}], "condition": {"type": "event_occurred", "parameters": {"event": "test:event/senare"}}}
                """);
        var codes = ErrorCodes(other);
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, codes);
        Assert.DoesNotContain(DiagnosticCodes.ScenReplacementInvalid, codes);
    }

    // ==== SFC-SCEN-041: replaces ================================================================================================================

    private static FixtureSet WithOtherEntries() => Fixture()
        .AddDefinition(Narrative, """{"id": "test:prop/anna-other-topic", "kind": "proposition", "visibility": "public"}""")
        .AddDefinition(Narrative, """
            {"id": "test:pni/anna-silent", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-was-home", "mode": "omission", "permission": "withhold", "authorship": "authored_by_mystery"}
            """)
        .AddDefinition(Narrative, """
            {"id": "test:pni/anna-silent-elsewhere", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-other-topic", "mode": "omission", "permission": "withhold", "authorship": "authored_by_mystery"}
            """);

    private static FixtureSet Admission(FixtureSet set, string id, string? conditionJson, string? replaces, string mode = "observation", string permission = "disclose") => set
        .AddDefinition(Narrative, $$"""
            {"id": "{{id}}", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-was-home", "mode": "{{mode}}", "permission": "{{permission}}",
             "authorship": "authored_by_mystery"{{(permission == "withhold" ? string.Empty : ", \"asserts\": [{\"proposition\": \"test:prop/real-culprit\", \"polarity\": \"affirms\"}]")}}{{(conditionJson is null ? string.Empty : ", \"condition\": " + conditionJson)}}{{(replaces is null ? string.Empty : ", \"replaces\": \"" + replaces + "\"")}}}
            """);

    [Fact]
    public void An_entry_that_replaces_the_withholding_it_names_in_the_same_topic_is_accepted()
    {
        var codes = ErrorCodes(Admission(WithOtherEntries(), "test:pni/anna-lifts", BookPage1, "test:pni/anna-silent"));

        Assert.DoesNotContain(DiagnosticCodes.ScenReplacementInvalid, codes);
        Assert.DoesNotContain(DiagnosticCodes.SchemaViolation, codes);
    }

    [Fact]
    public void A_replaces_that_names_the_entry_itself_another_person_another_topic_or_nothing_that_asserts_is_SCEN_041()
    {
        Func<FixtureSet, List<string>> codes = set => ErrorCodes(set);

        // itself
        Assert.Contains(DiagnosticCodes.ScenReplacementInvalid, codes(Fixture().EditDefinition(Narrative, Alibi, e => e["replaces"] = J("\"" + Alibi + "\""))));
        // another person
        Assert.Contains(DiagnosticCodes.ScenReplacementInvalid, codes(WithAdmission(BookPage1, replaces: "test:pni/bertil-silent")));
        // another topic of the same person
        Assert.Contains(DiagnosticCodes.ScenReplacementInvalid, codes(Admission(WithOtherEntries(), "test:pni/anna-lifts", BookPage1, "test:pni/anna-silent-elsewhere")));
        // an entry that asserts nothing cannot change an account or lift a withholding
        Assert.Contains(DiagnosticCodes.ScenReplacementInvalid, codes(Admission(WithOtherEntries(), "test:pni/anna-still-silent", BookPage1, "test:pni/anna-silent", "omission", "withhold")));
        // no condition of its own: an unconditional replacement would take effect at once (a proposed rule and an Owner question)
        Assert.Contains(DiagnosticCodes.ScenReplacementInvalid, codes(WithAdmission(null, replaces: Alibi)));
    }

    [Fact]
    public void Replacements_that_form_a_cycle_are_SCEN_041_at_each_entry_of_the_cycle()
    {
        var cycle = Admission(Admission(WithOtherEntries(), "test:pni/anna-a", BookPage1, "test:pni/anna-b"), "test:pni/anna-b", KeyLeaf, "test:pni/anna-a");

        var at = Errors(Validate(cycle)).Where(e => e.Code == DiagnosticCodes.ScenReplacementInvalid).Select(e => e.Subject.EntityId).Order().ToList();

        Assert.Equal(["test:pni/anna-a", "test:pni/anna-b"], at);
    }

    [Fact]
    public void A_replaces_that_does_not_resolve_or_names_the_wrong_kind_is_a_reference_error_and_a_replaces_of_another_shape_a_schema_violation()
    {
        Assert.Contains(DiagnosticCodes.RefMissing, ErrorCodes(WithAdmission(BookPage1, replaces: "test:pni/finns-inte")));
        Assert.Contains(DiagnosticCodes.RefWrongKind, ErrorCodes(WithAdmission(BookPage1, replaces: "test:person/anna")));
        foreach (var bad in new[] { "[\"" + Alibi + "\"]", "3", "true", "{}", "\"a free text\"", "\"\"" })
        {
            Assert.Contains(ErrorCodes(Fixture().EditDefinition(Narrative, Alibi, e => e["replaces"] = J(bad))), code => code.StartsWith("SFC-SCHEMA-", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Two_replacements_of_one_entry_with_contradicting_content_that_can_apply_together_are_a_conflict_reported_once_at_the_higher_identifier()
    {
        var competing = Admission(Admission(WithOtherEntries(), "test:pni/anna-r1", BookPage1, Alibi), "test:pni/anna-r2", KeyLeaf, Alibi, mode: "belief");

        var conflicts = Errors(Validate(competing)).Where(e => e.Code == DiagnosticCodes.ScenContradictoryAccounts).ToList();

        Assert.Equal("test:pni/anna-r2", Assert.Single(conflicts).Subject.EntityId);
        Assert.Contains("both replace", conflicts[0].Message, StringComparison.Ordinal);

        // Replacements of the same entry that do not contradict each other, or of different entries, are not competing.
        Assert.DoesNotContain(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(Admission(Admission(WithOtherEntries(), "test:pni/anna-r1", BookPage1, Alibi), "test:pni/anna-r2", KeyLeaf, Alibi)));
    }

    [Fact]
    public void A_presented_statement_follows_the_same_rules_as_a_prior_statement_for_the_entry_it_names()
    {
        // accepted: a presented statement of the replaced account, as part of the condition of the replacement
        Assert.Empty(ErrorCodes(WithAdmission(Shown(Alibi), replaces: Alibi)));

        // itself, another person and an account that nothing can ever say are SFC-SCEN-040
        Assert.Contains(DiagnosticCodes.ScenPriorStatementInvalid, ErrorCodes(Conditioned(Shown(Alibi))));
        Assert.Contains(DiagnosticCodes.ScenPriorStatementInvalid, ErrorCodes(WithAdmission(All(KeyLeaf, Shown("test:pni/bertil-silent")), replaces: Alibi)));
        Assert.Contains(DiagnosticCodes.ScenPriorStatementInvalid, ErrorCodes(Admission(WithOtherEntries(), "test:pni/anna-after-silence", Shown("test:pni/anna-silent"), null)));
        Assert.Contains(DiagnosticCodes.RefMissing, ErrorCodes(Conditioned(Shown("test:pni/finns-inte"))));
        Assert.Contains(DiagnosticCodes.RefWrongKind, ErrorCodes(Conditioned(Shown("test:person/anna"))));
    }

    [Fact]
    public void An_account_that_can_never_apply_is_not_a_conflict_because_only_what_is_demonstrable_is_rejected()
    {
        var cycle = WithAdmission(Prior("test:pni/anna-admits-2"))
            .AddDefinition(Narrative, """
                {"id": "test:pni/anna-admits-2", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-was-home", "mode": "observation", "permission": "disclose", "authorship": "authored_by_mystery",
                 "asserts": [{"proposition": "test:prop/real-culprit", "polarity": "affirms"}],
                 "condition": {"type": "prior_statement", "parameters": {"entry": "test:pni/anna-admits"}}}
                """);

        // The two admissions can never be said (SFC-SCEN-040 says so), so the lie does not conflict with them.
        var codes = ErrorCodes(cycle);
        Assert.DoesNotContain(DiagnosticCodes.ScenContradictoryAccounts, codes);
        Assert.Contains(DiagnosticCodes.ScenPriorStatementInvalid, codes);
    }

    [Fact]
    public void The_result_reports_each_pair_once_at_the_higher_identifier_whatever_the_order_of_the_definitions()
    {
        var first = Errors(Validate(WithAdmission(null, "test:pni/aaa-admits"))).Where(e => e.Code == DiagnosticCodes.ScenContradictoryAccounts).ToList();
        var second = Errors(Validate(WithAdmission(null, "test:pni/zzz-admits"))).Where(e => e.Code == DiagnosticCodes.ScenContradictoryAccounts).ToList();

        // Alibi = "test:pni/anna-alibi": "aaa-admits" sorts before it, "zzz-admits" after it. The pair is reported at the higher identifier.
        Assert.Equal(Alibi, Assert.Single(first).Subject.EntityId);
        Assert.Equal("test:pni/zzz-admits", Assert.Single(second).Subject.EntityId);
    }

    private static FixtureSet TownLieAgainstCaseBelief(string? caseCondition, string? replaces = null) => Fixture()
        .AddDefinition(TownFile, """{"id": "test:prop/anna-at-work", "kind": "proposition", "visibility": "public"}""")
        .AddDefinition(TownFile, """{"id": "test:prop/anna-was-elsewhere", "kind": "proposition", "visibility": "public"}""")
        .AddDefinition(TownFile, """
            {"id": "test:info/anna-knows-elsewhere", "kind": "information_entry", "person": "test:person/anna", "proposition": "test:prop/anna-was-elsewhere", "polarity": "affirms", "source": "direct_observation", "state": "knowledge"}
            """)
        .AddDefinition(TownFile, """
            {"id": "test:pni/town-lie", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-at-work", "mode": "intentionally_contrary_to_belief", "permission": "disclose",
             "authorship": "authored_by_mystery", "knowledge_exemption": "test:cover/town-lie", "contrary_to": ["test:prop/anna-was-elsewhere"],
             "asserts": [{"proposition": "test:prop/anna-at-work", "polarity": "affirms"}]}
            """)
        .AddDefinition(TownFile, """{"id": "test:cover/town-lie", "kind": "cover_story", "entry": "test:pni/town-lie", "covers": [{"proposition": "test:prop/anna-at-work", "polarity": "affirms"}]}""")
        .AddDefinition(Narrative, """
            {"id": "test:info/anna-believes-not-at-work", "kind": "information_entry", "person": "test:person/anna", "proposition": "test:prop/anna-at-work", "polarity": "denies", "source": "communication", "state": "belief"}
            """)
        .AddDefinition(Narrative, $$"""
            {"id": "test:pni/case-belief", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-at-work", "mode": "belief", "permission": "disclose",
             "authorship": "authored_by_mystery", "asserts": [{"proposition": "test:prop/anna-at-work", "polarity": "denies"}]{{(caseCondition is null ? string.Empty : ", \"condition\": " + caseCondition)}}{{(replaces is null ? string.Empty : ", \"replaces\": \"" + replaces + "\"")}}}
            """);

    [Fact]
    public void A_contradiction_with_an_account_of_a_dependency_is_found_at_the_entry_of_the_dependent_package()
    {
        var conflict = Errors(Validate(TownLieAgainstCaseBelief(null))).Where(e => e.Code == DiagnosticCodes.ScenContradictoryAccounts).ToList();

        var at = Assert.Single(conflict);
        Assert.Equal("test:pni/case-belief", at.Subject.EntityId);
        Assert.Equal("test:pkg/case-fixture", at.Subject.PackageId);
        Assert.Contains(conflict[0].Related, r => r.Location.EntityId == "test:pni/town-lie");
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(TownLieAgainstCaseBelief(EventLeaf)));
    }

    [Fact]
    public void A_change_of_account_that_follows_an_account_of_a_dependency_is_accepted()
    {
        var codes = ErrorCodes(TownLieAgainstCaseBelief(EventLeaf, replaces: "test:pni/town-lie"));

        Assert.DoesNotContain(DiagnosticCodes.ScenContradictoryAccounts, codes);
        Assert.DoesNotContain(DiagnosticCodes.ScenPriorStatementInvalid, codes);
        Assert.DoesNotContain(DiagnosticCodes.ScenReplacementInvalid, codes);
        Assert.DoesNotContain(DiagnosticCodes.SchemaViolation, codes);

        // Without the explicit replaces the prior statement does not separate them.
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(TownLieAgainstCaseBelief(All(EventLeaf, Prior("test:pni/town-lie")))));
    }
}
