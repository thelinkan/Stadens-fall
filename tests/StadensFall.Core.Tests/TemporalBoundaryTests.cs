using System.Reflection;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.9 follow-up B, Owner decision 2027-01-01 (R11.13 to R11.15, Property 48): the temporal semantic boundary. A statement about the past keeps the time the described fact applied, the time
/// the person acquired the information and the time the person made the statement apart. A question that names a period is resolved against the period of the person's OWN entries and
/// holdings, never against objective history. Approximate and unknown periods stay distinct, no nearest value is substituted, and whatever needs a gameplay decision fails closed.
/// </summary>
public sealed class TemporalBoundaryTests
{
    private static readonly PropositionId Job = Info.Prop("t-job");
    private static readonly Reference<PersonKind> Anna = Info.Person("t-anna");

    private static Known<TimeInterval> Span(long from, long to) => M02.Asked(from, to);

    private static IntervieweeHoldings Person(
        Known<TimeInterval>? held,
        Known<TimeInterval>? entry,
        AssertionMode mode = AssertionMode.Report,
        DisclosurePermission permission = DisclosurePermission.Disclose,
        long obtainedAt = 77,
        bool belief = false)
    {
        var knowledge = new KnowledgeState(Anna);
        var beliefs = new BeliefState(Anna);
        var information = new InformationEntry(Info.Yes(Job), new InformationSource(InformationSourceKind.Communication, Info.KnownTime(obtainedAt)), appliesDuring: held);
        if (belief)
        {
            beliefs.Add(new BeliefEntry(information, Certainty.Low));
        }
        else
        {
            knowledge.Grant(information, Info.Assigned());
        }

        var pni = new PermittedNarrativeInformation();
        Assert.True(pni.Add(new PniEntry(
            new PniEntryId(Info.Authored("test:pni/t-job")),
            Anna,
            Job,
            permission == DisclosurePermission.Withhold ? AssertionMode.Omission : mode,
            permission,
            PniAuthorship.AuthoredByMystery,
            permission == DisclosurePermission.Withhold ? [] : [Info.Yes(Job)],
            appliesDuring: entry)));
        return new IntervieweeHoldings(new PersonProfile(Anna.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced), knowledge, beliefs, [], new StatementLog(), pni);
    }

    private static string Plan(IntervieweeHoldings holdings, Known<TimeInterval>? asked) => M02.Canon(ResponsePlanner.PlanTopic(holdings, Job, null, asked));

    // ---- the relation ----

    [Fact]
    public void The_relation_decides_only_exact_against_exact_and_everything_else_is_not_decided()
    {
        Assert.Equal(PeriodRelation.NotQualified, PeriodOfReference.Relate(null, Span(0, 10)));
        Assert.Equal(PeriodRelation.NotQualified, PeriodOfReference.Relate(Known.Unknown<TimeInterval>(), Span(0, 10)));
        Assert.Equal(PeriodRelation.Covers, PeriodOfReference.Relate(Span(2, 5), Span(0, 10)));
        Assert.Equal(PeriodRelation.Covers, PeriodOfReference.Relate(Span(0, 10), Span(0, 10)));
        Assert.Equal(PeriodRelation.Disjoint, PeriodOfReference.Relate(Span(10, 20), Span(0, 10)));
        Assert.Equal(PeriodRelation.Disjoint, PeriodOfReference.Relate(Span(30, 40), Span(0, 10)));
        Assert.Equal(PeriodRelation.PartialOverlap, PeriodOfReference.Relate(Span(5, 15), Span(0, 10)));
        Assert.Equal(PeriodRelation.PartialOverlap, PeriodOfReference.Relate(Span(0, 11), Span(0, 10)));

        var approximate = Known.Approximately(Approximation<TimeInterval>.Described("vid åttatiden"));
        Assert.Equal(PeriodRelation.Undetermined, PeriodOfReference.Relate(Span(2, 5), approximate));
        Assert.Equal(PeriodRelation.Undetermined, PeriodOfReference.Relate(Span(2, 5), Known.Unknown<TimeInterval>()));
        Assert.Equal(PeriodRelation.Undetermined, PeriodOfReference.Relate(Span(2, 5), Known.Absent<TimeInterval>()));
        Assert.Equal(PeriodRelation.Undetermined, PeriodOfReference.Relate(Span(2, 5), null));
        Assert.Equal(PeriodRelation.Undetermined, PeriodOfReference.Relate(approximate, Span(0, 10)));
        Assert.Equal(PeriodRelation.Undetermined, PeriodOfReference.Relate(Known.Absent<TimeInterval>(), Span(0, 10)));
    }

    [Fact]
    public void An_open_ended_held_period_covers_what_lies_inside_it_and_an_open_asked_period_needs_an_open_held_period()
    {
        var since = Known.Of(TimeInterval.StartingAt(new WorldInstant(100)));
        var until = Known.Of(TimeInterval.EndingBefore(new WorldInstant(100)));
        Assert.Equal(PeriodRelation.Covers, PeriodOfReference.Relate(Span(150, 160), since));
        Assert.Equal(PeriodRelation.PartialOverlap, PeriodOfReference.Relate(Span(90, 160), since));
        Assert.Equal(PeriodRelation.Disjoint, PeriodOfReference.Relate(Span(10, 20), since));
        Assert.Equal(PeriodRelation.Covers, PeriodOfReference.Relate(Span(10, 20), until));
        Assert.Equal(PeriodRelation.PartialOverlap, PeriodOfReference.Relate(since, Span(0, 1000)));
        Assert.Equal(PeriodRelation.Covers, PeriodOfReference.Relate(since, Known.Of(TimeInterval.StartingAt(new WorldInstant(50)))));
    }

    // ---- the three times ----

    [Fact]
    public void The_time_a_fact_applied_the_time_it_was_acquired_and_the_time_it_was_said_are_three_separate_values()
    {
        var holdings = Person(Span(100, 200), Span(100, 200), obtainedAt: 777);
        var assert = Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(holdings, Job, null, Span(120, 130)));
        var basis = Assert.Single(assert.Basis);

        Assert.Equal("[100,200)", M02.PeriodText(basis.AppliesDuring));
        Assert.Equal("@777", M02.TimeText(basis.AcquiredAt));

        // The statement that is later recorded has its own time made and its own claimed time. Neither equals the other two.
        var statement = new Statement(Info.Stmt(1), Anna, StatementKind.Assertion, [Info.Yes(Job)], Info.KnownTime(150), new WorldInstant(9000), Certainty.Medium, AssertionMode.Report);
        Assert.Equal(new WorldInstant(9000), statement.TimeMade);
        Assert.NotEqual(statement.TimeMade, basis.AcquiredAt is Known<TimeKnown>.Exact e ? e.Item.Earliest : default);
        Assert.Equal(KnownState.Known, statement.TimeClaimed.State);
    }

    [Fact]
    public void A_belief_keeps_its_own_period_and_its_uncertainty()
    {
        var holdings = Person(Span(100, 200), Span(100, 200), AssertionMode.Belief, belief: true);
        var assert = Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(holdings, Job, null, Span(100, 200)));
        var basis = Assert.Single(assert.Basis);

        Assert.Equal(HeldAs.Belief, basis.HeldAs);
        Assert.Equal(Certainty.Low, basis.HeldCertainty);
        Assert.Equal("[100,200)", M02.PeriodText(basis.AppliesDuring));
    }

    // ---- resolving a question that names a period ----

    [Fact]
    public void A_period_inside_the_held_period_is_answered_from_the_holding_whatever_the_date_and_needs_no_topic_per_date()
    {
        var holdings = Person(Span(100, 200), Span(100, 200));
        foreach (var (from, to) in new[] { (100L, 200L), (100L, 101L), (199L, 200L), (120L, 130L), (150L, 151L) })
        {
            Assert.StartsWith("assert|", Plan(holdings, Span(from, to)));
        }
    }

    [Fact]
    public void A_disjoint_period_is_nothing_to_tell_and_no_history_is_invented_or_substituted()
    {
        var holdings = Person(Span(100, 200), Span(100, 200));

        Assert.Equal("nothing", Plan(holdings, Span(300, 400)));
        Assert.Equal("nothing", Plan(holdings, Span(200, 210)));
        Assert.Equal("nothing", Plan(holdings, Span(0, 100)));
    }

    [Fact]
    public void A_partial_overlap_fails_closed_and_substitutes_neither_the_held_period_nor_a_smaller_one()
    {
        var holdings = Person(Span(100, 200), Span(100, 200));

        Assert.Equal("nocontent:PeriodNotResolved", Plan(holdings, Span(150, 250)));
        Assert.Equal("nocontent:PeriodNotResolved", Plan(holdings, Span(50, 150)));
        var topic = ResponsePlanner.PlanTopicDetailed(holdings, Job, null, Span(150, 250));
        var diagnostic = Assert.Single(topic.Diagnostics);
        Assert.Equal(PlanDiagnosticKind.PeriodNotResolved, diagnostic.Kind);
    }

    [Fact]
    public void An_approximate_or_unknown_period_of_what_is_held_is_never_treated_as_an_interval()
    {
        var approximate = Known.Approximately(Approximation<TimeInterval>.Described("vid åttatiden"));

        Assert.Equal("nocontent:PeriodNotResolved", Plan(Person(approximate, approximate), Span(100, 200)));
        Assert.Equal("nocontent:PeriodNotResolved", Plan(Person(Known.Unknown<TimeInterval>(), Known.Unknown<TimeInterval>()), Span(100, 200)));
        Assert.Equal("nocontent:PeriodNotResolved", Plan(Person(Span(100, 200), approximate), Span(120, 130)));
    }

    [Fact]
    public void A_holding_whose_period_does_not_cover_the_period_blocks_an_entry_that_does()
    {
        // The entry is about [100,200) but the person only holds something about [100,150): the answer about [100,200) cannot be resolved from the holding.
        Assert.Equal("nocontent:PeriodNotResolved", Plan(Person(Span(100, 150), Span(100, 200)), Span(100, 200)));
        Assert.Equal("nocontent:PeriodNotResolved", Plan(Person(null, Span(100, 200)), Span(100, 200)));
        Assert.StartsWith("assert|", Plan(Person(Span(100, 150), Span(100, 200)), Span(110, 140)));
    }

    [Fact]
    public void Content_that_names_no_period_fails_closed_for_a_question_that_names_one_and_is_unchanged_otherwise()
    {
        var unqualified = Person(null, null);

        Assert.Equal("nocontent:PeriodNotResolved", Plan(unqualified, Span(100, 200)));
        Assert.StartsWith("assert|", Plan(unqualified, null));
        Assert.Equal(Plan(unqualified, null), Plan(unqualified, Known.Unknown<TimeInterval>()));
    }

    [Fact]
    public void An_unknown_asked_period_answers_from_what_the_person_holds_and_keeps_the_period_of_what_is_held()
    {
        var holdings = Person(Span(100, 200), Span(100, 200));
        var assert = Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(holdings, Job, null, Known.Unknown<TimeInterval>()));

        Assert.Equal("[100,200)", M02.PeriodText(Assert.Single(assert.Basis).AppliesDuring));
        Assert.Equal(Plan(holdings, null), Plan(holdings, Known.Unknown<TimeInterval>()));
    }

    [Fact]
    public void A_withhold_applies_unless_its_period_is_disjoint()
    {
        var withheld = Person(Span(100, 200), Span(100, 200), permission: DisclosurePermission.Withhold);
        Assert.Equal("avoid:AuthoredWithhold", Plan(withheld, Span(120, 130)));
        Assert.Equal("avoid:AuthoredWithhold", Plan(withheld, Span(150, 250)));
        Assert.Equal("nothing", Plan(withheld, Span(300, 400)));

        var periodless = Person(Span(100, 200), null, permission: DisclosurePermission.Withhold);
        Assert.Equal("avoid:AuthoredWithhold", Plan(periodless, Span(300, 400)));
    }

    [Fact]
    public void Two_entries_of_other_periods_never_answer_a_period_between_them()
    {
        var knowledge = new KnowledgeState(Anna);
        var pni = new PermittedNarrativeInformation();
        foreach (var (name, from, to) in new[] { ("a", 0L, 10L), ("b", 20L, 30L) })
        {
            knowledge.Grant(new InformationEntry(Info.Yes(Job), new InformationSource(InformationSourceKind.Communication, Info.KnownTime(1)), appliesDuring: Span(from, to)), Info.Assigned());
            Assert.True(pni.Add(new PniEntry(new PniEntryId(Info.Authored($"test:pni/t-{name}")), Anna, Job, AssertionMode.Report, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(Job)], appliesDuring: Span(from, to))));
        }

        var holdings = new IntervieweeHoldings(new PersonProfile(Anna.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced), knowledge, new BeliefState(Anna), [], new StatementLog(), pni);

        Assert.Equal("nothing", Plan(holdings, Span(12, 18)));
    }

    [Fact]
    public void The_period_does_not_change_anything_the_person_holds_or_has_said()
    {
        var holdings = Person(Span(100, 200), Span(100, 200));
        var before = (holdings.Knowledge.Entries.Count, holdings.Beliefs.Entries.Count, holdings.Statements.Count);
        _ = Plan(holdings, Span(150, 250));
        _ = Plan(holdings, Span(120, 130));

        Assert.Equal(before, (holdings.Knowledge.Entries.Count, holdings.Beliefs.Entries.Count, holdings.Statements.Count));
    }

    [Fact]
    public void Plan_uses_the_period_of_the_topic_selection()
    {
        var holdings = Person(Span(100, 200), Span(100, 200));
        var interpretation = new ValidatedInterpretation("text", [new QuestionUnit(0, "Vad gjorde hon då?", UnitIntent.Question, [], "då", null, null), new QuestionUnit(1, "Och före det?", UnitIntent.Question, [], "före", null, null)]);

        var plan = ResponsePlanner.Plan(holdings, interpretation, [new TopicSelection(0, Job, Span(120, 130)), new TopicSelection(1, Job, Span(300, 400))]);

        Assert.StartsWith("assert|", M02.Canon(plan.Units[0].Meaning));
        Assert.Equal("nothing", M02.Canon(plan.Units[1].Meaning));
    }

    // ---- nothing reaches the objective as-of store, and the model sees nothing of it ----

    private static readonly Type[] AsOfStore = [typeof(History<>), typeof(Dated<>), typeof(SemanticAttributeHistories), typeof(SemanticAttributes), typeof(Source), typeof(CaptureArea), typeof(InvestigationState), typeof(WorldFacts)];

    private static IEnumerable<Type> MemberTypes(Type type)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var property in type.GetProperties(all))
        {
            yield return property.PropertyType;
        }

        foreach (var field in type.GetFields(all))
        {
            yield return field.FieldType;
        }

        foreach (var method in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)))
        {
            foreach (var parameter in method.GetParameters())
            {
                yield return parameter.ParameterType;
            }

            if (method is MethodInfo info)
            {
                yield return info.ReturnType;
            }
        }
    }

    private static IEnumerable<Type> Flatten(Type type)
    {
        yield return type;
        if (type.HasElementType && type.GetElementType() is { } element)
        {
            foreach (var inner in Flatten(element))
            {
                yield return inner;
            }
        }

        if (type.IsGenericType)
        {
            yield return type.GetGenericTypeDefinition();
            foreach (var argument in type.GetGenericArguments().SelectMany(Flatten))
            {
                yield return argument;
            }
        }
    }

    private static bool Reaches(Type start, Func<Type, bool> target)
    {
        var seen = new HashSet<Type>();
        var queue = new Queue<Type>([start]);
        while (queue.Count > 0)
        {
            var type = queue.Dequeue();
            if (!seen.Add(type))
            {
                continue;
            }

            foreach (var member in MemberTypes(type).SelectMany(Flatten))
            {
                if (target(member))
                {
                    return true;
                }

                if (member.Namespace?.StartsWith("StadensFall.Core", StringComparison.Ordinal) == true)
                {
                    queue.Enqueue(member);
                }
            }
        }

        return false;
    }

    [Fact]
    public void No_type_of_the_temporal_boundary_or_of_open_questions_reaches_the_objective_as_of_store()
    {
        Type[] boundary = [typeof(PeriodOfReference), typeof(OpenQuestionPlanner), typeof(OpenQuestionScope), typeof(OpenQuestionScopes), typeof(OpenQuestionPlan), typeof(OpenQuestionPart), typeof(TopicSelection), typeof(AssertionBasis), typeof(InformationEntry), typeof(PniEntry), typeof(ResponsePlanner), typeof(IntervieweeHoldings)];

        Assert.All(boundary, type => Assert.False(Reaches(type, t => AsOfStore.Contains(t) || (t.IsGenericType && AsOfStore.Contains(t.GetGenericTypeDefinition()))), type.Name));
    }

    [Fact]
    public void The_reachability_walk_is_real()
    {
        Assert.True(Reaches(typeof(InterpretationContext), t => t == typeof(InvestigationState)));
    }

    [Fact]
    public void No_interpretation_type_has_a_period_an_open_question_scope_or_an_open_plan()
    {
        Type[] interpretation = [typeof(InterpretationContext), typeof(InterpretationValidator), typeof(ProposedInterpretation), typeof(ProposedUnit), typeof(ProposedReference), typeof(ContextEntry), typeof(KnownEntity)];
        Type[] hidden = [typeof(OpenQuestionScope), typeof(OpenQuestionScopes), typeof(OpenQuestionPlan), typeof(OpenQuestionPart), typeof(OpenQuestionPlanner), typeof(TopicSelection), typeof(PeriodOfReference)];

        Assert.DoesNotContain(interpretation.SelectMany(MemberTypes).SelectMany(Flatten), hidden.Contains);
    }

    [Fact]
    public void The_new_internal_types_are_not_for_player_projection_and_carry_no_score_or_rank()
    {
        Type[] internalTypes = [typeof(OpenQuestionScope), typeof(OpenQuestionScopes), typeof(OpenQuestionPart), typeof(OpenQuestionPlan)];

        Assert.All(internalTypes, t => Assert.NotNull(t.GetCustomAttribute<NotForPlayerProjectionAttribute>()));
        var properties = internalTypes.SelectMany(t => t.GetProperties()).Where(p => p.DeclaringType != typeof(object) && p.Name != "EqualityContract");
        Assert.DoesNotContain(properties, p => p.PropertyType == typeof(int) || p.PropertyType == typeof(double) || p.PropertyType == typeof(decimal) || p.Name.Contains("Rank", StringComparison.Ordinal) || p.Name.Contains("Score", StringComparison.Ordinal) || p.Name.Contains("Relevance", StringComparison.Ordinal));
    }
}
