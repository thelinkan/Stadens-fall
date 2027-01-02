using StadensFall.Content.Diagnostics;
using Xunit;
using static StadensFall.Content.Tests.FixtureSet;
using static StadensFall.Content.Tests.FixtureValidation;

namespace StadensFall.Content.Tests;

/// <summary>
/// Follow-up A to tasks 3.6 to 3.9, Owner decision 2027-01-01 (contracts 3.13): two accounts of one person that can apply at the same time and contradict each other demonstrably, at least one of
/// them an authored lie, are rejected at validation (<c>SFC-SCEN-038</c>, approved). Task 3.12 made the check condition-aware and extended it to the dependency closure (see
/// <c>DisclosureConditionContentTests</c>).
/// </summary>
public sealed class ContradictoryAccountsTests
{
    private const string Narrative = "case/definitions/narrative.json";
    private const string Alibi = "test:pni/anna-alibi";
    private const string Away = "test:pni/anna-away";

    private static FixtureSet Fixture() => FixtureSet.Load("scenario-valid");

    private static IEnumerable<string> ErrorCodes(FixtureSet set) => Errors(Validate(set)).Select(e => e.Code);

    /// <summary>The fixture alibi without its condition (so it is unconditional), plus a second lie of Anna about another topic that asserts <paramref name="polarity"/> of the same proposition.</summary>
    private static FixtureSet WithSecondLie(string polarity, bool alibiConditional, bool awayConditional)
    {
        var set = Fixture();
        if (!alibiConditional)
        {
            set = set.EditDefinition(Narrative, Alibi, e => e.Remove("condition"));
        }

        var condition = awayConditional ? """, "condition": {"type": "event_occurred", "parameters": {"event": "test:event/interview-held"}}""" : string.Empty;
        return set
            .AddDefinition(Narrative, """{"id": "test:prop/anna-was-away", "kind": "proposition", "visibility": "public"}""")
            .AddDefinition(Narrative, $$"""
                {"id": "{{Away}}", "kind": "narrative_entry", "person": "test:person/anna", "topic": "test:prop/anna-was-away", "mode": "intentionally_contrary_to_belief",
                 "permission": "disclose", "authorship": "explicitly_allowed_by_mystery", "knowledge_exemption": "test:cover/anna-away",
                 "contrary_to": ["test:prop/real-culprit"],
                 "asserts": [{"proposition": "test:prop/anna-was-home", "polarity": "{{polarity}}"}]{{condition}}}
                """)
            .AddDefinition(Narrative, $$"""
                {"id": "test:cover/anna-away", "kind": "cover_story", "entry": "{{Away}}", "covers": [{"proposition": "test:prop/anna-was-home", "polarity": "{{polarity}}"}]}
                """);
    }

    [Fact]
    public void The_approved_fixture_has_no_contradictory_accounts()
    {
        Assert.DoesNotContain(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(Fixture()));
    }

    [Fact]
    public void Two_unconditional_lies_that_assert_the_opposite_of_one_proposition_are_rejected_once()
    {
        var codes = ErrorCodes(WithSecondLie("denies", alibiConditional: false, awayConditional: false)).ToList();

        Assert.Equal([DiagnosticCodes.ScenContradictoryAccounts], codes);
    }

    [Fact]
    public void The_same_two_lies_are_also_rejected_when_a_condition_is_involved_because_both_can_apply_together_task_3_12()
    {
        // Task 3.12 (contracts 3.13): the check is condition-aware. In the closed condition language two satisfiable conditions never exclude each other, so the pair is a demonstrable
        // contradiction unless an explicit change of account separates it (DisclosureConditionContentTests).
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(WithSecondLie("denies", alibiConditional: true, awayConditional: false)));
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(WithSecondLie("denies", alibiConditional: false, awayConditional: true)));
        Assert.Contains(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(WithSecondLie("denies", alibiConditional: true, awayConditional: true)));
    }

    [Fact]
    public void Two_unconditional_lies_that_assert_the_same_thing_do_not_contradict_each_other()
    {
        Assert.DoesNotContain(DiagnosticCodes.ScenContradictoryAccounts, ErrorCodes(WithSecondLie("affirms", alibiConditional: false, awayConditional: false)));
    }

    [Fact]
    public void The_code_is_an_error_of_the_scenario_layer()
    {
        Assert.Equal(DiagnosticSeverity.Error, DiagnosticCodes.DefaultSeverity(DiagnosticCodes.ScenContradictoryAccounts));
        Assert.Equal(DiagnosticLayer.Scen, DiagnosticCodes.LayerOf(DiagnosticCodes.ScenContradictoryAccounts));
    }
}
