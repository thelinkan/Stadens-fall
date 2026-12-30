using StadensFall.Core.Archive;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 2.28 (OD-09, R31, R32, contracts 3.12): the Case_Evaluator as example tests, one rule at a time, with negative examples that a count-based or order-dependent evaluator would
/// fail. The generated properties are Property 11 (task 2.29) and Property 38 (task 2.30). These tests give those a small, readable oracle to start from.
/// </summary>
public sealed class CaseEvaluatorTests
{
    private const string Career = "0123456789abcdef0123456789abcdef";
    private static readonly CaseEvaluator Evaluator = new();

    private static AuthoredId A(string text) => AuthoredId.Parse(text).Value;

    private static PropositionId P(string local) => new(A("test:prop/" + local));

    private static EntityId Person(string local) => EntityId.Authored(EntityKind.Person, A("test:person/" + local));

    private static readonly EntityId Anna = Person("anna");
    private static readonly EntityId Bertil = Person("bertil");

    private static EntityId Source(string local) => EntityId.Authored(EntityKind.Record, A("test:record/" + local));

    private static CaptureAreaId Area(string local) => new(A("test:area/" + local));

    private static SourceOrigin FromSource(string local) => new(Source(local));

    private static ArchiveEntryOrigin FromArchive(string local) => new(ArchiveEntryId.Authored(A("test:archive/" + local)));

    private static EvidenceItem Item(string id, ItemOrigin origin, (string Proposition, RelationKind Polarity, EvidenceStrength Strength)[] relations, string? area = null, string[]? derivedFrom = null) =>
        new(
            new EvidenceItemId(A("test:item/" + id)),
            origin,
            area is null ? null : Area(area),
            (derivedFrom ?? []).Select(d => new EvidenceItemId(A("test:item/" + d))),
            relations.Select(r => new EvidenceRelation(P(r.Proposition), r.Polarity, r.Strength)));

    private static (string, RelationKind, EvidenceStrength) Supports(string proposition, EvidenceStrength strength = EvidenceStrength.Strong) => (proposition, RelationKind.Supports, strength);

    private static (string, RelationKind, EvidenceStrength) Contradicts(string proposition, EvidenceStrength strength = EvidenceStrength.Strong) => (proposition, RelationKind.Contradicts, strength);

    private static (string, RelationKind, EvidenceStrength) Qualifies(string proposition, EvidenceStrength strength = EvidenceStrength.Indication) => (proposition, RelationKind.Qualifies, strength);

    private static Requirement Need(string id, string proposition, EvidenceStrength min = EvidenceStrength.Indication, params string[] independentOf) =>
        new(id, P(proposition), min, independentOf);

    private static EvidenceCombination Combo(string id, params Requirement[] requires) => new(id, requires);

    private static EvidenceCombination Supplement(string id, EntityId[]? suspects, params Requirement[] requires) => new(id, requires, suspects);

    private static CounterEvidenceRule Rule(string id, CounterTrigger trigger, CounterTarget target, CounterEffect effect, EntityId[]? appliesTo = null) =>
        new(id, trigger, appliesTo, target, effect);

    private static CounterTrigger OnProposition(string proposition, RelationKind polarity = RelationKind.Contradicts, EvidenceStrength? min = null) =>
        new(new PropositionPattern(P(proposition), polarity, min), null);

    private static RecordId Rid(long n) => new(EntityIdentity.From(new GeneratedId(CareerId.Parse(Career).Value, n)));

    private static readonly Reference<PersonKind> Investigator = new(Person("investigator"));

    private static readonly EntityId Station = EntityId.Authored(EntityKind.Building, A("test:building/station"));

    private static AcquiredRecord Photo(long n, string source, string? area = null, AcquisitionMethod method = AcquisitionMethod.Photograph) =>
        new(Rid(n), method, Source(source), Station, new WorldInstant(1_000), Investigator, new RecordPayload("text", area is null ? null : Area(area)));

    private static AcquiredRecord Copy(long n, string source) => Photo(n, source, null, AcquisitionMethod.Copy);

    private static AcquiredRecord FromArchiveEntry(long n, string entry) =>
        new(Rid(n), AcquisitionMethod.Copy, null, Station, new WorldInstant(1_000), Investigator, new RecordPayload("arkivtext"), null, ArchiveEntryId.Authored(A("test:archive/" + entry)));

    private static Submission Sub(EntityId suspect, params AcquiredRecord[] records) => new([suspect], [.. records.Select(r => r.Id)]);

    private static EvaluationOutcome Run(ScenarioRules rules, EntityId suspect, params AcquiredRecord[] records) =>
        Evaluator.Evaluate(Sub(suspect, records), records, rules);

    private static ScenarioRules Rules(
        IEnumerable<EvidenceItem> items,
        IEnumerable<EvidenceCombination> combinations,
        IEnumerable<EvidenceCombination>? supplementation = null,
        IEnumerable<CounterEvidenceRule>? counter = null,
        IEnumerable<OriginDependency>? dependencies = null,
        IEnumerable<FeedbackNoteRule>? notes = null) =>
        new(Anna, items, dependencies ?? [], combinations, supplementation ?? [], counter ?? [], notes ?? []);

    private static readonly EvidenceItem Knife = Item("knife", FromSource("knife"), [Supports("means")]);
    private static readonly EvidenceItem Register = Item("register", FromSource("register"), [Supports("opportunity")]);

    // ---- sufficiency (R31.1, R31.3, R31.4, R31.5, R31.6) --------------------------------------------------------------------------------------------------

    private static ScenarioRules Basic() => Rules(
        [Knife, Register],
        [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity"))]);

    [Fact]
    public void The_correct_suspect_with_a_sufficient_combination_among_the_submitted_records_is_successful()
    {
        var outcome = Run(Basic(), Anna, Photo(1, "knife"), Photo(2, "register"));
        Assert.Equal(OutcomeKind.Successful, outcome.Kind);
        Assert.Equal(FeedbackCategory.CaseSupported, outcome.Feedback.Category);
    }

    [Fact]
    public void The_correct_suspect_with_insufficient_submitted_records_is_not_successful_even_if_the_acquired_records_would_suffice()
    {
        // The evaluator receives only the selection (C-17). The register record is acquired but not submitted.
        var knife = Photo(1, "knife");
        var outcome = Run(Basic(), Anna, knife);
        Assert.Equal(OutcomeKind.Rejected, outcome.Kind);

        // Resubmission with the other record is evaluated on its own selection (R31.10).
        Assert.Equal(OutcomeKind.Successful, Run(Basic(), Anna, knife, Photo(2, "register")).Kind);
    }

    [Fact]
    public void An_incorrect_suspect_is_never_successful_whatever_is_submitted()
    {
        var outcome = Run(Basic(), Bertil, Photo(1, "knife"), Photo(2, "register"));
        Assert.Equal(OutcomeKind.Rejected, outcome.Kind);
        Assert.NotEqual(OutcomeKind.Successful, outcome.Kind);
    }

    [Fact]
    public void Any_author_defined_sufficient_combination_is_accepted_and_no_other_record_is_required()
    {
        var witness = Item("witness", FromSource("witness"), [Supports("opportunity")]);
        var rules = Rules(
            [Knife, Register, witness],
            [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity")), Combo("route-b", Need("seen", "opportunity", EvidenceStrength.Strong))]);
        Assert.Equal(OutcomeKind.Successful, Run(rules, Anna, Photo(1, "register")).Kind);
        Assert.Equal(OutcomeKind.Successful, Run(rules, Anna, Photo(1, "knife"), Photo(2, "witness")).Kind);
    }

    [Fact]
    public void Records_that_complete_no_combination_never_make_a_submission_successful_however_many_there_are()
    {
        var rules = Basic();
        var many = Enumerable.Range(1, 12).Select(n => Photo(n, "irrelevant-" + n)).ToArray();
        Assert.Equal(OutcomeKind.Rejected, Run(rules, Anna, many).Kind);
    }

    [Fact]
    public void Several_indications_never_become_strong_support_through_their_number()
    {
        var weak1 = Item("weak-1", FromSource("w1"), [Supports("means", EvidenceStrength.Indication)]);
        var weak2 = Item("weak-2", FromSource("w2"), [Supports("means", EvidenceStrength.Indication)]);
        var weak3 = Item("weak-3", FromSource("w3"), [Supports("means", EvidenceStrength.Indication)]);
        var rules = Rules([weak1, weak2, weak3, Register], [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity"))]);
        Assert.Equal(OutcomeKind.Rejected, Run(rules, Anna, Photo(1, "w1"), Photo(2, "w2"), Photo(3, "w3"), Photo(4, "register")).Kind);
    }

    // ---- supplementation (decisions 1 and 2) --------------------------------------------------------------------------------------------------------------

    private static ScenarioRules WithSupplementation() => Rules(
        [Knife, Register],
        [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity"))],
        [Supplement("means-only", null, Need("means", "means"))]);

    [Fact]
    public void Supplementation_is_reached_through_an_authored_combination_for_a_correct_and_an_incorrect_suspect_alike()
    {
        var rules = WithSupplementation();
        var correct = Run(rules, Anna, Photo(1, "knife"));
        var incorrect = Run(rules, Bertil, Photo(1, "knife"));
        Assert.Equal(OutcomeKind.SupplementationRequested, correct.Kind);
        Assert.Equal(OutcomeKind.SupplementationRequested, incorrect.Kind);

        // No correctness oracle: the player-visible meaning is identical for both suspects, as it is for the rejected pair.
        Assert.Equal(correct.Feedback, incorrect.Feedback);
        Assert.Equal(Run(rules, Anna, Photo(2, "irrelevant")).Feedback, Run(rules, Bertil, Photo(2, "irrelevant")).Feedback);
    }

    [Fact]
    public void Near_sufficiency_is_never_derived_from_counts_or_distance_so_without_an_authored_combination_nothing_is_requested()
    {
        // One of the two requirements of the only sufficient combination is met, and there is no supplementation combination.
        Assert.Equal(OutcomeKind.Rejected, Run(Basic(), Anna, Photo(1, "knife")).Kind);
    }

    [Fact]
    public void A_supplementation_combination_scoped_to_one_person_applies_only_to_that_person()
    {
        var rules = Rules(
            [Knife, Register],
            [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity"))],
            [Supplement("for-bertil", [Bertil], Need("means", "means"))]);
        Assert.Equal(OutcomeKind.SupplementationRequested, Run(rules, Bertil, Photo(1, "knife")).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(rules, Anna, Photo(1, "knife")).Kind);
    }

    // ---- containment and what was captured (decision 7) ---------------------------------------------------------------------------------------------------

    [Fact]
    public void A_partial_capture_contains_only_the_items_of_its_area_and_a_whole_capture_contains_every_item_of_its_source()
    {
        var page1 = Item("page-1", FromSource("diary"), [Supports("means")], area: "page1");
        var page2 = Item("page-2", FromSource("diary"), [Supports("opportunity")], area: "page2");
        var whole = Item("whole", FromSource("diary"), [Supports("seen", EvidenceStrength.Indication)]);
        var rules = Rules([page1, page2, whole], [Combo("route", Need("means", "means"))]);

        Assert.Equal(new[] { page1.Id }, rules.ItemsContainedIn([Photo(1, "diary", "page1")]).Select(i => i.Id).ToArray());
        Assert.Equal(new[] { page1.Id, page2.Id, whole.Id }, rules.ItemsContainedIn([Copy(2, "diary")]).Select(i => i.Id).OrderBy(i => i.Id.Value, StringComparer.Ordinal).ToArray());
        Assert.Empty(rules.ItemsContainedIn([Photo(3, "other")]));

        // A partial photograph of page 2 never supplies the support of page 1.
        Assert.Equal(OutcomeKind.Rejected, Run(rules, Anna, Photo(4, "diary", "page2")).Kind);
        Assert.Equal(OutcomeKind.Successful, Run(rules, Anna, Photo(5, "diary", "page1")).Kind);
    }

    [Fact]
    public void An_item_that_several_records_contain_is_one_item_so_a_duplicate_copy_changes_nothing()
    {
        var rules = Basic();
        var once = Run(rules, Anna, Photo(1, "knife"));
        var thrice = Run(rules, Anna, Photo(1, "knife"), Photo(2, "knife"), Copy(3, "knife"));
        Assert.Equal(once, thrice);
        Assert.Single(rules.ItemsContainedIn([Photo(1, "knife"), Photo(2, "knife"), Copy(3, "knife")]));
    }

    // ---- corroboration and source dependency (decisions 4, 5, 14) -----------------------------------------------------------------------------------------

    private static ScenarioRules Corroborated(IEnumerable<EvidenceItem> items, IEnumerable<OriginDependency>? dependencies = null) => Rules(
        items,
        [Combo("route", Need("first", "opportunity"), Need("second", "opportunity", EvidenceStrength.Indication, "first"))],
        dependencies: dependencies);

    [Fact]
    public void Corroboration_needs_items_with_different_root_origins_and_copies_of_one_source_never_corroborate_each_other()
    {
        var a = Item("seen-a", FromSource("witness-a"), [Supports("opportunity")]);
        var b = Item("seen-b", FromSource("witness-b"), [Supports("opportunity")]);
        var rules = Corroborated([a, b]);
        Assert.Equal(OutcomeKind.Successful, Run(rules, Anna, Photo(1, "witness-a"), Photo(2, "witness-b")).Kind);

        // A count-based evaluator would accept two records of one source: this one does not.
        Assert.Equal(OutcomeKind.Rejected, Run(rules, Anna, Photo(1, "witness-a"), Copy(2, "witness-a")).Kind);
    }

    [Fact]
    public void Two_distinct_items_of_one_source_stay_distinct_items_but_never_corroborate_each_other()
    {
        var p1 = Item("diary-1", FromSource("diary"), [Supports("opportunity")], area: "page1");
        var p2 = Item("diary-2", FromSource("diary"), [Supports("opportunity")], area: "page2");
        var other = Item("other", FromSource("other"), [Supports("opportunity")]);

        // Distinct items from one source each satisfy a requirement without independence (not discarded for sharing an origin).
        var plain = Rules([p1, p2], [Combo("route", Need("one", "opportunity"), Need("two", "opportunity"))]);
        Assert.Equal(OutcomeKind.Successful, Run(plain, Anna, Copy(1, "diary")).Kind);

        // But they are not independent confirmation of each other.
        var corroborated = Corroborated([p1, p2, other]);
        Assert.Equal(OutcomeKind.Rejected, Run(corroborated, Anna, Copy(1, "diary")).Kind);
        Assert.Equal(OutcomeKind.Successful, Run(corroborated, Anna, Copy(1, "diary"), Photo(2, "other")).Kind);
    }

    [Fact]
    public void An_archive_summary_of_an_interview_is_never_independent_confirmation_of_that_interview()
    {
        var interview = Item("interview", FromSource("interview-1"), [Supports("opportunity")]);
        var summary = Item("summary", FromArchive("summary-1"), [Supports("opportunity")]);
        var dependency = new OriginDependency(FromArchive("summary-1"), FromSource("interview-1"));

        var declared = Corroborated([interview, summary], [dependency]);
        Assert.Equal(OutcomeKind.Rejected, Run(declared, Anna, Photo(1, "interview-1"), FromArchiveEntry(2, "summary-1")).Kind);

        // Without the declaration the same two items corroborate: dependency is authored, never inferred.
        var undeclared = Corroborated([interview, summary]);
        Assert.Equal(OutcomeKind.Successful, Run(undeclared, Anna, Photo(1, "interview-1"), FromArchiveEntry(2, "summary-1")).Kind);
    }

    [Fact]
    public void Derived_from_makes_the_root_origin_that_of_the_item_it_repeats_and_dependency_chains_are_followed()
    {
        var interview = Item("interview", FromSource("interview-1"), [Supports("opportunity")]);
        var report = Item("report", FromSource("report"), [Supports("opportunity")], derivedFrom: ["interview"]);
        var rules = Corroborated([interview, report]);
        Assert.Equal(OutcomeKind.Rejected, Run(rules, Anna, Photo(1, "interview-1"), Photo(2, "report")).Kind);

        // The safe reading (Owner decision 3): the roots are the item's own chain end and the roots of what it is derived from, so overlap is found through either path.
        Assert.Equal(new ItemOrigin[] { FromSource("report"), FromSource("interview-1") }.ToHashSet(), rules.RootOrigins(report).ToHashSet());
        Assert.Equal(FromSource("interview-1"), Assert.Single(rules.RootOrigins(interview)));

        var chain = new ScenarioRules(
            Anna,
            [interview, report],
            [new OriginDependency(FromSource("report"), FromArchive("a")), new OriginDependency(FromArchive("a"), FromArchive("b"))],
            [Combo("route", Need("first", "opportunity"))],
            [],
            [],
            []);
        Assert.Equal(FromArchive("b"), Assert.Single(chain.RootOrigins(Item("probe", FromSource("report"), [Supports("opportunity")]))));
    }

    [Fact]
    public void Root_origins_follow_derived_from_and_origin_dependency_transitively_and_mixed()
    {
        // base's source depends on archive a, which depends on archive b. mid is derived from base, top from mid.
        var baseItem = Item("base", FromSource("s0"), [Supports("opportunity")]);
        var mid = Item("mid", FromSource("s1"), [Supports("opportunity")], derivedFrom: ["base"]);
        var top = Item("top", FromSource("s2"), [Supports("opportunity")], derivedFrom: ["mid"]);

        // viaB has the end of base's chain as its own origin. summary has its own dependency (archive sum depends on source x) and is derived from base.
        var viaB = Item("via-b", FromArchive("b"), [Supports("opportunity")]);
        var summary = Item("summary", FromArchive("sum"), [Supports("opportunity")], derivedFrom: ["base"]);
        var unrelated = Item("unrelated", FromSource("elsewhere"), [Supports("opportunity")]);
        var rules = Rules(
            [baseItem, mid, top, viaB, summary, unrelated],
            [Combo("route", Need("first", "opportunity"))],
            dependencies:
            [
                new OriginDependency(FromSource("s0"), FromArchive("a")),
                new OriginDependency(FromArchive("a"), FromArchive("b")),
                new OriginDependency(FromArchive("sum"), FromSource("x")),
            ]);

        // A derived item resolves through the dependency chain of the base item's origin, and a derivation chain adds each link.
        Assert.Equal(new ItemOrigin[] { FromArchive("b") }.ToHashSet(), rules.RootOrigins(baseItem).ToHashSet());
        Assert.Equal(new ItemOrigin[] { FromSource("s1"), FromArchive("b") }.ToHashSet(), rules.RootOrigins(mid).ToHashSet());
        Assert.Equal(new ItemOrigin[] { FromSource("s2"), FromSource("s1"), FromArchive("b") }.ToHashSet(), rules.RootOrigins(top).ToHashSet());

        // An item with its own dependency chain and a derivation has both: the end of its own chain and the roots of what it repeats.
        Assert.Equal(new ItemOrigin[] { FromSource("x"), FromArchive("b") }.ToHashSet(), rules.RootOrigins(summary).ToHashSet());

        // Independence is the absence of overlap through either path.
        Assert.False(rules.AreIndependent(top, viaB));
        Assert.False(rules.AreIndependent(top, baseItem));
        Assert.False(rules.AreIndependent(summary, mid));
        Assert.False(rules.AreIndependent(summary, viaB));
        Assert.True(rules.AreIndependent(top, unrelated));
        Assert.True(rules.AreIndependent(summary, unrelated));
        Assert.False(rules.AreIndependent(unrelated, unrelated));

        // Evaluated: a derived document or an archive summary is never independent corroboration of what it repeats.
        var corroborated = new ScenarioRules(
            Anna,
            [baseItem, mid, top, viaB, unrelated],
            rules.Dependencies,
            [Combo("route", Need("first", "opportunity"), Need("second", "opportunity", EvidenceStrength.Indication, "first"))],
            [],
            [],
            []);
        Assert.Equal(OutcomeKind.Rejected, Run(corroborated, Anna, Photo(1, "s2"), FromArchiveEntry(2, "b")).Kind);
        Assert.Equal(OutcomeKind.Successful, Run(corroborated, Anna, Photo(1, "s2"), Photo(2, "elsewhere")).Kind);
    }

    [Fact]
    public void Dependencies_and_derivations_must_be_acyclic_and_unique()
    {
        var a = Item("a", FromSource("a"), [Supports("opportunity")], derivedFrom: ["b"]);
        var b = Item("b", FromSource("b"), [Supports("opportunity")], derivedFrom: ["a"]);
        Assert.Throws<ArgumentException>(() => Rules([a, b], [Combo("route", Need("r", "opportunity"))]));
        Assert.Throws<ArgumentException>(() => Rules([Register], [Combo("route", Need("r", "opportunity"))], dependencies: [new OriginDependency(FromSource("x"), FromSource("y")), new OriginDependency(FromSource("y"), FromSource("x"))]));
        Assert.Throws<ArgumentException>(() => Rules([Register], [Combo("route", Need("r", "opportunity"))], dependencies: [new OriginDependency(FromSource("x"), FromSource("y")), new OriginDependency(FromSource("x"), FromSource("z"))]));
    }

    // ---- counter-evidence (decisions 8, 12, 13, 14) -------------------------------------------------------------------------------------------------------

    private static readonly EvidenceItem Alibi = Item("alibi", FromSource("alibi"), [Contradicts("opportunity")]);
    private static readonly EvidenceItem Note = Item("note", FromSource("note"), [Qualifies("opportunity")]);

    private static ScenarioRules WithCounter(params CounterEvidenceRule[] rules) => Rules(
        [Knife, Register, Alibi, Note, Item("witness", FromSource("witness"), [Supports("opportunity")])],
        [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity")), Combo("route-b", Need("seen", "opportunity", EvidenceStrength.Strong), Need("means", "means"))],
        counter: rules);

    [Fact]
    public void A_weaken_rule_prevents_the_named_combination_and_leaves_the_other_sufficient_alternative()
    {
        var weakenA = Rule("alibi-a", OnProposition("opportunity"), new CombinationsTarget(["route-a"]), CounterEffect.Weaken);
        var rules = WithCounter(weakenA);
        var records = new[] { Photo(1, "knife"), Photo(2, "register"), Photo(3, "alibi") };

        // route-a is prevented, route-b needs strong support of opportunity and the register supports it strongly: still successful.
        Assert.Equal(OutcomeKind.Successful, Run(rules, Anna, records).Kind);

        // With only route-a possible (opportunity at indication level) the same contradiction lowers the outcome.
        var narrow = Rules([Knife, Item("weak", FromSource("register"), [Supports("opportunity", EvidenceStrength.Indication)]), Alibi], [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity"))], counter: [weakenA]);
        Assert.Equal(OutcomeKind.Successful, Run(narrow.WithoutCounterEvidence(), Anna, records).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(narrow, Anna, records).Kind);
    }

    [Fact]
    public void A_weaken_rule_on_a_requirement_lowers_its_support_to_indication_and_matters_only_for_a_strong_requirement()
    {
        var lower = Rule("alibi-requirement", OnProposition("opportunity"), new RequirementTarget("route-b", "seen"), CounterEffect.Weaken);
        var rules = Rules(
            [Knife, Register, Alibi],
            [Combo("route-b", Need("seen", "opportunity", EvidenceStrength.Strong), Need("means", "means")), Combo("route-c", Need("seen", "opportunity"), Need("means", "means"))],
            counter: [lower]);
        var records = new[] { Photo(1, "knife"), Photo(2, "register") };
        Assert.Equal(OutcomeKind.Successful, Run(rules, Anna, records).Kind);

        // route-b alone would be needed: the lowered requirement no longer meets strong. route-c has the same requirement id but another combination and is not lowered.
        var onlyB = Rules([Knife, Register, Alibi], [Combo("route-b", Need("seen", "opportunity", EvidenceStrength.Strong), Need("means", "means"))], counter: [lower]);
        var withAlibi = new[] { Photo(1, "knife"), Photo(2, "register"), Photo(3, "alibi") };
        Assert.Equal(OutcomeKind.Successful, Run(onlyB, Anna, records).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(onlyB, Anna, withAlibi).Kind);

        // A lowered requirement that asks for indication only stays satisfied.
        var easy = Rules([Knife, Register, Alibi], [Combo("route-b", Need("seen", "opportunity"), Need("means", "means"))], counter: [lower]);
        Assert.Equal(OutcomeKind.Successful, Run(easy, Anna, withAlibi).Kind);
    }

    [Fact]
    public void A_defeat_rule_prevents_success_and_leaves_supplementation_to_the_authored_combinations()
    {
        var defeat = Rule("alibi-defeat", OnProposition("opportunity"), new SubmissionTarget(), CounterEffect.Defeat);
        var rules = Rules(
            [Knife, Register, Alibi],
            [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity"))],
            [Supplement("means-only", null, Need("means", "means"))],
            [defeat]);
        var sufficient = new[] { Photo(1, "knife"), Photo(2, "register") };
        Assert.Equal(OutcomeKind.Successful, Run(rules, Anna, sufficient).Kind);

        var contradicted = new[] { Photo(1, "knife"), Photo(2, "register"), Photo(3, "alibi") };
        var outcome = Run(rules, Anna, contradicted);
        Assert.Equal(OutcomeKind.SupplementationRequested, outcome.Kind);
        Assert.NotEqual(OutcomeKind.Successful, outcome.Kind);
    }

    [Fact]
    public void Copies_of_the_same_contradicting_information_never_multiply_the_effect_and_the_order_of_records_and_rules_is_irrelevant()
    {
        var weaken = Rule("w", OnProposition("opportunity"), new CombinationsTarget(["route-a"]), CounterEffect.Weaken);
        var lower = Rule("l", OnProposition("opportunity"), new RequirementTarget("route-b", "seen"), CounterEffect.Weaken);
        var defeat = Rule("d", OnProposition("opportunity", min: EvidenceStrength.Indication), new SubmissionTarget(), CounterEffect.Defeat);
        var records = new[] { Photo(1, "knife"), Photo(2, "register"), Photo(3, "alibi"), Copy(4, "alibi"), Photo(5, "witness") };

        var forward = Run(WithCounter(weaken, lower, defeat), Anna, records);
        var backward = Run(WithCounter(defeat, lower, weaken), Anna, [.. records.Reverse()]);
        var single = Run(WithCounter(weaken, lower, defeat), Anna, records.Where(r => r.Id != Rid(4)).ToArray());
        Assert.Equal(forward, backward);
        Assert.Equal(forward, single);
    }

    [Fact]
    public void Counter_evidence_never_raises_the_outcome_compared_with_the_rules_disabled()
    {
        var rules = WithCounter(
            Rule("w", OnProposition("opportunity"), new CombinationsTarget(["route-a"]), CounterEffect.Weaken),
            Rule("d", OnProposition("opportunity"), new SubmissionTarget(), CounterEffect.Defeat));
        var disabled = rules.WithoutCounterEvidence();
        var pools = new[]
        {
            new[] { Photo(1, "knife"), Photo(2, "register"), Photo(3, "alibi") },
            new[] { Photo(1, "knife"), Photo(2, "alibi") },
            new[] { Photo(1, "alibi") },
            new[] { Photo(1, "knife"), Photo(2, "register") },
        };
        foreach (var records in pools)
        {
            Assert.True(Run(rules, Anna, records).Kind <= Run(disabled, Anna, records).Kind);
        }
    }

    [Fact]
    public void A_qualifies_relation_has_no_effect_unless_a_rule_explicitly_names_it()
    {
        var records = new[] { Photo(1, "knife"), Photo(2, "register"), Photo(3, "note") };
        Assert.Equal(OutcomeKind.Successful, Run(WithCounter(), Anna, records).Kind);

        // An item that contradicts is not a qualification: a contradicts trigger does not fire on it, and a qualifies trigger does only when authored.
        var onContradicts = Rule("c", OnProposition("opportunity", RelationKind.Contradicts), new SubmissionTarget(), CounterEffect.Defeat);
        Assert.Equal(OutcomeKind.Successful, Run(WithCounter(onContradicts), Anna, records).Kind);
        var onQualifies = Rule("q", OnProposition("opportunity", RelationKind.Qualifies), new SubmissionTarget(), CounterEffect.Defeat);
        Assert.Equal(OutcomeKind.Rejected, Run(WithCounter(onQualifies), Anna, records).Kind);
    }

    [Fact]
    public void An_origin_pattern_triggers_on_submitted_items_of_that_origin_only_and_a_rule_applies_only_to_its_suspects()
    {
        var byOrigin = Rule("by-origin", new CounterTrigger(null, new OriginPattern(FromSource("alibi"), RelationKind.Contradicts)), new SubmissionTarget(), CounterEffect.Defeat, [Anna]);
        var rules = WithCounter(byOrigin);
        var sufficient = new[] { Photo(1, "knife"), Photo(2, "register") };
        Assert.Equal(OutcomeKind.Successful, Run(rules, Anna, sufficient).Kind);

        // Only submitted information triggers a rule: the contradicting source exists in the scenario but is not part of the submission.
        Assert.Equal(OutcomeKind.Successful, Run(rules, Anna, [.. sufficient, Photo(3, "unrelated")]).Kind);
        Assert.NotEqual(OutcomeKind.Successful, Run(rules, Anna, [.. sufficient, Photo(3, "alibi")]).Kind);

        // A rule that applies only to Anna does not concern another suspect (who is not the correct one anyway: rejected either way, never a higher outcome).
        var other = Rule("other", new CounterTrigger(null, new OriginPattern(FromSource("alibi"), RelationKind.Contradicts)), new SubmissionTarget(), CounterEffect.Defeat, [Bertil]);
        Assert.Equal(OutcomeKind.Successful, Run(WithCounter(other), Anna, [.. sufficient, Photo(3, "alibi")]).Kind);
    }

    [Fact]
    public void A_mixed_record_keeps_its_supporting_items_and_triggers_its_contradicting_ones_separately()
    {
        // One source with a supporting item on page 1 and a contradicting item on page 2.
        var mixedSupport = Item("mixed-support", FromSource("mixed"), [Supports("means")], area: "page1");
        var mixedAgainst = Item("mixed-against", FromSource("mixed"), [Contradicts("opportunity")], area: "page2");
        var rules = Rules(
            [mixedSupport, mixedAgainst, Register],
            [Combo("route-a", Need("means", "means"), Need("opportunity", "opportunity"))],
            counter: [Rule("d", OnProposition("opportunity"), new SubmissionTarget(), CounterEffect.Defeat)]);

        // The supporting page alone gives the outcome that the support gives. The whole record also carries the contradicting item.
        Assert.Equal(OutcomeKind.Successful, Run(rules, Anna, Photo(1, "mixed", "page1"), Photo(2, "register")).Kind);
        Assert.NotEqual(OutcomeKind.Successful, Run(rules, Anna, Copy(3, "mixed"), Photo(2, "register")).Kind);
    }

    [Fact]
    public void A_trigger_with_a_proposition_pattern_and_an_origin_pattern_needs_one_item_that_meets_both()
    {
        var both = new CounterTrigger(new PropositionPattern(P("opportunity"), RelationKind.Contradicts), new OriginPattern(FromSource("statement"), RelationKind.Contradicts));
        var defeat = Rule("both", both, new SubmissionTarget(), CounterEffect.Defeat);

        // Two different items, each meeting exactly one pattern: the alibi contradicts the proposition (another origin), the statement is of the named origin (another proposition).
        var statementOnOther = Item("statement-other", FromSource("statement"), [Contradicts("means")]);
        var split = Rules([Knife, Register, Alibi, statementOnOther], [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity"))], counter: [defeat]);
        var records = new[] { Photo(1, "knife"), Photo(2, "register"), Photo(3, "alibi"), Photo(4, "statement") };
        Assert.Equal(OutcomeKind.Successful, Run(split, Anna, records).Kind);
        Assert.False(CaseEvaluator.CanBeTriggered(split.CounterEvidence.Single(), split));

        // One item of the named origin that also contradicts the proposition meets both, so the rule triggers.
        var statementOnProposition = Item("statement-opportunity", FromSource("statement"), [Contradicts("opportunity")]);
        var single = Rules([Knife, Register, Alibi, statementOnProposition], [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity"))], counter: [defeat]);
        Assert.Equal(OutcomeKind.Rejected, Run(single, Anna, records).Kind);
        Assert.True(CaseEvaluator.CanBeTriggered(single.CounterEvidence.Single(), single));

        // A missing applies_to means any suspect: the rule concerns Bertil too (a rule scoped to Anna does not).
        var forBertil = Rule("bertil", both, new SubmissionTarget(), CounterEffect.Defeat, [Bertil]);
        Assert.Null(defeat.AppliesTo);
        Assert.Equal(OutcomeKind.Successful, Run(Rules([Knife, Register, statementOnProposition], [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity"))], counter: [forBertil]), Anna, records).Kind);
    }

    [Fact]
    public void Weakening_lowers_strong_support_to_indication_keeps_indication_and_never_creates_support()
    {
        var lower = Rule("lower", OnProposition("opportunity"), new RequirementTarget("route", "seen"), CounterEffect.Weaken);
        var weakWitness = Item("weak-witness", FromSource("weak"), [Supports("opportunity", EvidenceStrength.Indication)]);
        var records = new[] { Photo(1, "knife"), Photo(3, "alibi") };

        // Missing support stays missing: nothing submitted supports the requirement, and the rule, once triggered, cannot make it satisfied.
        var missing = Rules([Knife, Register, Alibi], [Combo("route", Need("seen", "opportunity"), Need("means", "means"))], counter: [lower]);
        Assert.Equal(OutcomeKind.Rejected, Run(missing, Anna, records).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(missing.WithoutCounterEvidence(), Anna, records).Kind);

        // A contradicting or qualifying relation is not support, weakened or not.
        var onlyAgainst = Rules([Knife, Alibi, Note], [Combo("route", Need("seen", "opportunity"), Need("means", "means"))], counter: [lower]);
        Assert.Equal(OutcomeKind.Rejected, Run(onlyAgainst, Anna, Photo(1, "knife"), Photo(3, "alibi"), Photo(4, "note")).Kind);

        // Existing indication remains indication: it still satisfies a requirement for indication, and it never satisfies a requirement for strong support, weakened or not.
        var indication = Rules([Knife, weakWitness, Alibi], [Combo("route", Need("seen", "opportunity"), Need("means", "means"))], counter: [lower]);
        var withWitness = new[] { Photo(1, "knife"), Photo(2, "weak"), Photo(3, "alibi") };
        Assert.Equal(OutcomeKind.Successful, Run(indication, Anna, withWitness).Kind);
        var strongNeeded = Rules([Knife, weakWitness, Alibi], [Combo("route", Need("seen", "opportunity", EvidenceStrength.Strong), Need("means", "means"))], counter: [lower]);
        Assert.Equal(OutcomeKind.Rejected, Run(strongNeeded.WithoutCounterEvidence(), Anna, withWitness).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(strongNeeded, Anna, withWitness).Kind);

        // Strong support is reduced to indication: it no longer meets a strong requirement, and still meets an indication requirement.
        var strongItem = Rules([Knife, Register, Alibi], [Combo("route", Need("seen", "opportunity", EvidenceStrength.Strong), Need("means", "means"))], counter: [lower]);
        var withRegister = new[] { Photo(1, "knife"), Photo(2, "register"), Photo(3, "alibi") };
        Assert.Equal(OutcomeKind.Successful, Run(strongItem.WithoutCounterEvidence(), Anna, withRegister).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(strongItem, Anna, withRegister).Kind);
    }

    [Fact]
    public void A_partial_capture_never_gains_items_of_content_that_was_added_later()
    {
        // The M01 restriction (contracts 3.12, Owner decision 6): content that changes over time is authored as distinct capture areas. A photograph of the earlier state
        // contains the earlier item only, however many later items the scenario defines, and the result does not depend on when the evaluation happens.
        var earlier = Item("messages-early", FromSource("phone"), [Supports("means")], area: "history-1");
        var later = Item("messages-late", FromSource("phone"), [Supports("opportunity")], area: "history-2");
        var rules = Rules([earlier, later], [Combo("route", Need("means", "means"), Need("opportunity", "opportunity"))]);
        var beforeLater = Photo(1, "phone", "history-1");

        Assert.Equal(new[] { earlier }, rules.ItemsContainedIn([beforeLater]));
        Assert.Equal(OutcomeKind.Rejected, Run(rules, Anna, beforeLater).Kind);

        // Acquiring the later state is a separate acquisition and adds its own item only.
        var afterLater = Photo(2, "phone", "history-2");
        Assert.Equal(new[] { later }, rules.ItemsContainedIn([afterLater]));
        Assert.Equal(OutcomeKind.Successful, Run(rules, Anna, beforeLater, afterLater).Kind);
    }

    // ---- feedback (decisions 1 and 11) ---------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void An_authored_note_is_shown_only_when_its_pattern_is_met_by_the_submitted_items_and_carries_nothing_else()
    {
        var note = new FeedbackNoteRule("conflict", new PropositionPattern(P("opportunity"), RelationKind.Contradicts), new NoteTextRef("En av handlingarna talar emot slutsatsen.", null));
        var rules = Rules([Knife, Register, Alibi], [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity"))], notes: [note]);

        Assert.Empty(Run(rules, Anna, Photo(1, "knife"), Photo(2, "register")).Feedback.Notes);
        var shown = Run(rules, Anna, Photo(1, "knife"), Photo(2, "register"), Photo(3, "alibi")).Feedback;
        Assert.Equal("En av handlingarna talar emot slutsatsen.", Assert.Single(shown.Notes).Text.InlineText);
    }

    [Fact]
    public void Feedback_has_only_a_closed_category_and_authored_note_text_and_the_notes_do_not_depend_on_the_suspect()
    {
        Assert.Equal(new[] { "Category", "Notes" }, typeof(FeedbackMeaning).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(new[] { "Text" }, typeof(FeedbackNoteText).GetProperties().Select(p => p.Name).ToArray());
        var note = new FeedbackNoteRule("means", new PropositionPattern(P("means"), RelationKind.Supports), new NoteTextRef("Kniven visar tillgång till vapnet.", null));
        var rules = Rules([Knife, Register], [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity"))], notes: [note]);
        Assert.Equal(Run(rules, Anna, Photo(1, "knife")).Feedback, Run(rules, Bertil, Photo(1, "knife")).Feedback);
    }

    // ---- boundary --------------------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_evaluator_rejects_an_invalid_submission_and_a_selection_that_differs_from_the_records_it_is_given()
    {
        var rules = Basic();
        var knife = Photo(1, "knife");
        Assert.Throws<ArgumentException>(() => Evaluator.Evaluate(new Submission([], [knife.Id]), [knife], rules));
        Assert.Throws<ArgumentException>(() => Evaluator.Evaluate(new Submission([Anna, Bertil], [knife.Id]), [knife], rules));
        Assert.Throws<ArgumentException>(() => Evaluator.Evaluate(new Submission([Anna], [knife.Id]), [], rules));
        Assert.Throws<ArgumentException>(() => Evaluator.Evaluate(new Submission([Anna], []), [knife], rules));
    }

    [Fact]
    public void Scenario_rules_reject_a_non_person_suspect_a_missing_combination_and_a_rule_that_names_an_unknown_target()
    {
        Assert.Throws<ArgumentException>(() => new ScenarioRules(Source("knife"), [Knife], [], [Combo("route", Need("r", "means"))], [], [], []));
        Assert.Throws<ArgumentException>(() => Rules([Knife], []));
        Assert.Throws<ArgumentException>(() => Rules([Knife], [Combo("route", Need("r", "means"))], counter: [Rule("x", OnProposition("means"), new CombinationsTarget(["missing"]), CounterEffect.Weaken)]));
        Assert.Throws<ArgumentException>(() => Rule("x", OnProposition("means"), new CombinationsTarget(["route"]), CounterEffect.Defeat));
        Assert.Throws<ArgumentException>(() => new CounterTrigger(null, null));
        Assert.Throws<ArgumentException>(() => OnProposition("means", RelationKind.Supports));
        Assert.Throws<ArgumentException>(() => Combo("route", Need("r", "means", EvidenceStrength.Indication, "r")));
        Assert.Throws<ArgumentException>(() => Combo("route", Enumerable.Range(1, ScenarioRules.MaxRequirementsPerCombination + 1).Select(n => Need("r" + n, "means")).ToArray()));
        Assert.Throws<ArgumentException>(() => Item("both", FromSource("x"), [Supports("means"), Contradicts("means")]));
    }

    [Fact]
    public void The_evaluator_attainability_helpers_answer_for_authored_items_only()
    {
        var rules = Rules(
            [Knife, Register, Alibi],
            [Combo("route-a", Need("means", "means", EvidenceStrength.Strong), Need("opportunity", "opportunity")), Combo("impossible", Need("none", "nothing"))],
            counter: [Rule("dead", OnProposition("nothing"), new SubmissionTarget(), CounterEffect.Defeat), Rule("live", OnProposition("opportunity"), new SubmissionTarget(), CounterEffect.Defeat)]);
        Assert.True(CaseEvaluator.CanBeSatisfied(rules.Combinations.Single(c => c.Id == "route-a"), rules));
        Assert.False(CaseEvaluator.CanBeSatisfied(rules.Combinations.Single(c => c.Id == "impossible"), rules));
        Assert.True(CaseEvaluator.CanBeTriggered(rules.CounterEvidence.Single(r => r.Id == "live"), rules));
        Assert.False(CaseEvaluator.CanBeTriggered(rules.CounterEvidence.Single(r => r.Id == "dead"), rules));
    }

    // ---- the Solution store (R32.3 to R32.6) ----------------------------------------------------------------------------------------------------------------

    private static SolutionStore Store() => new(new Solution(A("test:mystery/m"), "Anna gjorde det."));

    private static EvaluationOutcome Outcome(OutcomeKind kind) =>
        new(kind, new FeedbackMeaning(FeedbackCategory.NoCaseEstablished, []));

    [Fact]
    public void The_solution_is_locked_until_a_successful_outcome_and_no_other_outcome_unlocks_it()
    {
        var store = Store();
        Assert.Null(store.Reveal());
        Assert.False(store.UnlockFor(Outcome(OutcomeKind.Rejected)));
        Assert.False(store.UnlockFor(Outcome(OutcomeKind.SupplementationRequested)));
        Assert.Null(store.Reveal());

        Assert.True(store.UnlockFor(Outcome(OutcomeKind.Successful)));
        Assert.Equal("Anna gjorde det.", store.Reveal()!.Text);
    }

    [Fact]
    public void Restoring_the_case_start_backup_locks_the_solution_again_and_a_later_failure_never_unlocks_it()
    {
        var store = Store();
        var atStart = store.Capture();
        store.UnlockFor(Outcome(OutcomeKind.Successful));
        Assert.NotNull(store.Reveal());

        store.Restore(atStart);
        Assert.Null(store.Reveal());

        store.UnlockFor(Outcome(OutcomeKind.Successful));
        store.RestoreCaseStartBackup();
        Assert.Null(store.Reveal());
        Assert.False(store.UnlockFor(Outcome(OutcomeKind.Rejected)));
        Assert.Null(store.Reveal());
    }

    [Fact]
    public void The_store_holds_the_solution_of_one_mystery_only()
    {
        var first = new SolutionStore(new Solution(A("test:mystery/first"), "Första fallet."));
        first.UnlockFor(Outcome(OutcomeKind.Successful));
        Assert.Equal("Första fallet.", first.Reveal()!.Text);
        Assert.DoesNotContain("andra", first.Reveal()!.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Null(new SolutionStore(new Solution(A("test:mystery/second"), "Andra fallet.")).Reveal());
    }
}
