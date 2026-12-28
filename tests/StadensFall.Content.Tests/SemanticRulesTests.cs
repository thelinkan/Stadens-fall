using StadensFall.Content.Behaviour;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Manifest;
using StadensFall.Content.Validation.Semantics;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>Contracts 3.7 (identity versus provenance, physical attributes) and 3.8 (permitted narrative information), task 2.9.</summary>
public sealed class SemanticRulesTests
{
    private static readonly DiagnosticLocation Where = new("test:pkg/people", 1, "definitions/people.json", "/definitions/0", "test:person/x");

    // ---- identity versus provenance (3.7) --------------------------------------------------------------------------------------------------------

    private static EntityId AuthoredPerson(string local = "anna") => EntityId.Authored(EntityKind.Person, TestSupport.Id("test:person/" + local));

    private static EntityId GeneratedPerson(long counter = 1) =>
        EntityId.Generated(EntityKind.Person, new GeneratedId(CareerId.Parse("0123456789abcdef0123456789abcdef").Value, counter));

    private static IEnumerable<string> Codes(params PersonIdentityDeclaration[] people) =>
        IdentityProvenanceRules.Check(people).Select(d => d.Code);

    private static PersonIdentityDeclaration Declare(EntityId id, PersonProvenance provenance, bool authoredContent, params string[] generatedAttributes) =>
        new(id, provenance, authoredContent, Where, generatedAttributes);

    [Fact]
    public void Each_of_the_four_identity_categories_is_accepted_in_its_own_form()
    {
        Assert.Empty(Codes(Declare(AuthoredPerson(), PersonProvenance.Authored, authoredContent: true)));
        Assert.Empty(Codes(Declare(AuthoredPerson("reviewed"), PersonProvenance.ReviewedGenerated, authoredContent: true)));
        Assert.Empty(Codes(Declare(GeneratedPerson(), PersonProvenance.RuntimeGenerated, authoredContent: false)));
        Assert.Empty(IdentityProvenanceRules.Check([], [new TemplateId(EntityKind.Person, TestSupport.Id("test:template/shopkeeper"))]));
    }

    [Fact]
    public void A_generated_identity_in_authored_content_is_SFC_REF_006()
    {
        Assert.Contains(DiagnosticCodes.RefGeneratedIdentity, Codes(Declare(GeneratedPerson(), PersonProvenance.RuntimeGenerated, authoredContent: true)));
    }

    [Fact]
    public void An_authored_identity_with_runtime_provenance_is_rejected()
    {
        Assert.Equal([DiagnosticCodes.RefAuthoredIdentityRuntimeProvenance], Codes(Declare(AuthoredPerson(), PersonProvenance.RuntimeGenerated, authoredContent: true)));
    }

    [Theory]
    [InlineData(PersonProvenance.Authored)]
    [InlineData(PersonProvenance.ReviewedGenerated)]
    public void A_generated_identity_with_non_runtime_provenance_is_rejected(PersonProvenance provenance)
    {
        Assert.Equal([DiagnosticCodes.RefGeneratedIdentityWrongProvenance], Codes(Declare(GeneratedPerson(), provenance, authoredContent: false)));
    }

    [Fact]
    public void A_template_identifier_used_as_an_entity_identifier_is_rejected()
    {
        var template = new TemplateId(EntityKind.Person, TestSupport.Id("test:template/shopkeeper"));
        var asEntity = EntityId.Authored(EntityKind.Person, template.Id);
        var findings = IdentityProvenanceRules.Check([Declare(asEntity, PersonProvenance.Authored, authoredContent: true)], [template]);
        Assert.Equal([DiagnosticCodes.RefTemplateUsedAsEntity], findings.Select(d => d.Code));
        Assert.Empty(IdentityProvenanceRules.Check([Declare(AuthoredPerson(), PersonProvenance.Authored, authoredContent: true)], [template]));
    }

    [Fact]
    public void Generated_attributes_possessions_or_residence_on_an_authored_entity_are_not_reported()
    {
        Assert.Empty(Codes(Declare(AuthoredPerson(), PersonProvenance.Authored, authoredContent: true, "ShoeSize", "Garments", "Residence")));
        Assert.Empty(Codes(Declare(AuthoredPerson("reviewed"), PersonProvenance.ReviewedGenerated, authoredContent: true, "Hairstyle")));
    }

    // ---- permitted narrative information (3.8) -----------------------------------------------------------------------------------------------------------

    private static PropositionId Prop(string local) => new(TestSupport.Id("test:prop/" + local));

    private static Reference<PersonKind> Anna { get; } = new(AuthoredPerson());

    private static PniEntry Entry(
        string id,
        AssertionMode mode,
        DisclosurePermission permission = DisclosurePermission.Disclose,
        IEnumerable<Assertion>? asserts = null,
        IEnumerable<PropositionId>? contraryTo = null,
        AuthoredId? exemption = null) =>
        new(new PniEntryId(TestSupport.Id("test:pni/" + id)), Anna, Prop("topic"), mode, permission, PniAuthorship.AuthoredByMystery, asserts ?? [], null, contraryTo, exemption);

    private static Assertion Yes(string p) => new(Prop(p), Polarity.Affirms);

    private static IEnumerable<string> Codes(PniEntry entry) => NarrativeRules.Check(entry, Where).Select(d => d.Code);

    [Fact]
    public void ContraryTo_is_allowed_only_on_an_authored_lie()
    {
        Assert.Empty(Codes(Entry("lie", AssertionMode.IntentionallyContraryToBelief, asserts: [Yes("alibi")], contraryTo: [Prop("was-there")])));
        Assert.Equal([DiagnosticCodes.ScenContraryToWithoutLie], Codes(Entry("belief", AssertionMode.Belief, asserts: [Yes("alibi")], contraryTo: [Prop("was-there")])));
        Assert.Equal([DiagnosticCodes.ScenContraryToWithoutLie], Codes(Entry("report", AssertionMode.Report, asserts: [Yes("alibi")], contraryTo: [Prop("was-there")])));
    }

    [Fact]
    public void Withholding_is_not_lying_and_needs_no_ContraryTo()
    {
        var withheld = Entry("withhold", AssertionMode.Omission, DisclosurePermission.Withhold);
        Assert.False(withheld.IsLie);
        Assert.Empty(Codes(withheld));
        Assert.Equal([DiagnosticCodes.ScenContraryToWithoutLie], Codes(Entry("withhold-with-basis", AssertionMode.Omission, DisclosurePermission.Withhold, contraryTo: [Prop("x")])));
    }

    [Fact]
    public void A_mistaken_belief_that_contradicts_the_world_is_never_classified_as_a_lie_and_raises_no_finding()
    {
        var topic = Prop("door-open");
        var facts = new WorldFacts();
        var applied = facts.Apply(new WorldEvent(
            new EventId(EntityIdentity.From(TestSupport.Id("test:event/closed"))),
            EventProvenance.Authored,
            TimeKnown.Exact(new WorldInstant(0)),
            [new FactChange(topic, Known.Of(false))]));
        Assert.True(applied.IsApplied);

        var beliefs = new BeliefState(Anna);
        beliefs.Add(new BeliefEntry(
            new InformationEntry(new Assertion(topic, Polarity.Affirms), new InformationSource(InformationSourceKind.DirectObservation, Known.Unknown<TimeKnown>())),
            Certainty.Medium));
        var context = new PniCheckContext(new KnowledgeState(Anna), beliefs, [], new StatementLog());

        var mistaken = Entry("mistaken", AssertionMode.Belief, asserts: [new Assertion(topic, Polarity.Affirms)]);
        Assert.False(mistaken.IsLie);
        Assert.Equal(Known.Of(false), facts.Truth(topic));
        Assert.Empty(NarrativeRules.Check(mistaken, context, Where));
    }

    [Fact]
    public void A_KnowledgeExemption_is_not_allowed_on_an_observation_but_is_allowed_on_a_cover_story()
    {
        var cover = TestSupport.Id("test:cover/story");
        Assert.Equal([DiagnosticCodes.ScenExemptionOnObservation], Codes(Entry("obs", AssertionMode.Observation, asserts: [Yes("saw")], exemption: cover)));
        Assert.Empty(Codes(Entry("lie", AssertionMode.IntentionallyContraryToBelief, asserts: [Yes("invented")], contraryTo: [Prop("truth")], exemption: cover)));
    }

    [Fact]
    public void A_KnowledgeExemption_never_grants_knowledge_or_belief()
    {
        var cover = TestSupport.Id("test:cover/story");
        var knowledge = new KnowledgeState(Anna);
        var beliefs = new BeliefState(Anna);
        var context = new PniCheckContext(knowledge, beliefs, [], new StatementLog());
        var lie = Entry("lie", AssertionMode.IntentionallyContraryToBelief, asserts: [Yes("invented")], contraryTo: [Prop("truth")], exemption: cover);

        var findings = NarrativeRules.Check(lie, context, Where);
        Assert.Contains(findings, d => d.Code == DiagnosticCodes.ScenPniInconsistent && d.Message.Contains("LieContraryToUnheldProposition", StringComparison.Ordinal));
        Assert.Empty(knowledge.Entries);
        Assert.Empty(beliefs.Entries);
        Assert.False(knowledge.Holds(Prop("invented")) || beliefs.Holds(Prop("invented")));
    }

    [Fact]
    public void Consistency_findings_of_Core_are_reported_as_scenario_diagnostics()
    {
        var context = new PniCheckContext(new KnowledgeState(Anna), new BeliefState(Anna), [], new StatementLog());
        var findings = NarrativeRules.Check(Entry("belief", AssertionMode.Belief, asserts: [Yes("unknown")]), context, Where);
        var finding = Assert.Single(findings);
        Assert.Equal(DiagnosticCodes.ScenPniInconsistent, finding.Code);
        Assert.Contains("CouldNotKnow", finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_entry_that_carries_ContraryTo_and_KnowledgeExemption_is_marked_not_for_player_projection()
    {
        Assert.NotNull(Attribute.GetCustomAttribute(typeof(PniEntry), typeof(NotForPlayerProjectionAttribute)));
    }

    // ---- physical attributes (3.7) ------------------------------------------------------------------------------------------------------------------------

    private static PersonAttributeVocabulary Vocabulary(string id = "test:catalogue/appearance", params string[] extraEyeColours) => new(
        id,
        ["blå", "brun", "grön", .. extraEyeColours],
        ["blond", "brun", "svart"],
        ["kort", "långt"],
        new IntRange(140, 220),
        new IntRange(40, 200),
        new SteppedDecimalRange(30m, 50m, 0.5m));

    private static SemanticAttributes Attributes(
        Known<string>? eye = null,
        Known<string>? hair = null,
        Known<string>? style = null,
        Known<int>? height = null,
        Known<int>? weight = null,
        Known<decimal>? shoe = null) => new(
        Known.Unknown<CivilDate>(),
        height ?? Known.Of(180),
        weight ?? Known.Of(80),
        eye ?? Known.Of("blå"),
        hair ?? Known.Of("blond"),
        style ?? Known.Of("kort"),
        shoe ?? Known.Of(42.5m));

    private static PersonAttributeRecord Record(SemanticAttributes? attributes, bool markedUnknown = false, PersonProvenance provenance = PersonProvenance.Authored) =>
        new(AuthoredPerson(), provenance, attributes, markedUnknown, Where);

    private static List<Diagnostic> Check(PersonAttributeVocabulary vocabulary, params PersonAttributeRecord[] people) =>
        [.. PersonAttributeRules.Check(people, vocabulary)];

    [Fact]
    public void Allowed_values_are_accepted()
    {
        Assert.Empty(Check(Vocabulary(), Record(Attributes())));
    }

    [Fact]
    public void A_disallowed_value_names_the_attribute_the_value_and_the_vocabulary()
    {
        var finding = Assert.Single(Check(Vocabulary(), Record(Attributes(eye: Known.Of("lila")))));
        Assert.Equal(DiagnosticCodes.ScenAttributeOutsideVocabulary, finding.Code);
        Assert.Contains("EyeColour", finding.Message, StringComparison.Ordinal);
        Assert.Contains("lila", finding.Message, StringComparison.Ordinal);
        Assert.Contains("test:catalogue/appearance", finding.Message, StringComparison.Ordinal);

        Assert.Single(Check(Vocabulary(), Record(Attributes(height: Known.Of(250)))));
        Assert.Single(Check(Vocabulary(), Record(Attributes(weight: Known.Of(10)))));
        Assert.Single(Check(Vocabulary(), Record(Attributes(shoe: Known.Of(41.3m)))), d => d.Message.Contains("ShoeSize", StringComparison.Ordinal));
        Assert.Empty(Check(Vocabulary(), Record(Attributes(shoe: Known.Of(41m)))));
    }

    [Fact]
    public void A_value_inside_an_approximation_is_checked_and_a_described_one_is_not()
    {
        var between = Known.Approximately(Approximation<int>.Between(100, 170));
        Assert.Single(Check(Vocabulary(), Record(Attributes(height: between))));
        Assert.Empty(Check(Vocabulary(), Record(Attributes(height: Known.Approximately(Approximation<int>.Described("tall"))))));
    }

    [Fact]
    public void An_Unknown_or_Absent_value_is_never_out_of_vocabulary()
    {
        var unknown = Attributes(
            Known.Unknown<string>(), Known.Unknown<string>(), Known.Absent<string>(), Known.Unknown<int>(), Known.Absent<int>(), Known.Unknown<decimal>());
        Assert.Empty(Check(Vocabulary(), Record(unknown)));
    }

    [Fact]
    public void A_person_without_attributes_is_reported_unless_explicitly_marked_Unknown()
    {
        Assert.Equal([DiagnosticCodes.ScenPersonWithoutAttributes], Check(Vocabulary(), Record(null)).Select(d => d.Code));
        Assert.Empty(Check(Vocabulary(), Record(null, markedUnknown: true)));
        Assert.Equal([DiagnosticCodes.ScenPersonWithoutAttributes], Check(Vocabulary(), Record(null, provenance: PersonProvenance.ReviewedGenerated)).Select(d => d.Code));
    }

    [Fact]
    public void A_runtime_generated_person_is_left_to_the_generator()
    {
        Assert.Empty(Check(Vocabulary(), Record(null, provenance: PersonProvenance.RuntimeGenerated)));
    }

    [Fact]
    public void Changing_the_vocabulary_content_changes_the_result_without_changing_the_engine()
    {
        var person = Record(Attributes(eye: Known.Of("lila")));
        Assert.Single(Check(Vocabulary(), person));
        Assert.Empty(Check(Vocabulary("test:catalogue/appearance-2", "lila"), person));
    }

    // ---- behaviour capability (2.8 deferral) --------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_behaviour_whose_capability_the_manifest_does_not_list_is_reported()
    {
        var descriptor = new BehaviourTypeDescriptor(BehaviourCategory.Effect, "start_interview", "{}", "investigation.interview");
        var without = new TestPackage("test:pkg/a").Manifest;
        var with = new TestPackage("test:pkg/a").Requires("investigation.interview", 1).Manifest;
        Assert.Equal(DiagnosticCodes.DepBehaviourCapabilityNotDeclared, BehaviourCapabilityRule.Check(without, descriptor, Where)!.Code);
        Assert.Null(BehaviourCapabilityRule.Check(with, descriptor, Where));
        Assert.Null(BehaviourCapabilityRule.Check(without, descriptor with { RequiredCapability = null }, Where));
    }
}
