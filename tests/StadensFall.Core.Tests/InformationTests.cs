using System.Reflection;
using CsCheck;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

public class KnownTests
{
    [Fact]
    public void The_four_states_are_distinct_and_report_their_state()
    {
        Known<bool> exact = Known.Of(false);
        Known<bool> approx = Known.Approximately(Approximation<bool>.Described("maybe"));
        Known<bool> unknown = Known.Unknown<bool>();
        Known<bool> absent = Known.Absent<bool>();

        Known<bool>[] all = [exact, approx, unknown, absent];
        Assert.Equal(
            [KnownState.Known, KnownState.Approximate, KnownState.Unknown, KnownState.Absent],
            all.Select(k => k.State));
        Assert.Equal(4, all.Distinct().Count());
    }

    [Fact]
    public void Unknown_and_absent_are_neither_false_nor_each_other()
    {
        var isFalse = Known.Of(false);
        Assert.NotEqual(Known.Unknown<bool>(), isFalse);
        Assert.NotEqual(Known.Absent<bool>(), isFalse);
        Assert.NotEqual(Known.Unknown<bool>(), Known.Absent<bool>());
        Assert.False(Known.Unknown<bool>().TryGetValue(out _));
        Assert.False(Known.Absent<bool>().TryGetValue(out _));
        Assert.True(isFalse.TryGetValue(out var value));
        Assert.False(value);
    }

    [Fact]
    public void Unknown_and_absent_are_not_the_default_value_of_the_type()
    {
        Assert.NotEqual(Known.Of(0), Known.Unknown<int>());
        Assert.NotEqual(Known.Of(0), Known.Absent<int>());
        Assert.NotEqual(Known.Of(string.Empty), Known.Unknown<string>());
    }

    [Fact]
    public void Equal_values_are_equal_and_different_values_are_not()
    {
        Assert.Equal(Known.Of(3), Known.Of(3));
        Assert.NotEqual(Known.Of(3), Known.Of(4));
        Assert.Equal(Known.Unknown<int>(), Known.Unknown<int>());
        Assert.Equal(Known.Approximately(Approximation<int>.Between(1, 3)), Known.Approximately(Approximation<int>.Between(1, 3)));
        Assert.NotEqual(Known.Approximately(Approximation<int>.Between(1, 3)), Known.Approximately(Approximation<int>.Around(2)));
    }

    [Fact]
    public void Cases_can_be_pattern_matched()
    {
        static string Describe(Known<int> k) => k switch
        {
            Known<int>.Exact e => $"exact {e.Item}",
            Known<int>.Approximate a => $"approx {a.Approximation.Form}",
            Known<int>.Unknown => "unknown",
            Known<int>.Absent => "absent",
            _ => throw new InvalidOperationException(),
        };

        Assert.Equal("exact 5", Describe(Known.Of(5)));
        Assert.Equal("approx Around", Describe(Known.Approximately(Approximation<int>.Around(5))));
        Assert.Equal("unknown", Describe(Known.Unknown<int>()));
        Assert.Equal("absent", Describe(Known.Absent<int>()));
        Assert.Equal("unknown", Known.Unknown<int>().Match(_ => "e", _ => "a", () => "unknown", () => "absent"));
    }

    [Fact]
    public void Null_is_not_a_known_value_and_an_approximation_needs_content()
    {
        Assert.Throws<ArgumentNullException>(() => Known.Of<string>(null!));
        Assert.Throws<ArgumentException>(() => Approximation<int>.Described(" "));
        Assert.Throws<ArgumentNullException>(() => Approximation<string>.Around(null!));
    }

    [Fact]
    public void Known_has_no_implicit_conversion_to_or_from_the_value_type()
    {
        Assert.DoesNotContain(typeof(Known<bool>).GetMethods(BindingFlags.Public | BindingFlags.Static), m => m.Name == "op_Implicit");
        Assert.DoesNotContain(typeof(Known<bool>.Exact).GetMethods(BindingFlags.Public | BindingFlags.Static), m => m.Name == "op_Implicit");
    }

    [Fact]
    public void Property_exact_values_round_trip_and_never_equal_unknown_or_absent()
    {
        Gen.Int.Sample(i =>
        {
            var k = Known.Of(i);
            return k.TryGetValue(out var v) && v == i
                && !k.Equals(Known.Unknown<int>()) && !k.Equals(Known.Absent<int>());
        });
    }
}

public class WorldFactsTests
{
    private static readonly PropositionId Visited = Info.Prop("a-visited-hotel");

    [Fact]
    public void A_proposition_never_set_is_unknown_not_false()
    {
        var facts = new WorldFacts();
        Assert.Equal(Known.Unknown<bool>(), facts.Truth(Visited));
        Assert.NotEqual(Known.Of(false), facts.Truth(Visited));
        Assert.Null(facts.Record(Visited));
    }

    [Fact]
    public void An_event_with_provenance_sets_a_fact_and_records_it()
    {
        var facts = new WorldFacts();
        var result = facts.Apply(Info.WorldEvent(Info.Event("e1"), EventProvenance.Authored, Info.Set(Visited, true)));
        Assert.True(result.IsApplied);
        Assert.Equal(Known.Of(true), facts.Truth(Visited));
        Assert.Equal(EventProvenance.Authored, facts.Record(Visited)!.Provenance);
        Assert.Single(facts.AppliedEvents);
    }

    [Fact]
    public void Explicit_absence_and_unknown_can_be_established_distinctly()
    {
        var facts = new WorldFacts();
        var other = Info.Prop("other");
        facts.Apply(Info.WorldEvent(Info.Event("e1"), EventProvenance.Authored, new FactChange(Visited, Known.Absent<bool>()), new FactChange(other, Known.Unknown<bool>())));
        Assert.Equal(Known.Absent<bool>(), facts.Truth(Visited));
        Assert.Equal(Known.Unknown<bool>(), facts.Truth(other));
    }

    [Fact]
    public void A_duplicate_event_id_changes_nothing()
    {
        var facts = new WorldFacts();
        facts.Apply(Info.WorldEvent(Info.Event("e1"), EventProvenance.Authored, Info.Set(Visited, true)));
        var again = facts.Apply(Info.WorldEvent(Info.Event("e1"), EventProvenance.Scheduled, Info.Set(Visited, false)));
        Assert.Equal(WorldEventOutcome.DuplicateEvent, again.Outcome);
        Assert.Equal(Known.Of(true), facts.Truth(Visited));
    }

    [Fact]
    public void A_generated_event_cannot_overwrite_an_authored_fact_and_applies_nothing()
    {
        var facts = new WorldFacts();
        var other = Info.Prop("other");
        facts.Apply(Info.WorldEvent(Info.Event("auth"), EventProvenance.Authored, Info.Set(Visited, true)));
        var result = facts.Apply(Info.WorldEvent(
            Info.GeneratedEvent(1), EventProvenance.GeneratedWithinConstraints, Info.Set(other, true), Info.Set(Visited, false)));
        Assert.Equal(WorldEventOutcome.WouldOverwriteAuthoredFact, result.Outcome);
        Assert.Equal(Visited, result.Offender);
        Assert.Equal(Known.Of(true), facts.Truth(Visited));
        Assert.Equal(Known.Unknown<bool>(), facts.Truth(other));
        Assert.Single(facts.AppliedEvents);
    }

    [Fact]
    public void A_generated_event_may_set_a_fact_no_authored_event_established()
    {
        var facts = new WorldFacts();
        Assert.True(facts.Apply(Info.WorldEvent(Info.GeneratedEvent(1), EventProvenance.GeneratedWithinConstraints, Info.Set(Visited, true))).IsApplied);
    }

    [Fact]
    public void A_player_caused_event_can_change_an_authored_fact()
    {
        var facts = new WorldFacts();
        facts.Apply(Info.WorldEvent(Info.Event("auth"), EventProvenance.Authored, Info.Set(Visited, true)));
        Assert.True(facts.Apply(Info.WorldEvent(Info.GeneratedEvent(2), EventProvenance.PlayerCaused, Info.Set(Visited, false))).IsApplied);
        Assert.Equal(Known.Of(false), facts.Truth(Visited));
    }

    [Fact]
    public void One_event_cannot_change_the_same_proposition_twice()
    {
        Assert.Throws<ArgumentException>(() =>
            Info.WorldEvent(Info.Event("e"), EventProvenance.Authored, Info.Set(Visited, true), Info.Set(Visited, false)));
    }

    [Fact]
    public void Statements_observations_and_beliefs_never_alter_world_facts()
    {
        // Smoke test only. The formal Property 1 is task 2.5.
        var facts = new WorldFacts();
        facts.Apply(Info.WorldEvent(Info.Event("e1"), EventProvenance.Authored, Info.Set(Visited, true)));
        var anna = Info.Person("anna");

        var log = new StatementLog();
        log.Append(Info.Say(1, anna, [Info.No(Visited)], mode: AssertionMode.IntentionallyContraryToBelief));
        var beliefs = new BeliefState(anna);
        beliefs.Add(new BeliefEntry(Info.Entry(Info.No(Visited)), Certainty.High));
        var observation = new Observation(Info.Obs("o1"), anna.Target, [Info.No(Visited)], Info.KnownTime(1), Certainty.Low);

        Assert.Equal(Known.Of(true), facts.Truth(Visited));
        Assert.Single(facts.AppliedEvents);
        Assert.NotNull(observation);
    }

    [Fact]
    public void No_public_member_of_world_facts_accepts_a_statement_or_a_personal_information_type()
    {
        var forbidden = new[]
        {
            typeof(Statement), typeof(StatementLog), typeof(Observation), typeof(KnowledgeState), typeof(BeliefState),
            typeof(KnowledgeEntry), typeof(BeliefEntry), typeof(PniEntry),
        };
        var parameters = typeof(WorldFacts).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .SelectMany(m => m.GetParameters()).Select(p => p.ParameterType);
        Assert.Empty(parameters.Intersect(forbidden));
    }

    [Fact]
    public void An_objective_event_and_a_claimed_event_are_different_types()
    {
        Assert.False(typeof(Statement).IsAssignableFrom(typeof(WorldEvent)));
        Assert.False(typeof(WorldEvent).IsAssignableFrom(typeof(Statement)));
    }
}

public class RelationTests
{
    private static InformationItemId Record(string n) => new(InformationItemKind.Record, EntityIdentity.From(Info.Authored("test:record/" + n)));

    [Fact]
    public void One_item_supports_several_propositions_and_contradicts_another()
    {
        var register = Record("hotel-register");
        var relations = new InformationRelations();
        Assert.Equal(RelationAddOutcome.Added, relations.Add(new(register, Info.Prop("p1"), RelationKind.Supports)));
        Assert.Equal(RelationAddOutcome.Added, relations.Add(new(register, Info.Prop("p2"), RelationKind.Supports)));
        Assert.Equal(RelationAddOutcome.Added, relations.Add(new(register, Info.Prop("p3"), RelationKind.Contradicts)));
        Assert.Equal(RelationAddOutcome.Added, relations.Add(new(register, Info.Prop("p3"), RelationKind.Qualifies)));

        var forItem = relations.ForItem(register);
        Assert.Equal(4, forItem.Count);
        Assert.Equal(2, forItem.Count(r => r.Kind == RelationKind.Supports));
        Assert.Contains(forItem, r => r.Kind == RelationKind.Contradicts && r.Proposition.Equals(Info.Prop("p3")));
    }

    [Fact]
    public void One_proposition_relates_to_many_items_in_either_direction()
    {
        var p = Info.Prop("p1");
        var relations = new InformationRelations();
        relations.Add(new(Record("a"), p, RelationKind.Supports));
        relations.Add(new(Record("b"), p, RelationKind.Contradicts));
        relations.Add(new(InformationItemId.For(Info.Stmt(1)), p, RelationKind.Qualifies));
        Assert.Equal(3, relations.ForProposition(p).Count);
        Assert.Empty(relations.ForProposition(Info.Prop("unrelated")));
    }

    [Fact]
    public void Duplicate_and_self_contradicting_relations_are_rejected_as_values()
    {
        var relations = new InformationRelations();
        var item = Record("a");
        var p = Info.Prop("p1");
        relations.Add(new(item, p, RelationKind.Supports));
        Assert.Equal(RelationAddOutcome.Duplicate, relations.Add(new(item, p, RelationKind.Supports)));
        Assert.Equal(RelationAddOutcome.ConflictsWithExistingRelation, relations.Add(new(item, p, RelationKind.Contradicts)));
        Assert.Single(relations.All);
    }

    [Fact]
    public void The_relation_set_has_no_inference_or_verdict_members()
    {
        var names = typeof(InformationRelations).GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(m => m.Name).ToArray();
        Assert.DoesNotContain(names, n => n.Contains("Infer", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Decisive", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Score", StringComparison.OrdinalIgnoreCase));
    }
}

public class PersonalInformationTests
{
    private static readonly PropositionId Visited = Info.Prop("a-visited-hotel");
    private static readonly Reference<PersonKind> Anna = Info.Person("anna");

    [Fact]
    public void Knowledge_and_belief_are_separate_types_with_separate_state()
    {
        Assert.False(typeof(KnowledgeState).IsAssignableFrom(typeof(BeliefState)));
        Assert.False(typeof(BeliefState).IsAssignableFrom(typeof(KnowledgeState)));

        var knowledge = new KnowledgeState(Anna);
        var beliefs = new BeliefState(Anna);
        beliefs.Add(new BeliefEntry(Info.Entry(Info.Yes(Visited), InformationSourceKind.PublicReport), Certainty.Low));
        Assert.False(knowledge.Holds(Visited));
        Assert.True(beliefs.Holds(Visited));
    }

    [Fact]
    public void A_fact_existing_in_world_facts_grants_no_knowledge()
    {
        var facts = new WorldFacts();
        facts.Apply(Info.WorldEvent(Info.Event("e1"), EventProvenance.Authored, Info.Set(Visited, true)));
        var knowledge = new KnowledgeState(Anna);
        Assert.False(knowledge.Holds(Visited));
        Assert.Empty(knowledge.Entries);
        Assert.Empty(new BeliefState(Anna).Entries);
    }

    [Fact]
    public void No_public_api_of_the_personal_layers_accepts_world_facts_or_a_world_event()
    {
        var banned = new[] { typeof(WorldFacts), typeof(WorldEvent) };
        foreach (var type in new[] { typeof(KnowledgeState), typeof(BeliefState), typeof(KnowledgeEntry), typeof(BeliefEntry), typeof(KnowledgeGrant) })
        {
            var used = type.GetConstructors().Cast<MethodBase>()
                .Concat(type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .SelectMany(m => m.GetParameters()).Select(p => p.ParameterType);
            Assert.Empty(used.Intersect(banned));
        }
    }

    [Fact]
    public void Knowledge_is_granted_only_with_an_explicit_authored_assignment_or_permitted_event()
    {
        var knowledge = new KnowledgeState(Anna);
        knowledge.Grant(Info.Entry(Info.Yes(Visited)), Info.Assigned());
        knowledge.Grant(Info.Entry(Info.Yes(Info.Prop("p2")), InformationSourceKind.Communication), KnowledgeGrant.ByPermittedEvent(Info.Event("told")));
        Assert.Equal(2, knowledge.Entries.Count);
        Assert.Equal(KnowledgeGrantKind.AuthoredAssignment, knowledge.Entries[0].Grant.Kind);
        Assert.Equal(KnowledgeGrantKind.PermittedEvent, knowledge.Entries[1].Grant.Kind);
        Assert.Throws<ArgumentNullException>(() => knowledge.Grant(Info.Entry(Info.Yes(Visited)), null!));
    }

    [Fact]
    public void A_belief_can_contradict_objective_truth_and_the_source_distinguishes_a_newspaper_reader_from_a_witness()
    {
        var facts = new WorldFacts();
        facts.Apply(Info.WorldEvent(Info.Event("e1"), EventProvenance.Authored, Info.Set(Visited, true)));
        var beliefs = new BeliefState(Anna);
        var fromPaper = new InformationEntry(Info.No(Visited), new InformationSource(InformationSourceKind.PublicReport, Info.KnownTime(10)), "Read in the paper.");
        beliefs.Add(new BeliefEntry(fromPaper, Certainty.Medium));

        var believed = beliefs.Current(Visited)!;
        Assert.Equal(Polarity.Denies, believed.Information.Content.Polarity);
        Assert.Equal(Known.Of(true), facts.Truth(Visited));
        Assert.Equal(InformationSourceKind.PublicReport, believed.Information.Source.Kind);
        Assert.Equal(Info.KnownTime(10), believed.Information.Source.ObtainedAt);
    }

    [Fact]
    public void A_later_belief_keeps_the_earlier_one_and_becomes_current()
    {
        var beliefs = new BeliefState(Anna);
        beliefs.Add(new BeliefEntry(Info.Entry(Info.Yes(Visited)), Certainty.Low));
        beliefs.Add(new BeliefEntry(Info.Entry(Info.No(Visited)), Certainty.High));
        Assert.Equal(2, beliefs.For(Visited).Count);
        Assert.Equal(Polarity.Denies, beliefs.Current(Visited)!.Information.Content.Polarity);
    }

    [Fact]
    public void An_observation_may_be_wrong_and_is_stored_independently_of_the_facts()
    {
        var facts = new WorldFacts();
        facts.Apply(Info.WorldEvent(Info.Event("e1"), EventProvenance.Authored, Info.Set(Visited, true)));
        var wrong = new Observation(Info.Obs("o1"), Anna.Target, [Info.No(Visited)], Known.Unknown<TimeKnown>(), Certainty.Low, "Poor light.");
        Assert.Equal(Known.Of(true), facts.Truth(Visited));
        Assert.Equal("Poor light.", wrong.Limitations);
        Assert.Throws<ArgumentException>(() => new Observation(Info.Obs("o2"), Anna.Target, [], Known.Unknown<TimeKnown>(), Certainty.Low));
    }
}

public class StatementLogTests
{
    private static readonly PropositionId Visited = Info.Prop("a-visited-hotel");
    private static readonly Reference<PersonKind> Anna = Info.Person("anna");

    [Fact]
    public void A_correction_keeps_both_statements_and_links_them()
    {
        var log = new StatementLog();
        var first = Info.Say(1, Anna, [Info.No(Visited)], madeAt: 100);
        var correction = Info.Say(2, Anna, [Info.Yes(Visited)], madeAt: 200, supersedes: first.Id);
        Assert.Equal(StatementAppendOutcome.Appended, log.Append(first));
        Assert.Equal(StatementAppendOutcome.Appended, log.Append(correction));

        Assert.Equal([first, correction], log.Entries);
        Assert.Equal(correction, log.SupersededBy(first.Id));
        Assert.Equal(first.Id, log.Find(correction.Id)!.Supersedes);
        Assert.Equal(Polarity.Denies, log.Find(first.Id)!.Content[0].Polarity);
    }

    [Fact]
    public void A_retraction_keeps_the_retracted_statement_and_is_not_standing()
    {
        var log = new StatementLog();
        var first = Info.Say(1, Anna, [Info.Yes(Visited)], madeAt: 100);
        log.Append(first);
        var retraction = Info.Say(2, Anna, [], madeAt: 150, supersedes: first.Id, kind: StatementKind.Retraction);
        Assert.Equal(StatementAppendOutcome.Appended, log.Append(retraction));
        Assert.Equal(2, log.Count);
        Assert.Empty(log.StandingStatementsBy(Anna));
    }

    [Fact]
    public void Supersede_links_form_a_chain_reported_oldest_first_from_any_member()
    {
        var log = new StatementLog();
        var s1 = Info.Say(1, Anna, [Info.No(Visited)], madeAt: 1);
        var s2 = Info.Say(2, Anna, [Info.Yes(Visited)], madeAt: 2, supersedes: s1.Id);
        var s3 = Info.Say(3, Anna, [Info.No(Visited)], madeAt: 3, supersedes: s2.Id);
        foreach (var s in new[] { s1, s2, s3 })
        {
            Assert.Equal(StatementAppendOutcome.Appended, log.Append(s));
        }

        Assert.Equal([s1, s2, s3], log.Chain(s2.Id));
        Assert.Equal([s1, s2, s3], log.Chain(s3.Id));
        Assert.Equal([s3], log.StandingStatementsBy(Anna));
        Assert.Empty(log.Chain(Info.Stmt(99)));
    }

    [Fact]
    public void Invalid_supersede_links_are_rejected_and_leave_the_log_unchanged()
    {
        var log = new StatementLog();
        var s1 = Info.Say(1, Anna, [Info.No(Visited)], madeAt: 100);
        log.Append(s1);

        Assert.Equal(StatementAppendOutcome.DuplicateId, log.Append(s1));
        Assert.Equal(StatementAppendOutcome.SupersededStatementMissing, log.Append(Info.Say(2, Anna, [Info.Yes(Visited)], supersedes: Info.Stmt(77))));
        Assert.Equal(StatementAppendOutcome.SupersededStatementHasOtherSpeaker,
            log.Append(Info.Say(3, Info.Person("bo"), [Info.Yes(Visited)], madeAt: 200, supersedes: s1.Id)));
        Assert.Equal(StatementAppendOutcome.SupersedesLaterStatement,
            log.Append(Info.Say(4, Anna, [Info.Yes(Visited)], madeAt: 50, supersedes: s1.Id)));
        Assert.Equal(StatementAppendOutcome.Appended, log.Append(Info.Say(5, Anna, [Info.Yes(Visited)], madeAt: 200, supersedes: s1.Id)));
        Assert.Equal(StatementAppendOutcome.SupersededStatementAlreadySuperseded,
            log.Append(Info.Say(6, Anna, [Info.No(Visited)], madeAt: 300, supersedes: s1.Id)));
        Assert.Equal(2, log.Count);
    }

    [Fact]
    public void Statement_construction_enforces_retraction_and_omission_shape()
    {
        Assert.Throws<ArgumentException>(() => Info.Say(1, Anna, [], kind: StatementKind.Retraction));
        Assert.Throws<ArgumentException>(() => Info.Say(1, Anna, [Info.Yes(Visited)], supersedes: Info.Stmt(9), kind: StatementKind.Retraction));
        Assert.Throws<ArgumentException>(() => Info.Say(1, Anna, [], mode: AssertionMode.Belief));
        Assert.Throws<ArgumentException>(() => Info.Say(1, Anna, [Info.Yes(Visited)], mode: AssertionMode.Omission));
        Assert.Throws<ArgumentException>(() => Info.Say(1, Anna, [Info.Yes(Visited)], supersedes: Info.Stmt(1)));
        Assert.NotNull(Info.Say(1, Anna, [], mode: AssertionMode.Omission));
    }

    [Fact]
    public void The_log_is_append_only_with_no_mutating_members()
    {
        var names = typeof(StatementLog).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(m => m.Name).ToArray();
        string[] forbidden = ["Remove", "Delete", "Clear", "Insert", "Update", "Replace", "Edit", "Set", "Remove"];
        Assert.DoesNotContain(names, n => forbidden.Any(f => n.StartsWith(f, StringComparison.Ordinal)));
        Assert.DoesNotContain(typeof(StatementLog).GetProperties(BindingFlags.Public | BindingFlags.Instance), p => p.SetMethod?.IsPublic == true);

        var log = new StatementLog();
        log.Append(Info.Say(1, Anna, [Info.Yes(Visited)]));
        Assert.True(((System.Collections.IList)log.Entries).IsReadOnly);
        Assert.Throws<NotSupportedException>(() => ((IList<Statement>)log.Entries).Clear());
        Assert.Equal(1, log.Count);
    }

    [Fact]
    public void Property_appending_any_sequence_preserves_every_earlier_entry_in_order()
    {
        Gen.Int[1, 8].Sample(count =>
        {
            var log = new StatementLog();
            var appended = new List<Statement>();
            for (var i = 1; i <= count; i++)
            {
                var statement = Info.Say(i, i % 2 == 0 ? Anna : Info.Person("bo"), [i % 3 == 0 ? Info.No(Visited) : Info.Yes(Visited)], madeAt: i);
                log.Append(statement);
                appended.Add(statement);
                if (!log.Entries.SequenceEqual(appended))
                {
                    return false;
                }
            }

            return log.Count == count;
        });
    }

    [Fact]
    public void Appending_a_statement_never_touches_facts_and_the_assertion_mode_is_marked_internal()
    {
        var facts = new WorldFacts();
        facts.Apply(Info.WorldEvent(Info.Event("e1"), EventProvenance.Authored, Info.Set(Visited, true)));
        new StatementLog().Append(Info.Say(1, Anna, [Info.No(Visited)], mode: AssertionMode.IntentionallyContraryToBelief));
        Assert.Equal(Known.Of(true), facts.Truth(Visited));

        Assert.NotNull(typeof(Statement).GetProperty(nameof(Statement.AssertionMode))!.GetCustomAttribute<NotForPlayerProjectionAttribute>());
        Assert.NotNull(typeof(Statement).GetProperty(nameof(Statement.PermittedBy))!.GetCustomAttribute<NotForPlayerProjectionAttribute>());
        Assert.NotNull(typeof(PniEntry).GetCustomAttribute<NotForPlayerProjectionAttribute>());
    }
}

public class InformationLayerBoundaryTests
{
    [Fact]
    public void No_information_type_stores_an_interpretation_on_the_players_behalf()
    {
        // R9.6. Acquisition is task 2.20. No type in this layer has a field for what the Player concludes.
        var members = typeof(Known).Assembly.GetTypes()
            .Where(t => t.Namespace == "StadensFall.Core.Information")
            .SelectMany(t => t.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Select(m => m.Name);
        Assert.DoesNotContain(members, n =>
            n.Contains("Interpretation", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Conclusion", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void The_five_layers_are_distinct_types_without_inheritance_between_them()
    {
        Type[] layers = [typeof(WorldFacts), typeof(KnowledgeState), typeof(BeliefState), typeof(PermittedNarrativeInformation), typeof(StatementLog)];
        foreach (var a in layers)
        {
            Assert.Equal(typeof(object), a.BaseType);
            foreach (var b in layers.Where(b => b != a))
            {
                Assert.False(a.IsAssignableFrom(b));
            }
        }
    }

    [Fact]
    public void Minimal_time_types_match_the_design_sketch()
    {
        Assert.Equal(["Milliseconds"], typeof(WorldInstant).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name));
        Assert.Equal(typeof(long), typeof(WorldInstant).GetProperty("Milliseconds")!.PropertyType);
        Assert.Equal(["Earliest", "Latest"], typeof(TimeKnown).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name));
        Assert.True(new WorldInstant(1) < new WorldInstant(2));
    }
}
