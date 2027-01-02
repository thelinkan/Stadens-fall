using System.Reflection;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.6: the <see cref="ResponsePlanner"/> chooses the permitted meaning of each question unit from the interviewee's own holdings and authored entries. Knowledge, belief,
/// withholding, lying and willingness stay separate. Nothing here maps a question to a topic: the topic is an input (open Owner decision), so every test names the topic.
/// </summary>
public sealed class ResponsePlanTests
{
    private static readonly PropositionId Boat = Info.Prop("boat-at-jetty");
    private static readonly PropositionId Key = Info.Prop("who-had-the-key");
    private static readonly PropositionId Home = Info.Prop("anna-at-home");
    private static readonly PropositionId Rumour = Info.Prop("elin-wanted-to-leave");
    private static readonly PropositionId Cover = Info.Prop("anna-was-shopping");
    private static readonly PropositionId Other = Info.Prop("something-else");

    /// <summary>A person with every part of the holdings kept separate. Nothing derives one part from another.</summary>
    private sealed class Person
    {
        private int _entries;

        public Person(string name, PersonProvenance provenance = PersonProvenance.Authored, bool involved = false)
        {
            Reference = Info.Person(name);
            Profile = new PersonProfile(Reference.Target, provenance, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
            Knowledge = new KnowledgeState(Reference);
            Beliefs = new BeliefState(Reference);
            if (involved)
            {
                Involvement.Add(new CaseInvolvement(EntityId.Authored(EntityKind.Mystery, Info.Authored("test:mystery/m1")), Reference.Target, InvolvementRole.Suspect));
            }
        }

        public Reference<PersonKind> Reference { get; }

        public PersonProfile Profile { get; }

        public KnowledgeState Knowledge { get; }

        public BeliefState Beliefs { get; }

        public List<Observation> Observations { get; } = [];

        public StatementLog Log { get; } = new();

        public PermittedNarrativeInformation Pni { get; } = new();

        public List<CaseInvolvement> Involvement { get; } = [];

        public HashSet<PropositionId> Protected { get; } = [];

        public Person Knows(Assertion a, InformationSourceKind kind = InformationSourceKind.DirectObservation)
        {
            Knowledge.Grant(Info.Entry(a, kind), Info.Assigned());
            return this;
        }

        public Person Believes(Assertion a, Certainty certainty = Certainty.Medium, InformationSourceKind kind = InformationSourceKind.Communication)
        {
            Beliefs.Add(new BeliefEntry(Info.Entry(a, kind), certainty));
            return this;
        }

        public PniEntry Permits(
            PropositionId topic,
            AssertionMode mode,
            DisclosurePermission permission,
            IEnumerable<Assertion>? asserts = null,
            AuthoredId? condition = null,
            IEnumerable<PropositionId>? contraryTo = null,
            AuthoredId? exemption = null,
            IEnumerable<SurfaceFragment>? surface = null)
        {
            var entry = new PniEntry(
                new PniEntryId(Info.Authored($"test:pni/{Reference.Target.Identity.Text.Split('/')[^1]}-{++_entries}")),
                Reference,
                topic,
                mode,
                permission,
                PniAuthorship.AuthoredByMystery,
                asserts ?? [],
                condition is null ? null : new DisclosureCondition.Unevaluable(condition.Value),
                contraryTo,
                exemption,
                surface: surface);
            Assert.True(Pni.Add(entry));
            return entry;
        }

        public PniEntry Discloses(PropositionId topic, AssertionMode mode, params Assertion[] asserts) =>
            Permits(topic, mode, DisclosurePermission.Disclose, asserts);

        public PniEntry Withholds(PropositionId topic, AuthoredId? exemption = null) =>
            Permits(topic, AssertionMode.Omission, DisclosurePermission.Withhold, exemption: exemption);

        public IntervieweeHoldings Holdings() =>
            new(Profile, Knowledge, Beliefs, Observations, Log, Pni, Involvement, p => Protected.Contains(p));
    }

    /// <summary>A test evaluator: the listed entries are satisfied, the others are positively not satisfied (never unevaluable).</summary>
    private sealed class Satisfied(params PniEntryId[] entries) : IDisclosureConditionEvaluator
    {
        public List<PniEntryId> Asked { get; } = [];

        public ConditionOutcome Evaluate(PniEntry entry)
        {
            Asked.Add(entry.Id);
            return entries.Contains(entry.Id) ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied;
        }
    }

    private static string Describe(ResponseMeaning meaning) => meaning switch
    {
        ResponseMeaning.Assert a => $"assert[{string.Join('+', a.Basis.Select(b => b.Mode).Distinct())}]({string.Join(',', a.Content.Select(c => $"{c.Proposition}:{c.Polarity}"))})",
        ResponseMeaning.Avoid v => $"avoid:{v.Reason}",
        ResponseMeaning.HasNothingToTell => "nothing-to-tell",
        ResponseMeaning.ClaimReceived => "claim-received",
        ResponseMeaning.Clarify c => $"clarify:{c.Clarification.Reason}",
        ResponseMeaning.NoContent n => $"no-content:{n.Reason}",
        _ => throw new InvalidOperationException(),
    };

    private static ResponseMeaning Plan(Person person, PropositionId topic, IDisclosureConditionEvaluator? conditions = null) =>
        ResponsePlanner.PlanTopic(person.Holdings(), topic, conditions);

    private static QuestionUnit Unit(int index, UnitIntent intent = UnitIntent.Question, ClarificationMeaning? clarification = null) =>
        new(index, $"unit {index}", intent, [], null, null, clarification);

    // ---- what a person knows, believes and reports is what the plan carries, with source and certainty ----

    [Fact]
    public void A_witness_who_knows_and_may_disclose_gets_exactly_the_entry_with_its_source()
    {
        var gunnel = new Person("gunnel").Knows(Info.Yes(Boat));
        gunnel.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));

        var meaning = Assert.IsType<ResponseMeaning.Assert>(Plan(gunnel, Boat));

        Assert.Equal([Info.Yes(Boat)], meaning.Content.AsEnumerable());
        var basis = Assert.Single(meaning.Basis);
        Assert.Equal(AssertionMode.Observation, basis.Mode);
        Assert.Equal(HeldAs.Knowledge, basis.HeldAs);
        Assert.Equal(InformationSourceKind.DirectObservation, basis.Source);
    }

    [Fact]
    public void A_belief_keeps_its_certainty_and_is_not_turned_into_knowledge()
    {
        var karin = new Person("karin").Believes(Info.Yes(Rumour), Certainty.Low);
        karin.Discloses(Rumour, AssertionMode.Report, Info.Yes(Rumour));

        var meaning = Assert.IsType<ResponseMeaning.Assert>(Plan(karin, Rumour));

        var basis = Assert.Single(meaning.Basis);
        Assert.Equal(AssertionMode.Report, basis.Mode);
        Assert.Equal(HeldAs.Belief, basis.HeldAs);
        Assert.Equal(Certainty.Low, basis.HeldCertainty);
        Assert.Equal(InformationSourceKind.Communication, basis.Source);
    }

    [Fact]
    public void The_observation_time_and_limitations_of_the_person_are_carried_unchanged()
    {
        var gunnel = new Person("gunnel").Knows(Info.Yes(Boat));
        gunnel.Observations.Add(new Observation(Info.Obs("o1"), gunnel.Reference.Target, [Info.Yes(Boat)], Known.Approximately(Approximation<TimeKnown>.Described("vid åttatiden")), Certainty.Medium, "mörkt"));
        gunnel.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));

        var basis = Assert.Single(Assert.IsType<ResponseMeaning.Assert>(Plan(gunnel, Boat)).Basis);

        Assert.Equal("mörkt", basis.Limitations);
        Assert.IsType<Known<TimeKnown>.Approximate>(basis.ObservedAt);
    }

    [Fact]
    public void Objective_truth_never_selects_the_response_because_no_input_carries_it()
    {
        var inputs = typeof(ResponsePlanner).GetMethods(BindingFlags.Public | BindingFlags.Static).SelectMany(m => m.GetParameters()).Select(p => p.ParameterType)
            .Concat(typeof(IntervieweeHoldings).GetProperties().Select(p => p.PropertyType))
            .Concat(typeof(IntervieweeHoldings).GetConstructors().SelectMany(c => c.GetParameters()).Select(p => p.ParameterType));
        Assert.DoesNotContain(inputs, t => t == typeof(WorldFacts));
    }

    [Fact]
    public void A_person_who_believes_something_else_answers_from_the_belief_whatever_the_truth()
    {
        var anna = new Person("anna").Believes(Info.No(Home), Certainty.High);
        anna.Permits(Home, AssertionMode.Belief, DisclosurePermission.Disclose, [Info.No(Home)]);
        var facts = new WorldFacts();
        Assert.Equal(Known.Unknown<bool>(), facts.Truth(Home));

        var meaning = Assert.IsType<ResponseMeaning.Assert>(Plan(anna, Home));

        Assert.Equal([Info.No(Home)], meaning.Content.AsEnumerable());
    }

    // ---- lying ----

    [Fact]
    public void An_authored_lie_is_planned_as_the_lie_and_the_real_holding_never_reaches_the_meaning()
    {
        var anna = new Person("anna").Knows(Info.No(Home));
        anna.Permits(Home, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [Info.Yes(Home)], contraryTo: [Home]);

        var meaning = Assert.IsType<ResponseMeaning.Assert>(Plan(anna, Home));

        Assert.Equal([Info.Yes(Home)], meaning.Content.AsEnumerable());
        var basis = Assert.Single(meaning.Basis);
        Assert.Equal(AssertionMode.IntentionallyContraryToBelief, basis.Mode);
        Assert.Equal(HeldAs.NotHeld, basis.HeldAs);
        Assert.Null(basis.Source);
        Assert.Null(basis.HeldCertainty);
        Assert.DoesNotContain(meaning.Basis, b => b.Content == Info.No(Home));
    }

    [Fact]
    public void A_lie_that_is_not_contrary_to_anything_the_person_holds_is_refused_at_run_time()
    {
        var anna = new Person("anna");
        anna.Permits(Home, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [Info.Yes(Home)], contraryTo: [Home]);

        Assert.Equal("no-content:InconsistentEntry", Describe(Plan(anna, Home)));
    }

    [Fact]
    public void A_person_with_no_authored_lie_never_gets_one_whatever_the_topic()
    {
        var anna = new Person("anna").Knows(Info.No(Home));

        Assert.All([Home, Boat, Key, Other], t => Assert.DoesNotContain("IntentionallyContraryToBelief", Describe(Plan(anna, t))));
    }

    // ---- withholding and willingness ----

    [Fact]
    public void A_withholding_entry_is_an_avoidance_and_the_exemption_does_not_open_it()
    {
        var siv = new Person("siv");
        siv.Withholds(Boat, exemption: Info.Authored("test:cover/c1"));

        Assert.Equal("avoid:AuthoredWithhold", Describe(Plan(siv, Boat)));
    }

    [Fact]
    public void A_withholding_entry_wins_over_a_disclosing_entry_of_the_same_topic()
    {
        var siv = new Person("siv").Knows(Info.Yes(Boat));
        siv.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));
        siv.Withholds(Boat);

        Assert.Equal("avoid:AuthoredWithhold", Describe(Plan(siv, Boat)));
    }

    [Fact]
    public void Knowing_something_without_a_permitting_entry_is_avoidance_and_never_disclosure_or_ignorance()
    {
        var siv = new Person("siv").Knows(Info.Yes(Boat));

        Assert.Equal("avoid:HoldsWithoutPermission", Describe(Plan(siv, Boat)));
    }

    [Fact]
    public void The_same_withheld_topic_gives_the_same_meaning_on_every_repetition()
    {
        var siv = new Person("siv");
        siv.Withholds(Boat);

        var results = Enumerable.Range(0, 5).Select(_ => Describe(Plan(siv, Boat))).Distinct().ToArray();

        Assert.Equal(["avoid:AuthoredWithhold"], results);
    }

    // ---- authored conditions ----

    [Fact]
    public void A_conditional_entry_does_not_apply_while_no_condition_can_be_evaluated()
    {
        var bo = new Person("bo").Knows(Info.Yes(Boat));
        bo.Permits(Boat, AssertionMode.Observation, DisclosurePermission.Disclose, [Info.Yes(Boat)], condition: Info.Authored("test:condition/c1"));

        Assert.Equal("avoid:ConditionNotMet", Describe(Plan(bo, Boat)));
        Assert.Equal(ConditionOutcome.Unevaluable, UnevaluableConditions.Instance.Evaluate(bo.Pni.Entries[0]));
    }

    [Fact]
    public void A_conditional_entry_applies_only_when_the_evaluator_says_so_and_only_it_is_asked()
    {
        var bo = new Person("bo").Knows(Info.Yes(Boat));
        var conditional = bo.Permits(Boat, AssertionMode.Observation, DisclosurePermission.Disclose, [Info.Yes(Boat)], condition: Info.Authored("test:condition/c1"));
        var unconditional = bo.Permits(Key, AssertionMode.Omission, DisclosurePermission.Withhold);
        var evaluator = new Satisfied(conditional.Id);

        Assert.StartsWith("assert[Observation]", Describe(Plan(bo, Boat, evaluator)));
        Assert.Equal("avoid:AuthoredWithhold", Describe(Plan(bo, Key, evaluator)));
        Assert.Equal([conditional.Id], evaluator.Asked);
        Assert.NotNull(unconditional);
    }

    [Fact]
    public void Two_applicable_disclosing_entries_choose_nothing()
    {
        var bo = new Person("bo").Knows(Info.Yes(Boat)).Knows(Info.No(Boat), InformationSourceKind.Communication);
        bo.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));
        bo.Discloses(Boat, AssertionMode.Report, Info.No(Boat));

        Assert.Equal("no-content:ConflictingEntries", Describe(Plan(bo, Boat)));
    }

    // ---- compatible and conflicting entries (Owner decision 2026-12-31) ----

    [Fact]
    public void Compatible_entries_of_one_topic_are_combined_and_an_equivalent_assertion_is_listed_once()
    {
        var anna = new Person("anna").Knows(Info.Yes(Boat)).Knows(Info.Yes(Key));
        var first = anna.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat), Info.Yes(Key));
        var second = anna.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));

        var meaning = Assert.IsType<ResponseMeaning.Assert>(Plan(anna, Boat));

        Assert.Equal([Info.Yes(Boat), Info.Yes(Key)], meaning.Content.AsEnumerable());
        Assert.Equal([first.Id, second.Id], meaning.Entries.AsEnumerable());
        Assert.Equal(2, meaning.Basis.Length);
    }

    [Fact]
    public void Compatible_entries_in_different_sincere_modes_about_different_propositions_are_combined_with_each_mode_kept()
    {
        var anna = new Person("anna").Knows(Info.Yes(Boat)).Believes(Info.Yes(Key));
        anna.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));
        anna.Discloses(Boat, AssertionMode.Belief, Info.Yes(Key));

        var meaning = Assert.IsType<ResponseMeaning.Assert>(Plan(anna, Boat));

        Assert.Equal([AssertionMode.Observation, AssertionMode.Belief], meaning.Basis.Select(b => b.Mode).ToArray());
    }

    public static TheoryData<string> Conflicts => new() { "opposite-polarity", "different-modes", "lie-against-sincere", "contrary-to-asserted" };

    private static (Person Person, PniEntry A, PniEntry B) ConflictingPerson(string kind)
    {
        var anna = new Person("anna");
        switch (kind)
        {
            case "opposite-polarity":
                return (anna, anna.Discloses(Boat, AssertionMode.Report, Info.Yes(Boat)), anna.Discloses(Boat, AssertionMode.Report, Info.No(Boat)));
            case "different-modes":
                return (anna, anna.Discloses(Boat, AssertionMode.Report, Info.Yes(Boat)), anna.Discloses(Boat, AssertionMode.Belief, Info.Yes(Boat)));
            case "lie-against-sincere":
                return (anna, anna.Discloses(Boat, AssertionMode.Report, Info.Yes(Key)), anna.Permits(Boat, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [Info.Yes(Home)], contraryTo: [Home]));
            default:
                return (anna,
                    anna.Permits(Boat, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [Info.Yes(Home)], contraryTo: [Key]),
                    anna.Permits(Boat, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [Info.Yes(Key)], contraryTo: [Home]));
        }
    }

    [Theory]
    [MemberData(nameof(Conflicts))]
    public void Conflicting_entries_fail_closed_with_an_internal_diagnostic_and_disclose_nothing(string kind)
    {
        var (anna, a, b) = ConflictingPerson(kind);

        var planned = ResponsePlanner.PlanTopicDetailed(anna.Holdings(), Boat);

        Assert.Equal("no-content:ConflictingEntries", Describe(planned.Meaning));
        var diagnostic = Assert.Single(planned.Diagnostics);
        Assert.Equal(PlanDiagnosticKind.ConflictingEntries, diagnostic.Kind);
        Assert.Equal([a.Id, b.Id], diagnostic.Entries.AsEnumerable());
        Assert.Equal(Boat, diagnostic.Topic);
    }

    [Theory]
    [MemberData(nameof(Conflicts))]
    public void The_conflict_outcome_does_not_depend_on_the_order_of_the_entries(string kind)
    {
        var (anna, a, b) = ConflictingPerson(kind);
        var reversed = new PermittedNarrativeInformation();
        Assert.True(reversed.Add(b));
        Assert.True(reversed.Add(a));
        var holdings = new IntervieweeHoldings(anna.Profile, anna.Knowledge, anna.Beliefs, [], anna.Log, reversed);

        Assert.Equal(Describe(Plan(anna, Boat)), Describe(ResponsePlanner.PlanTopic(holdings, Boat)));
    }

    [Fact]
    public void The_definition_of_compatible_and_conflicting_comes_from_the_entry_contract_alone()
    {
        var anna = new Person("anna");
        var yes = anna.Discloses(Boat, AssertionMode.Report, Info.Yes(Boat));
        var other = anna.Discloses(Boat, AssertionMode.Report, Info.Yes(Key));
        var no = anna.Discloses(Boat, AssertionMode.Report, Info.No(Boat));

        Assert.Null(EntryCompatibility.Between(yes, other));
        Assert.Equal(EntryConflict.OppositePolarity, EntryCompatibility.Between(yes, no));
        Assert.Equal(EntryConflict.OppositePolarity, EntryCompatibility.Between(no, yes));
    }

    // ---- withholding takes precedence within its own scope only (Owner decision 2026-12-31) ----

    [Fact]
    public void A_withhold_on_one_topic_does_not_suppress_the_permitted_content_of_another_unit()
    {
        var anna = new Person("anna").Knows(Info.Yes(Boat));
        anna.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));
        anna.Withholds(Key);
        var interpretation = new ValidatedInterpretation("text", [Unit(0), Unit(1)]);

        var plan = ResponsePlanner.Plan(anna.Holdings(), interpretation, [new TopicSelection(0, Boat), new TopicSelection(1, Key)]);
        var swapped = ResponsePlanner.Plan(anna.Holdings(), interpretation, [new TopicSelection(0, Key), new TopicSelection(1, Boat)]);

        Assert.Equal(["assert[Observation](test:prop/boat-at-jetty:Affirms)", "avoid:AuthoredWithhold"], plan.Units.Select(u => Describe(u.Meaning)));
        Assert.Equal(["avoid:AuthoredWithhold", "assert[Observation](test:prop/boat-at-jetty:Affirms)"], swapped.Units.Select(u => Describe(u.Meaning)));
    }

    [Fact]
    public void A_withhold_with_an_exemption_on_one_topic_never_touches_a_disclosing_entry_of_another_topic()
    {
        var anna = new Person("anna").Knows(Info.No(Home));
        anna.Withholds(Cover, exemption: Info.Authored("test:cover/shopping"));
        anna.Discloses(Home, AssertionMode.Observation, Info.No(Home));

        Assert.Equal("avoid:AuthoredWithhold", Describe(Plan(anna, Cover)));
        Assert.StartsWith("assert[Observation]", Describe(Plan(anna, Home)));
    }

    [Fact]
    public void A_conditional_withhold_that_is_positively_not_satisfied_does_not_apply_and_the_other_entry_of_the_topic_is_answered()
    {
        var anna = new Person("anna").Knows(Info.Yes(Boat));
        anna.Permits(Boat, AssertionMode.Omission, DisclosurePermission.Withhold, condition: Info.Authored("test:condition/c1"));
        anna.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));

        Assert.StartsWith("assert[Observation]", Describe(Plan(anna, Boat, new Satisfied())));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_conditional_withhold_that_cannot_be_evaluated_still_applies_and_the_topic_is_avoided(bool omissionMode)
    {
        var anna = new Person("anna").Knows(Info.Yes(Boat));
        anna.Permits(Boat, omissionMode ? AssertionMode.Omission : AssertionMode.Report, DisclosurePermission.Withhold, condition: Info.Authored("test:condition/c1"));
        anna.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));

        // with no evaluator, and with the default evaluator: both fail closed to the withhold
        Assert.Equal("avoid:AuthoredWithhold", Describe(Plan(anna, Boat)));
        Assert.Equal("avoid:AuthoredWithhold", Describe(Plan(anna, Boat, UnevaluableConditions.Instance)));
    }

    [Fact]
    public void An_omission_mode_entry_with_the_disclose_permission_and_an_unevaluable_condition_also_applies_as_a_withhold()
    {
        var anna = new Person("anna").Knows(Info.Yes(Boat));
        anna.Permits(Boat, AssertionMode.Omission, DisclosurePermission.Disclose, condition: Info.Authored("test:condition/c1"));
        anna.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));

        Assert.Equal("avoid:AuthoredWithhold", Describe(Plan(anna, Boat)));
    }

    [Fact]
    public void An_unevaluable_conditional_withhold_is_scoped_to_its_topic_and_other_topics_and_units_are_unaffected()
    {
        var anna = new Person("anna").Knows(Info.Yes(Boat)).Knows(Info.Yes(Key));
        anna.Permits(Boat, AssertionMode.Omission, DisclosurePermission.Withhold, condition: Info.Authored("test:condition/c1"));
        anna.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));
        anna.Discloses(Key, AssertionMode.Observation, Info.Yes(Key));
        var interpretation = new ValidatedInterpretation("text", [Unit(0), Unit(1)]);

        var plan = ResponsePlanner.Plan(anna.Holdings(), interpretation, [new TopicSelection(0, Boat), new TopicSelection(1, Key)]);

        Assert.Equal(["avoid:AuthoredWithhold", "assert[Observation](test:prop/who-had-the-key:Affirms)"], plan.Units.Select(u => Describe(u.Meaning)));
        Assert.Equal("nothing-to-tell", Describe(Plan(anna, Other)));
    }

    [Fact]
    public void An_unevaluable_conditional_disclosure_beside_an_unconditional_disclosure_leaves_the_unconditional_one()
    {
        var anna = new Person("anna").Knows(Info.Yes(Boat)).Knows(Info.Yes(Key));
        anna.Permits(Boat, AssertionMode.Observation, DisclosurePermission.Disclose, [Info.Yes(Boat)], condition: Info.Authored("test:condition/c1"));
        anna.Discloses(Boat, AssertionMode.Observation, Info.Yes(Key));

        var meaning = Assert.IsType<ResponseMeaning.Assert>(Plan(anna, Boat));

        Assert.Equal([Info.Yes(Key)], meaning.Content.AsEnumerable());
    }

    // ---- an authored account is a narrative entry of the topic (Owner decision 2026-12-31) ----

    [Fact]
    public void An_account_of_another_topic_is_not_an_authored_account_of_this_one()
    {
        var bo = new Person("bo", involved: true).Knows(Info.Yes(Boat));
        bo.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));

        Assert.False(bo.Holdings().HasAuthoredAccountOn(Key));
        Assert.True(bo.Holdings().HasAuthoredAccountOn(Boat));
        Assert.Equal("avoid:InvolvedWithoutAccount", Describe(Plan(bo, Key)));
        Assert.StartsWith("assert[Observation]", Describe(Plan(bo, Boat)));
    }

    [Fact]
    public void Knowledge_and_belief_are_holdings_and_never_an_authored_account_of_the_topic()
    {
        var bo = new Person("bo", involved: true).Knows(Info.Yes(Boat)).Believes(Info.Yes(Key));

        Assert.False(bo.Holdings().HasAuthoredAccountOn(Boat));
        Assert.False(bo.Holdings().HasAuthoredAccountOn(Key));
        Assert.Equal("avoid:HoldsWithoutPermission", Describe(Plan(bo, Boat)));
        Assert.Equal("avoid:HoldsWithoutPermission", Describe(Plan(bo, Key)));
        Assert.Equal("avoid:InvolvedWithoutAccount", Describe(Plan(bo, Other)));
    }

    [Fact]
    public void An_uninvolved_person_with_an_unrelated_account_still_has_nothing_to_tell_about_the_topic()
    {
        var gunnel = new Person("gunnel").Knows(Info.Yes(Boat));
        gunnel.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));

        Assert.Equal("nothing-to-tell", Describe(Plan(gunnel, Key)));
    }

    // ---- authored surface meanings (Owner decision 2026-12-31) ----

    private static SurfaceFragment Say(Assertion about, string text, bool optional = false) => new(about, text, optional);

    [Fact]
    public void The_plan_carries_the_authored_surface_meaning_and_the_optional_elaboration_apart()
    {
        var gunnel = new Person("gunnel").Knows(Info.Yes(Boat));
        gunnel.Permits(
            Boat,
            AssertionMode.Observation,
            DisclosurePermission.Disclose,
            [Info.Yes(Boat)],
            surface: [Say(Info.Yes(Boat), "Jag såg båten vid bryggan."), Say(Info.Yes(Boat), "Den låg där som vanligt.", optional: true)]);

        var meaning = Assert.IsType<ResponseMeaning.Assert>(Plan(gunnel, Boat));

        Assert.Equal(["Jag såg båten vid bryggan."], meaning.Required.Select(f => f.Text));
        Assert.Equal(["Den låg där som vanligt."], meaning.Optional.Select(f => f.Text));
        Assert.Empty(meaning.Unworded);
    }

    [Fact]
    public void An_assertion_without_a_surface_meaning_is_unworded_and_never_worded_from_an_identifier()
    {
        var gunnel = new Person("gunnel").Knows(Info.Yes(Boat));
        gunnel.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));

        var planned = ResponsePlanner.PlanTopicDetailed(gunnel.Holdings(), Boat);

        var meaning = Assert.IsType<ResponseMeaning.Assert>(planned.Meaning);
        Assert.Empty(meaning.Required);
        Assert.Equal([Info.Yes(Boat)], meaning.Unworded.AsEnumerable());
        Assert.Equal(PlanDiagnosticKind.SurfaceMissing, Assert.Single(planned.Diagnostics).Kind);
        Assert.DoesNotContain(typeof(ResponseMeaning.Assert).GetProperties(), p => p.PropertyType == typeof(string));
    }

    [Fact]
    public void A_fragment_that_words_an_assertion_the_entry_does_not_list_is_ignored_with_a_diagnostic()
    {
        var gunnel = new Person("gunnel").Knows(Info.Yes(Boat));
        gunnel.Permits(Boat, AssertionMode.Observation, DisclosurePermission.Disclose, [Info.Yes(Boat)], surface: [Say(Info.Yes(Key), "Nyckeln fanns hos Bo.")]);

        var planned = ResponsePlanner.PlanTopicDetailed(gunnel.Holdings(), Boat);

        var meaning = Assert.IsType<ResponseMeaning.Assert>(planned.Meaning);
        Assert.Empty(meaning.Required);
        Assert.Contains(planned.Diagnostics, d => d.Kind == PlanDiagnosticKind.SurfaceNotAnAssertion);
    }

    [Fact]
    public void Combined_entries_keep_one_required_fragment_per_assertion()
    {
        var anna = new Person("anna").Knows(Info.Yes(Boat));
        anna.Permits(Boat, AssertionMode.Observation, DisclosurePermission.Disclose, [Info.Yes(Boat)], surface: [Say(Info.Yes(Boat), "Första ordalydelsen.")]);
        anna.Permits(Boat, AssertionMode.Observation, DisclosurePermission.Disclose, [Info.Yes(Boat)], surface: [Say(Info.Yes(Boat), "Andra ordalydelsen."), Say(Info.Yes(Boat), "Mer om detta.", optional: true)]);

        var meaning = Assert.IsType<ResponseMeaning.Assert>(Plan(anna, Boat));

        Assert.Equal(["Första ordalydelsen."], meaning.Required.Select(f => f.Text));
        Assert.Equal(["Mer om detta."], meaning.Optional.Select(f => f.Text));
    }

    // ---- no knowledge, and the involved person with no account ----

    [Fact]
    public void An_uninvolved_person_with_nothing_on_the_topic_has_nothing_to_tell()
    {
        var majlis = new Person("maj-lis");

        Assert.Equal("nothing-to-tell", Describe(Plan(majlis, Boat)));
    }

    [Fact]
    public void An_involved_person_with_no_authored_account_gets_generic_avoidance_and_not_ignorance()
    {
        var bo = new Person("bo", involved: true);

        Assert.Equal("avoid:InvolvedWithoutAccount", Describe(Plan(bo, Key)));
    }

    [Fact]
    public void A_witness_with_an_account_that_holds_nothing_on_a_topic_has_nothing_to_tell_about_it()
    {
        var gunnel = new Person("gunnel").Knows(Info.Yes(Boat));
        gunnel.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));

        Assert.Equal("nothing-to-tell", Describe(Plan(gunnel, Key)));
        Assert.StartsWith("assert[Observation]", Describe(Plan(gunnel, Boat)));
    }

    [Fact]
    public void Having_nothing_to_tell_is_not_a_negative_observation_or_an_assertion_of_any_kind()
    {
        var majlis = new Person("maj-lis");

        var meaning = Plan(majlis, Boat);

        Assert.IsType<ResponseMeaning.HasNothingToTell>(meaning);
        Assert.DoesNotContain(typeof(ResponseMeaning.HasNothingToTell).GetProperties(), p => p.DeclaringType == typeof(ResponseMeaning.HasNothingToTell));
    }

    // ---- knowledge exemptions never widen what may be disclosed (M01 post-gate review) ----

    [Fact]
    public void An_exemption_on_one_topic_does_not_make_another_topic_answerable()
    {
        var anna = new Person("anna").Knows(Info.No(Home));
        anna.Permits(Cover, AssertionMode.Report, DisclosurePermission.Disclose, [Info.Yes(Cover)], exemption: Info.Authored("test:cover/shopping"));

        Assert.StartsWith("assert[Report]", Describe(Plan(anna, Cover)));
        Assert.Equal("avoid:HoldsWithoutPermission", Describe(Plan(anna, Home)));
        Assert.Equal("nothing-to-tell", Describe(Plan(anna, Other)));
    }

    [Fact]
    public void An_exempt_entry_asserts_only_what_it_lists_and_holds_nothing_for_the_invented_detail()
    {
        var anna = new Person("anna");
        anna.Permits(Cover, AssertionMode.Report, DisclosurePermission.Disclose, [Info.Yes(Cover)], exemption: Info.Authored("test:cover/shopping"));

        var meaning = Assert.IsType<ResponseMeaning.Assert>(Plan(anna, Cover));

        Assert.Equal([Info.Yes(Cover)], meaning.Content.AsEnumerable());
        Assert.Equal(HeldAs.NotHeld, Assert.Single(meaning.Basis).HeldAs);
        Assert.False(anna.Knowledge.Holds(Cover));
        Assert.False(anna.Beliefs.Holds(Cover));
    }

    [Fact]
    public void An_exemption_on_an_observation_is_refused_at_run_time_even_if_content_validation_did_not_run()
    {
        var anna = new Person("anna");
        anna.Permits(Boat, AssertionMode.Observation, DisclosurePermission.Disclose, [Info.Yes(Boat)], exemption: Info.Authored("test:cover/x"));

        Assert.Equal("no-content:InconsistentEntry", Describe(Plan(anna, Boat)));
    }

    [Fact]
    public void An_exemption_still_needs_the_disclose_permission_and_its_condition()
    {
        var anna = new Person("anna");
        anna.Permits(Cover, AssertionMode.Report, DisclosurePermission.Withhold, [], exemption: Info.Authored("test:cover/shopping"));
        var conditional = new Person("berit");
        conditional.Permits(Cover, AssertionMode.Report, DisclosurePermission.Disclose, [Info.Yes(Cover)], condition: Info.Authored("test:condition/c1"), exemption: Info.Authored("test:cover/shopping"));

        Assert.Equal("avoid:AuthoredWithhold", Describe(Plan(anna, Cover)));
        Assert.Equal("avoid:ConditionNotMet", Describe(Plan(conditional, Cover)));
    }

    [Fact]
    public void A_generated_resident_has_no_exemption_no_lie_and_no_protected_assertion()
    {
        var withExemption = new Person("g1", PersonProvenance.RuntimeGenerated);
        withExemption.Permits(Cover, AssertionMode.Report, DisclosurePermission.Disclose, [Info.Yes(Cover)], exemption: Info.Authored("test:cover/shopping"));
        var liar = new Person("g2", PersonProvenance.RuntimeGenerated).Knows(Info.No(Home));
        liar.Permits(Home, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [Info.Yes(Home)], contraryTo: [Home]);
        var protectedHolder = new Person("g3", PersonProvenance.RuntimeGenerated).Knows(Info.Yes(Key));
        protectedHolder.Protected.Add(Key);
        protectedHolder.Discloses(Key, AssertionMode.Observation, Info.Yes(Key));

        Assert.Equal("no-content:GeneratedResidentRestricted", Describe(Plan(withExemption, Cover)));
        Assert.Equal("no-content:GeneratedResidentRestricted", Describe(Plan(liar, Home)));
        Assert.Equal("no-content:GeneratedResidentRestricted", Describe(Plan(protectedHolder, Key)));
    }

    [Fact]
    public void A_generated_resident_answers_from_the_stored_profile_and_has_nothing_to_tell_about_the_rest()
    {
        var bengt = new Person("bengt", PersonProvenance.RuntimeGenerated).Knows(Info.Yes(Other));
        bengt.Discloses(Other, AssertionMode.Observation, Info.Yes(Other));

        Assert.StartsWith("assert[Observation]", Describe(Plan(bengt, Other)));
        Assert.Equal("nothing-to-tell", Describe(Plan(bengt, Boat)));
        Assert.Equal("nothing-to-tell", Describe(Plan(bengt, Key)));
    }

    [Fact]
    public void An_entry_that_no_longer_matches_what_the_person_holds_is_refused()
    {
        var anna = new Person("anna");
        anna.Discloses(Boat, AssertionMode.Belief, Info.Yes(Boat));

        Assert.Equal("no-content:InconsistentEntry", Describe(Plan(anna, Boat)));
    }

    // ---- the plan of a whole Player text ----

    [Fact]
    public void Each_unit_of_a_compound_text_gets_its_own_meaning_and_a_unit_with_no_topic_asserts_nothing()
    {
        var gunnel = new Person("gunnel").Knows(Info.Yes(Boat));
        gunnel.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));
        var interpretation = new ValidatedInterpretation("text", [Unit(0), Unit(1), Unit(2), Unit(3, UnitIntent.Assertion), Unit(4, UnitIntent.Other)]);

        var plan = ResponsePlanner.Plan(gunnel.Holdings(), interpretation, [new TopicSelection(0, Boat), new TopicSelection(1, Key)]);

        Assert.Equal(
            ["assert[Observation](test:prop/boat-at-jetty:Affirms)", "nothing-to-tell", "no-content:TopicNotIdentified", "claim-received", "no-content:NotAQuestion"],
            plan.Units.Select(u => Describe(u.Meaning)));
    }

    [Fact]
    public void A_unit_that_needs_a_clarification_gets_only_the_clarification()
    {
        var gunnel = new Person("gunnel").Knows(Info.Yes(Boat));
        gunnel.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));
        var unit = Unit(0, clarification: new ClarificationMeaning(0, ClarificationReason.UnresolvedReference, "honom"));

        var plan = ResponsePlanner.Plan(gunnel.Holdings(), new ValidatedInterpretation("text", [unit]), [new TopicSelection(0, Boat)]);

        Assert.Equal("clarify:UnresolvedReference", Describe(Assert.Single(plan.Units).Meaning));
    }

    [Fact]
    public void A_topic_selection_for_a_unit_that_does_not_exist_or_twice_is_refused()
    {
        var holdings = new Person("gunnel").Holdings();
        var interpretation = new ValidatedInterpretation("text", [Unit(0)]);

        Assert.Throws<ArgumentException>(() => ResponsePlanner.Plan(holdings, interpretation, [new TopicSelection(3, Boat)]));
        Assert.Throws<ArgumentException>(() => ResponsePlanner.Plan(holdings, interpretation, [new TopicSelection(0, Boat), new TopicSelection(0, Key)]));
    }

    [Fact]
    public void A_player_assertion_is_a_received_claim_and_changes_nothing_the_person_holds()
    {
        var gunnel = new Person("gunnel").Knows(Info.Yes(Boat));
        var before = (gunnel.Knowledge.Entries.Count, gunnel.Beliefs.Entries.Count, gunnel.Log.Count, gunnel.Pni.Entries.Count);

        var plan = ResponsePlanner.Plan(gunnel.Holdings(), new ValidatedInterpretation("Alla säger att Bo var där", [Unit(0, UnitIntent.Assertion)]), [new TopicSelection(0, Key)]);

        Assert.Equal("claim-received", Describe(Assert.Single(plan.Units).Meaning));
        Assert.Equal(before, (gunnel.Knowledge.Entries.Count, gunnel.Beliefs.Entries.Count, gunnel.Log.Count, gunnel.Pni.Entries.Count));
        Assert.False(gunnel.Knowledge.Holds(Key));
        Assert.False(gunnel.Beliefs.Holds(Key));
    }

    [Fact]
    public void Planning_is_deterministic_and_changes_no_state()
    {
        var gunnel = new Person("gunnel", involved: true).Knows(Info.Yes(Boat));
        gunnel.Discloses(Boat, AssertionMode.Observation, Info.Yes(Boat));
        var interpretation = new ValidatedInterpretation("text", [Unit(0), Unit(1)]);
        TopicSelection[] topics = [new(0, Boat), new(1, Key)];

        var first = ResponsePlanner.Plan(gunnel.Holdings(), interpretation, topics).Units.Select(u => Describe(u.Meaning)).ToArray();
        var second = ResponsePlanner.Plan(gunnel.Holdings(), interpretation, topics).Units.Select(u => Describe(u.Meaning)).ToArray();

        Assert.Equal(first, second);
        Assert.Single(gunnel.Knowledge.Entries);
        Assert.Equal(0, gunnel.Log.Count);
    }

    // ---- cooperation, mood and trust never reach the plan (R39.1, R39.2, R39.7) ----

    [Fact]
    public void The_planner_and_the_holdings_take_no_cooperation_mood_or_trust()
    {
        Type[] forbidden = [typeof(InterpersonalState), typeof(InterpersonalStates), typeof(BoundedLevel), typeof(StateChange)];
        var planner = typeof(ResponsePlanner).GetMethods(BindingFlags.Public | BindingFlags.Static).SelectMany(m => m.GetParameters()).Select(p => p.ParameterType);
        var holdings = typeof(IntervieweeHoldings).GetConstructors().SelectMany(c => c.GetParameters()).Select(p => p.ParameterType)
            .Concat(typeof(IntervieweeHoldings).GetProperties().Select(p => p.PropertyType));
        var plan = new[] { typeof(ResponsePlan), typeof(UnitPlan), typeof(ResponseMeaning.Assert), typeof(ResponseMeaning.Avoid), typeof(ResponseMeaning.NoContent) }
            .SelectMany(t => t.GetProperties().Select(p => p.PropertyType));

        Assert.DoesNotContain(planner.Concat(holdings).Concat(plan), forbidden.Contains);
    }

    [Fact]
    public void No_dialogue_type_has_a_progress_meter_or_a_score()
    {
        var names = typeof(ResponsePlanner).Assembly.GetTypes().Where(t => t.Namespace == typeof(ResponsePlanner).Namespace)
            .SelectMany(t => t.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).Select(m => m.Name).Append(t.Name));

        Assert.DoesNotContain(names, n => n.Contains("Progress", StringComparison.OrdinalIgnoreCase) || n.Contains("Meter", StringComparison.OrdinalIgnoreCase) || n.Contains("Score", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Threshold", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Every_new_dialogue_type_is_internal_data_and_never_for_a_player_projection()
    {
        Type[] types =
        [
            typeof(ResponseMeaning), typeof(ResponseMeaning.Assert), typeof(AssertionBasis), typeof(UnitPlan), typeof(ResponsePlan), typeof(IntervieweeHoldings),
            typeof(InterpersonalState), typeof(InterpersonalStates), typeof(BoundedLevel), typeof(HeardStatement), typeof(HeardStatements),
            typeof(HeardClaim), typeof(HeardClaims), typeof(PlanDiagnostic), typeof(TopicPlan), typeof(TopicDefinition), typeof(TopicVocabulary), typeof(TopicMatchResult),
            typeof(TopicMatchDiagnostic), typeof(SurfaceFragment), typeof(ShapedPlan), typeof(ShapedUnit), typeof(ToneHints),
        ];

        Assert.All(types, t => Assert.True(Attribute.IsDefined(t, typeof(NotForPlayerProjectionAttribute), inherit: true), t.Name));
    }
}
