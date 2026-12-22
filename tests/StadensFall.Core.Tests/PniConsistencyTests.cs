using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

public class PniConsistencyTests
{
    private static readonly Reference<PersonKind> Anna = Info.Person("anna");
    private static readonly PropositionId Hotel = Info.Prop("anna-at-hotel");
    private static readonly PropositionId Home = Info.Prop("anna-at-home");
    private static readonly PropositionId Murder = Info.Prop("saw-the-murder");
    private static readonly AuthoredId Exemption = Info.Authored("test:constraint/cover-story");

    private sealed class Held
    {
        public KnowledgeState Knowledge { get; } = new(Anna);

        public BeliefState Beliefs { get; } = new(Anna);

        public List<Observation> Observations { get; } = [];

        public StatementLog Log { get; } = new();

        public List<EventId> Occurred { get; } = [];

        public PniCheckContext Context() => new(Knowledge, Beliefs, Observations, Log, Occurred);

        public Held Knows(Assertion a, InformationSourceKind kind = InformationSourceKind.DirectObservation)
        {
            Knowledge.Grant(Info.Entry(a, kind), Info.Assigned());
            return this;
        }

        public Held Believes(Assertion a, InformationSourceKind kind = InformationSourceKind.Communication)
        {
            Beliefs.Add(new BeliefEntry(Info.Entry(a, kind), Certainty.Medium));
            return this;
        }
    }

    private static PniEntry Entry(
        AssertionMode mode,
        IEnumerable<Assertion> asserts,
        DisclosurePermission permission = DisclosurePermission.Disclose,
        IEnumerable<PropositionId>? contraryTo = null,
        AuthoredId? exemption = null,
        EventId? change = null) =>
        new(
            new PniEntryId(Info.Authored("test:pni/e1")),
            Anna,
            Hotel,
            mode,
            permission,
            PniAuthorship.AuthoredByMystery,
            asserts,
            contraryTo: contraryTo,
            knowledgeExemption: exemption,
            authorisedChange: change);

    private static PniViolationKind[] Kinds(PniEntry entry, Held held) =>
        [.. PniConsistency.Check(entry, held.Context()).Select(v => v.Kind)];

    // ---- Accept ----

    [Fact]
    public void A_belief_matching_what_the_person_believes_is_accepted()
    {
        var held = new Held().Believes(Info.Yes(Hotel));
        Assert.Empty(Kinds(Entry(AssertionMode.Belief, [Info.Yes(Hotel)]), held));
    }

    [Fact]
    public void An_observation_the_person_made_is_accepted_and_a_report_of_known_information_is_accepted()
    {
        var held = new Held().Knows(Info.Yes(Murder), InformationSourceKind.Communication);
        held.Observations.Add(new Observation(Info.Obs("o1"), Anna.Target, [Info.Yes(Hotel)], Info.KnownTime(5), Certainty.Medium));
        Assert.Empty(Kinds(Entry(AssertionMode.Observation, [Info.Yes(Hotel)]), held));
        Assert.Empty(Kinds(Entry(AssertionMode.Report, [Info.Yes(Murder)]), held));
    }

    [Fact]
    public void A_direct_denial_of_a_held_belief_is_an_accepted_lie()
    {
        var held = new Held().Knows(Info.Yes(Hotel));
        Assert.Empty(Kinds(Entry(AssertionMode.IntentionallyContraryToBelief, [Info.No(Hotel)], contraryTo: [Hotel]), held));
    }

    [Fact]
    public void A_cover_story_is_accepted_with_a_declared_basis_and_an_authored_exemption()
    {
        var held = new Held().Knows(Info.Yes(Hotel));
        var entry = Entry(AssertionMode.IntentionallyContraryToBelief, [Info.Yes(Home), Info.No(Hotel)], contraryTo: [Hotel], exemption: Exemption);
        Assert.Empty(Kinds(entry, held));
    }

    [Fact]
    public void An_omission_that_withholds_is_accepted()
    {
        Assert.Empty(Kinds(Entry(AssertionMode.Omission, [], DisclosurePermission.Withhold), new Held()));
    }

    // ---- Reject ----

    [Fact]
    public void Asserting_what_the_person_could_not_know_is_rejected_in_every_mode_without_an_exemption()
    {
        var held = new Held();
        foreach (var mode in new[] { AssertionMode.Observation, AssertionMode.Belief, AssertionMode.Report })
        {
            Assert.Equal([PniViolationKind.CouldNotKnow], Kinds(Entry(mode, [Info.Yes(Murder)]), held));
        }

        Assert.Contains(PniViolationKind.CouldNotKnow,
            Kinds(Entry(AssertionMode.IntentionallyContraryToBelief, [Info.Yes(Murder)], contraryTo: [Hotel]), new Held().Knows(Info.Yes(Hotel))));
    }

    [Fact]
    public void An_authored_exemption_permits_asserting_what_the_person_does_not_hold()
    {
        Assert.Empty(Kinds(Entry(AssertionMode.Belief, [Info.Yes(Murder)], exemption: Exemption), new Held()));
    }

    [Fact]
    public void An_observation_needs_a_matching_first_hand_source_not_just_hearsay()
    {
        var held = new Held().Knows(Info.Yes(Hotel), InformationSourceKind.PublicReport);
        Assert.Equal([PniViolationKind.CouldNotKnow], Kinds(Entry(AssertionMode.Observation, [Info.Yes(Hotel)]), held));
    }

    [Fact]
    public void A_belief_or_report_opposite_to_what_is_held_is_rejected()
    {
        var held = new Held().Believes(Info.Yes(Hotel));
        Assert.Equal([PniViolationKind.ContradictsHeldInformation], Kinds(Entry(AssertionMode.Belief, [Info.No(Hotel)]), held));
        Assert.Equal([PniViolationKind.ContradictsHeldInformation], Kinds(Entry(AssertionMode.Report, [Info.No(Hotel)]), held));
    }

    [Fact]
    public void A_lie_needs_a_declared_held_basis_and_must_not_repeat_what_is_held()
    {
        var held = new Held().Knows(Info.Yes(Hotel));
        Assert.Contains(PniViolationKind.LieHasNoContraryBasis, Kinds(Entry(AssertionMode.IntentionallyContraryToBelief, [Info.No(Hotel)]), held));
        Assert.Contains(PniViolationKind.LieContraryToUnheldProposition,
            Kinds(Entry(AssertionMode.IntentionallyContraryToBelief, [Info.No(Hotel)], contraryTo: [Hotel, Murder]), held));
        Assert.Contains(PniViolationKind.LieAssertsHeldInformation,
            Kinds(Entry(AssertionMode.IntentionallyContraryToBelief, [Info.Yes(Hotel)], contraryTo: [Hotel]), held));
        Assert.Contains(PniViolationKind.LieUndeclaredContradiction,
            Kinds(Entry(AssertionMode.IntentionallyContraryToBelief, [Info.No(Hotel)], contraryTo: [Murder], exemption: Exemption), held));
    }

    [Fact]
    public void A_lie_that_contradicts_a_standing_prior_statement_is_rejected_until_an_authorised_change_occurs()
    {
        var change = Info.Event("alibi-breaks");
        var held = new Held().Knows(Info.Yes(Hotel));
        held.Log.Append(Info.Say(1, Anna, [Info.Yes(Hotel)], madeAt: 10, mode: AssertionMode.Belief));
        var lie = Entry(AssertionMode.IntentionallyContraryToBelief, [Info.No(Hotel)], contraryTo: [Hotel], change: change);

        Assert.Equal([PniViolationKind.ContradictsPriorStatement], Kinds(lie, held));

        held.Occurred.Add(change);
        Assert.Empty(Kinds(lie, held));
    }

    [Fact]
    public void A_superseded_prior_statement_no_longer_constrains_the_lie()
    {
        var held = new Held().Knows(Info.Yes(Hotel));
        var first = Info.Say(1, Anna, [Info.Yes(Hotel)], madeAt: 10);
        held.Log.Append(first);
        held.Log.Append(Info.Say(2, Anna, [Info.No(Hotel)], madeAt: 20, supersedes: first.Id, mode: AssertionMode.IntentionallyContraryToBelief));
        Assert.Empty(Kinds(Entry(AssertionMode.IntentionallyContraryToBelief, [Info.No(Hotel)], contraryTo: [Hotel]), held));
    }

    [Fact]
    public void An_authorised_change_does_not_lift_the_could_not_know_rule()
    {
        var change = Info.Event("c");
        var held = new Held();
        held.Occurred.Add(change);
        Assert.Equal([PniViolationKind.CouldNotKnow], Kinds(Entry(AssertionMode.Belief, [Info.Yes(Murder)], change: change), held));
    }

    [Fact]
    public void Entry_shape_errors_are_reported()
    {
        var held = new Held();
        Assert.Contains(PniViolationKind.OmissionAssertsContent, Kinds(Entry(AssertionMode.Omission, [Info.Yes(Hotel)], DisclosurePermission.Withhold), held));
        Assert.Contains(PniViolationKind.WithholdMustBeOmission, Kinds(Entry(AssertionMode.Belief, [], DisclosurePermission.Withhold), held));
        Assert.Contains(PniViolationKind.DisclosureWithoutContent, Kinds(Entry(AssertionMode.Belief, []), held));
    }

    [Fact]
    public void A_context_for_another_person_is_a_programming_error()
    {
        var other = new Held().Context();
        var wrong = new PniEntry(new PniEntryId(Info.Authored("test:pni/e2")), Info.Person("bo"), Hotel, AssertionMode.Omission,
            DisclosurePermission.Withhold, PniAuthorship.AuthoredByMystery, []);
        Assert.Throws<ArgumentException>(() => PniConsistency.Check(wrong, other));
    }

    // ---- Statements stay inside the PNI ----

    [Fact]
    public void A_statement_stays_inside_its_entry_and_never_changes_facts()
    {
        var facts = new WorldFacts();
        facts.Apply(Info.WorldEvent(Info.Event("e1"), EventProvenance.Authored, Info.Set(Hotel, true)));
        var lie = Entry(AssertionMode.IntentionallyContraryToBelief, [Info.No(Hotel)], contraryTo: [Hotel]);

        var inside = Info.Say(1, Anna, [Info.No(Hotel)], mode: AssertionMode.IntentionallyContraryToBelief);
        var wrongMode = Info.Say(2, Anna, [Info.No(Hotel)], mode: AssertionMode.Belief);
        var outside = Info.Say(3, Anna, [Info.No(Home)], mode: AssertionMode.IntentionallyContraryToBelief);
        var otherSpeaker = Info.Say(4, Info.Person("bo"), [Info.No(Hotel)], mode: AssertionMode.IntentionallyContraryToBelief);

        Assert.True(lie.Permits(inside));
        Assert.False(lie.Permits(wrongMode));
        Assert.False(lie.Permits(outside));
        Assert.False(lie.Permits(otherSpeaker));
        Assert.Equal(Known.Of(true), facts.Truth(Hotel));
    }

    [Fact]
    public void A_withholding_entry_permits_no_statement_and_the_collection_finds_entries_by_person_and_topic()
    {
        var withhold = Entry(AssertionMode.Omission, [], DisclosurePermission.Withhold);
        Assert.False(withhold.Permits(Info.Say(1, Anna, [], mode: AssertionMode.Omission)));

        var pni = new PermittedNarrativeInformation();
        Assert.True(pni.Add(withhold));
        Assert.False(pni.Add(withhold));
        Assert.Single(pni.For(Anna, Hotel));
        Assert.Empty(pni.For(Anna, Home));
        Assert.Empty(pni.For(Info.Person("bo")));
        Assert.Equal(withhold, pni.Find(withhold.Id));
    }
}
