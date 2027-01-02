using System.Reflection;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.12 (Owner decision 2027-01-01, contracts 3.13): the closed typed disclosure-condition language, its evaluation against what was actually presented to one person, the capture coverage
/// of a record, and the explicit <c>replaces</c> of an account. **Validates: Requirements R39.3, R39.4, R39.5, R39.6, R39.7, R9.12.** The seed-driven property is <c>PerceivedEvidencePropertyTests</c>. The
/// end-to-end recording through <c>GameSession</c> is in the Application tests.
/// </summary>
public sealed class PerceivedEvidenceTests
{
    private static readonly PropositionId Evening = Info.Prop("kvallen-den-7-mars");
    private static readonly PropositionId Home = Info.Prop("hemma-hela-kvallen");
    private static readonly PropositionId Registered = Info.Prop("registrerade-sig");
    private static readonly PropositionId DidIt = Info.Prop("gjorde-det");
    private static readonly AuthoredId Cover = Info.Authored("test:cover/hemma");

    /// <summary>
    /// Ragnar: a lie (at home), a partial admission that REPLACES the lie once page 1 was presented, and a full confession that REPLACES the admission once the knife was presented (and the admission
    /// was made). Each is a separate entry.
    /// </summary>
    private sealed class Ragnar
    {
        public Ragnar(bool withConfession = true)
        {
            Person = new Witness("ragnar").Knows(Info.Yes(Registered)).Knows(Info.Yes(DidIt));
            Lie = Person.Adds("o", Evening, AssertionMode.IntentionallyContraryToBelief, [Info.Yes(Home)], contraryTo: [Registered], exemption: Cover);
            Partial = Person.Adds("n1", Evening, AssertionMode.Observation, [Info.Yes(Registered)], EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1), replaces: Lie);
            if (withConfession)
            {
                Full = Person.Adds("n2", Evening, AssertionMode.Observation, [Info.Yes(DidIt)], DisclosureCondition.Conjunction(EvidenceWorld.Shown(EvidenceWorld.Knife), new DisclosureCondition.PriorStatement(Partial.Id)), replaces: Partial);
            }
        }

        public Witness Person { get; }

        public PniEntry Lie { get; }

        public PniEntry Partial { get; }

        public PniEntry? Full { get; }

        public Reference<PersonKind> Reference => Person.Reference;
    }

    private static string Plan(Witness person, EvidenceWorld world, IEnumerable<EventId>? occurred = null, PropositionId? topic = null)
    {
        var holdings = person.Holdings(occurred);
        return Describe(ResponsePlanner.PlanTopic(holdings, topic ?? Evening, new TypedConditionEvaluator(holdings, world.State)));
    }

    private static string Ids(IEnumerable<PniEntryId> ids) => string.Join(",", ids.Select(i => i.ToString().Split('/')[^1]).Order(StringComparer.Ordinal));

    private static string Kinds(IEnumerable<ConditionProblem> problems) => string.Join(",", problems);

    private static string Describe(ResponseMeaning meaning) => meaning switch
    {
        ResponseMeaning.Assert a => "assert:" + string.Join('+', a.Entries.Select(e => e.ToString().Split('/')[^1])),
        ResponseMeaning.Avoid v => "avoid:" + v.Reason,
        ResponseMeaning.NoContent n => "nocontent:" + n.Reason,
        ResponseMeaning.HasNothingToTell => "nothing",
        _ => meaning.GetType().Name,
    };

    private static ConditionOutcome Evaluate(Witness person, EvidenceWorld world, DisclosureCondition condition, IEnumerable<EventId>? occurred = null)
    {
        var holdings = person.Holdings(occurred);
        var entry = new PniEntry(new PniEntryId(Info.Authored("test:pni/probe")), person.Reference, Evening, AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(Registered)], condition);
        return new TypedConditionEvaluator(holdings, world.State).Evaluate(entry);
    }

    // ==== the language ==========================================================================================================================

    [Fact]
    public void The_language_is_closed_has_no_count_threshold_score_or_free_text_and_is_bounded()
    {
        var forms = typeof(DisclosureCondition).GetNestedTypes().Where(t => t.BaseType == typeof(DisclosureCondition)).Select(t => t.Name).Order().ToArray();
        Assert.Equal(["AllOf", "AnyOf", "EventOccurred", "PresentedEvidence", "PresentedStatement", "PriorStatement", "Unevaluable"], forms);

        // No member of any form is a number (no count, threshold or score), a string (no expression or free text) or a delegate (no code).
        foreach (var form in typeof(DisclosureCondition).GetNestedTypes().Where(t => t.BaseType == typeof(DisclosureCondition)).Where(t => t.Name != "Unevaluable"))
        {
            foreach (var property in form.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.DeclaringType == form))
            {
                Assert.False(property.PropertyType.IsPrimitive || property.PropertyType == typeof(string) || typeof(Delegate).IsAssignableFrom(property.PropertyType), $"{form.Name}.{property.Name}");
            }
        }

        Assert.Equal(3, DisclosureCondition.MaxDepth);
        Assert.Equal(16, DisclosureCondition.MaxNodes);
        Assert.Equal(8, DisclosureCondition.MaxOperands);
    }

    [Fact]
    public void The_evaluator_has_no_cooperation_mood_prosecutor_or_count_input()
    {
        var parameters = typeof(TypedConditionEvaluator).GetConstructors().Single().GetParameters().Select(p => p.ParameterType).ToArray();
        Assert.Equal([typeof(IntervieweeHoldings), typeof(InvestigationState)], parameters);

        // The reachable types of the inputs never include the interpersonal state (cooperation, trust, mood) or the prosecutor's evidence rules.
        var reachable = new HashSet<Type>();
        void Visit(Type type)
        {
            if (!reachable.Add(type))
            {
                return;
            }

            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                var referenced = member switch
                {
                    PropertyInfo p => [p.PropertyType],
                    MethodInfo m => m.GetParameters().Select(x => x.ParameterType).Append(m.ReturnType).ToArray(),
                    FieldInfo f => [f.FieldType],
                    _ => [],
                };
                foreach (var t in referenced.SelectMany(Unwrap).Where(t => t.Namespace?.StartsWith("StadensFall.Core", StringComparison.Ordinal) == true))
                {
                    Visit(t);
                }
            }
        }

        foreach (var root in parameters)
        {
            Visit(root);
        }

        Assert.DoesNotContain(reachable, t => t.Name is "InterpersonalState" or "InterpersonalStates" or "InterpersonalScale" or "ApproachTable" or "ScenarioRules" or "CaseEvaluator" or "EvidenceItem" or "HeardClaims");

        static IEnumerable<Type> Unwrap(Type type) => type.IsGenericType ? type.GetGenericArguments().SelectMany(Unwrap).Append(type.GetGenericTypeDefinition()) : type.HasElementType ? Unwrap(type.GetElementType()!) : [type];
    }

    [Fact]
    public void A_condition_outside_the_limits_reports_each_problem_and_a_condition_within_them_reports_none()
    {
        var leaf = EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1);
        var other = EvidenceWorld.Shown(EvidenceWorld.Knife);
        Assert.Empty(leaf.Problems());
        Assert.Empty(DisclosureCondition.Conjunction(leaf, other).Problems());
        Assert.Empty(DisclosureCondition.Alternative(DisclosureCondition.Conjunction(leaf, other), DisclosureCondition.Conjunction(other, EvidenceWorld.Shown(EvidenceWorld.Letter))).Problems());

        Assert.Equal("TooFewOperands", Kinds(DisclosureCondition.Conjunction(leaf).Problems()));
        Assert.Equal("DuplicateOperand", Kinds(DisclosureCondition.Conjunction(leaf, leaf).Problems()));

        var deep = DisclosureCondition.Conjunction(DisclosureCondition.Alternative(DisclosureCondition.Conjunction(leaf, other), other), leaf);
        Assert.Contains(ConditionProblem.TooDeep, deep.Problems());

        var many = DisclosureCondition.Conjunction([.. Enumerable.Range(0, 9).Select(i => (DisclosureCondition)new DisclosureCondition.EventOccurred(Info.Event("e" + i)))]);
        Assert.Contains(ConditionProblem.TooManyOperands, many.Problems());

        var large = DisclosureCondition.Conjunction(
            DisclosureCondition.Alternative(Enumerable.Range(0, 6).Select(i => (DisclosureCondition)new DisclosureCondition.EventOccurred(Info.Event("a" + i))).ToArray()),
            DisclosureCondition.Alternative(Enumerable.Range(0, 6).Select(i => (DisclosureCondition)new DisclosureCondition.EventOccurred(Info.Event("b" + i))).ToArray()),
            DisclosureCondition.Alternative(Enumerable.Range(0, 6).Select(i => (DisclosureCondition)new DisclosureCondition.EventOccurred(Info.Event("c" + i))).ToArray()));
        Assert.Contains(ConditionProblem.TooLarge, large.Problems());
    }

    [Fact]
    public void The_entries_that_a_condition_mentions_are_those_of_a_prior_and_of_a_presented_statement_anywhere_in_it()
    {
        var a = new PniEntryId(Info.Authored("test:pni/a"));
        var b = new PniEntryId(Info.Authored("test:pni/b"));
        var shown = EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1);
        Assert.Equal("a", Ids(new DisclosureCondition.PriorStatement(a).MentionedPriors()));
        Assert.Equal("b", Ids(new DisclosureCondition.PresentedStatement(b).MentionedPriors()));
        Assert.Equal("a,b", Ids(DisclosureCondition.Alternative(DisclosureCondition.Conjunction(shown, new DisclosureCondition.PriorStatement(a)), new DisclosureCondition.PresentedStatement(b)).MentionedPriors()));
        Assert.Empty(shown.MentionedPriors());
        Assert.Empty(new DisclosureCondition.EventOccurred(Info.Event("e")).MentionedPriors());
    }

    // ==== evidence: strong versus weak, repeats, captures, unpresented ==========================================================================

    [Fact]
    public void Only_the_authored_decisive_record_satisfies_and_several_weak_records_never_do_by_count()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar();
        var decisive = EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1);

        // Every other record that exists is presented: page 2, the letter, the knife, the receipt, and the letter again. None of them is what the condition names.
        foreach (var weak in new[]
        {
            world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page2), world.Acquire(EvidenceWorld.Letter, AcquisitionMethod.Copy),
            world.Acquire(EvidenceWorld.Knife, AcquisitionMethod.Photograph), world.Acquire(EvidenceWorld.Receipt, AcquisitionMethod.Copy), world.Acquire(EvidenceWorld.Letter, AcquisitionMethod.Photograph),
        })
        {
            world.Present(weak, ragnar.Reference);
            Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, decisive));
        }

        Assert.Equal(5, world.State.Presentations.Count);
        world.Present(world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1), ragnar.Reference);
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, decisive));
    }

    [Fact]
    public void Presenting_the_same_record_or_another_capture_of_the_same_evidence_again_has_no_further_effect()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar();
        var first = world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1);
        var second = world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1);
        var both = DisclosureCondition.Conjunction(EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1), EvidenceWorld.Shown(EvidenceWorld.Knife));

        for (var i = 0; i < 4; i++)
        {
            world.Present(first, ragnar.Reference);
            world.Present(second, ragnar.Reference);
        }

        // Eight presentations of the same evidence are still one satisfied part. They never stand in for the other part of an explicit combination.
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1)));
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, both));
        world.Present(world.Acquire(EvidenceWorld.Knife, AcquisitionMethod.Secure), ragnar.Reference);
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, both));
    }

    [Fact]
    public void A_capture_that_omits_the_required_part_does_not_satisfy_and_the_complete_one_does()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar();
        var page1 = EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1);
        var whole = EvidenceWorld.Shown(EvidenceWorld.Book);

        // Page 2 only: another capture of the SAME source that omits page 1 does not stand in for it. It is not the whole book either.
        world.Present(world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page2), ragnar.Reference);
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, page1));
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, whole));

        // A whole capture of the book preserved page 1 (the book had that area when it was captured), so it satisfies both.
        world.Present(world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Copy), ragnar.Reference);
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, page1));
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, whole));

        // A condition that names the whole capture is not satisfied by a single page, and the page that it does name is satisfied only by that page.
        var other = new EvidenceWorld();
        var siv = new Witness("siv");
        other.Present(other.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1), siv.Reference);
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(siv, other, whole));
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(siv, other, page1));
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(siv, other, EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page2)));
    }

    [Fact]
    public void Held_but_unpresented_evidence_a_note_a_statement_and_a_presentation_to_another_person_satisfy_nothing()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar();
        var siv = new Witness("siv");
        var page1 = EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1);
        var record = world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1);

        // Acquired, linked by a note, mentioned in a presented STATEMENT, presented to somebody else: none of it is a presentation of the record to Ragnar.
        Assert.Equal(NoteOutcome.Done, world.State.AddNote(new NoteId(EntityIdentity.From(new GeneratedId(CareerId.Parse("0123456789abcdef0123456789abcdef").Value, 900))), "Sida 1 visar honom", [record]));
        world.State.RecordStatementPresentation(Info.Stmt(1), ragnar.Reference, EvidenceWorld.Now);
        world.Present(record, siv.Reference);
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, page1));
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(siv, world, page1));

        world.Present(record, ragnar.Reference);
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, page1));
    }

    [Fact]
    public void A_presentation_of_another_case_never_counts_because_presentations_belong_to_the_investigation_state_of_the_case()
    {
        var caseOne = new EvidenceWorld();
        var caseTwo = new EvidenceWorld();
        var ragnar = new Witness("ragnar");
        var page1 = EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1);
        caseOne.Present(caseOne.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1), ragnar.Reference);
        caseTwo.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1);

        // The same person, the same kind of record and an identical acquisition in another Case: only the presentation of THIS Case's own investigation state is read.
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar, caseOne, page1));
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar, caseTwo, page1));

        // Within a Case the presentation stays satisfied across separate encounters: the evaluator is stateless over the log, so evaluating again after other presentations gives the same answer.
        caseOne.Present(caseOne.Acquire(EvidenceWorld.Letter, AcquisitionMethod.Copy), ragnar.Reference);
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar, caseOne, page1));
    }

    // ==== capture coverage ======================================================================================================================

    private static readonly EntityId Ledger = EntityId.Authored(EntityKind.Record, Info.Authored("test:record/kassabok"));
    private static readonly CaptureAreaId AreaA = new(Info.Authored("test:area/a"));
    private static readonly CaptureAreaId AreaB = new(Info.Authored("test:area/b"));
    private static readonly CaptureAreaId AreaAdded = new(Info.Authored("test:area/tillagd-senare"));
    private static readonly CaptureAreaId AreaRemoved = new(Info.Authored("test:area/borttagen-senare"));
    private static readonly WorldInstant Later = new(30_000);

    /// <summary>
    /// A ledger whose areas A and B carry IDENTICAL text, whose area "added" only exists from 20 000 and whose area "removed" only exists until 15 000. It is captured at 10 000, so the whole capture
    /// preserves exactly A, B and "removed".
    /// </summary>
    private static InvestigationState LedgerState(bool includeRemoved = true) => new(
    [
        new Source(
            Ledger,
            SourceKind.Document,
            EvidenceWorld.Place,
            SourceState.Accessible,
            Custody.InSitu,
            AcquisitionMethods.Photograph | AcquisitionMethods.Copy,
            EvidenceWorld.Text("Samma text. Samma text. Borttagen text."),
            [
                new CaptureArea(AreaA, EvidenceWorld.Text("Samma text.")),
                new CaptureArea(AreaB, EvidenceWorld.Text("Samma text.")),
                new CaptureArea(AreaAdded, EvidenceWorld.Text("Senare text.", TimeInterval.StartingAt(new WorldInstant(20_000)))),
                .. includeRemoved ? [new CaptureArea(AreaRemoved, EvidenceWorld.Text("Borttagen text.", TimeInterval.Between(new WorldInstant(0), new WorldInstant(15_000))))] : Array.Empty<CaptureArea>(),
            ]),
    ]);

    private static DisclosureCondition.PresentedEvidence Ledgers(CaptureAreaId? area) => new(new EvidenceOrigin.Source(Ledger), area);

    [Fact]
    public void A_capture_records_the_areas_it_preserved_a_partial_capture_its_own_area_and_a_whole_capture_the_areas_the_source_had_when_it_was_acquired()
    {
        var world = new EvidenceWorld(LedgerState());
        var partial = world.State.FindRecord(world.Acquire(Ledger, AcquisitionMethod.Photograph, AreaA))!;
        var whole = world.State.FindRecord(world.Acquire(Ledger, AcquisitionMethod.Copy))!;

        Assert.Equal([AreaA], partial.Payload.PreservedAreas);
        Assert.Equal(AreaA, partial.Payload.Area);

        // At 10 000 the source had A, B and "removed"; "added" did not exist yet. The whole capture preserves exactly those three, in a fixed order.
        Assert.Equal(new[] { AreaA, AreaB, AreaRemoved }.OrderBy(a => a.ToString(), StringComparer.Ordinal), whole.Payload.PreservedAreas);
        Assert.Null(whole.Payload.Area);

        // An archive copy made without coverage preserves nothing that can be shown: a whole capture of unknown coverage fails closed for an area.
        Assert.Empty(new RecordPayload("arkivtext").PreservedAreas);
        Assert.Throws<ArgumentException>(() => new RecordPayload("text", AreaA, [AreaA, AreaB]));
    }

    [Fact]
    public void Identical_text_in_another_area_never_satisfies_an_area_condition()
    {
        var world = new EvidenceWorld(LedgerState());
        var ragnar = new Witness("ragnar");
        world.Present(world.Acquire(Ledger, AcquisitionMethod.Photograph, AreaA), ragnar.Reference);

        // Areas A and B hold the same text, and the capture of A contains the text of B. It preserved A and only A.
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar, world, Ledgers(AreaA)));
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar, world, Ledgers(AreaB)));
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar, world, Ledgers(null)));
    }

    [Fact]
    public void An_area_added_to_the_source_after_the_acquisition_is_not_covered_and_an_area_removed_later_stays_covered()
    {
        var world = new EvidenceWorld(LedgerState());
        var ragnar = new Witness("ragnar");
        var whole = world.Acquire(Ledger, AcquisitionMethod.Copy);
        world.Present(whole, ragnar.Reference);

        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar, world, Ledgers(null)));
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar, world, Ledgers(AreaA)));
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar, world, Ledgers(AreaB)));

        // The area that the source only gained at 20 000 was not there when the whole capture was made, although the source has it now.
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar, world, Ledgers(AreaAdded)));

        // The area that the source lost at 15 000 was preserved, and it stays covered although the source no longer has it (and although a source without it is consulted).
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar, world, Ledgers(AreaRemoved)));
        var record = world.State.FindRecord(whole)!;
        Assert.True(TypedConditionEvaluator.Satisfies(record, Ledgers(AreaRemoved)));
        Assert.Null(new EvidenceWorld(LedgerState(includeRemoved: false)).State.FindSource(Ledger)!.FindArea(AreaRemoved));
        Assert.False(world.State.FindSource(Ledger)!.FindArea(AreaRemoved)!.Content.AsOf(Later).TryGetValue(out _));
        Assert.True(world.State.FindSource(Ledger)!.FindArea(AreaAdded)!.Content.AsOf(Later).TryGetValue(out _));
    }

    [Fact]
    public void Teeth_an_evaluator_that_compares_text_or_reads_the_current_source_is_detected_by_the_coverage_cases()
    {
        var world = new EvidenceWorld(LedgerState());
        var partialA = world.State.FindRecord(world.Acquire(Ledger, AcquisitionMethod.Photograph, AreaA))!;
        var whole = world.State.FindRecord(world.Acquire(Ledger, AcquisitionMethod.Copy))!;

        // The cases and what the contract says about each: (record, area, satisfied).
        (AcquiredRecord Record, CaptureAreaId Area, bool Expected)[] cases =
        [
            (partialA, AreaA, true),
            (partialA, AreaB, false),
            (whole, AreaB, true),
            (whole, AreaAdded, false),
            (whole, AreaRemoved, true),
        ];

        foreach (var (record, area, expected) in cases)
        {
            Assert.Equal(expected, TypedConditionEvaluator.Satisfies(record, Ledgers(area)));
        }

        // Broken evaluator 1: text containment (the captured text holds the text of the area).
        bool TextContainment(AcquiredRecord record, CaptureAreaId area) =>
            world.State.FindSource(Ledger)!.FindArea(area)!.Content.AsOf(Later).TryGetValue(out var text) && record.Payload.CapturedText.Contains(text, StringComparison.Ordinal)
            || world.State.FindSource(Ledger)!.FindArea(area)!.Content.AsOf(record.AcquiredAt).TryGetValue(out var then) && record.Payload.CapturedText.Contains(then, StringComparison.Ordinal);

        // Broken evaluator 2: the areas of the CURRENT source (as of a later time) instead of the coverage that the record fixed.
        bool CurrentSource(AcquiredRecord record, CaptureAreaId area) =>
            record.Payload.Area is null
                ? world.State.FindSource(Ledger)!.FindArea(area)!.Content.AsOf(Later).TryGetValue(out _)
                : record.Payload.Area.Equals(area);

        Assert.Contains(cases, c => TextContainment(c.Record, c.Area) != c.Expected);
        Assert.Contains(cases, c => CurrentSource(c.Record, c.Area) != c.Expected);
    }

    // ==== events, statements and the connectives ================================================================================================

    [Fact]
    public void An_event_and_a_prior_statement_are_read_only_from_the_holdings_and_the_connectives_follow_three_valued_logic()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar();
        var occurred = new DisclosureCondition.EventOccurred(Info.Event("forhor"));
        var prior = new DisclosureCondition.PriorStatement(ragnar.Lie.Id);
        var unevaluable = new DisclosureCondition.Unevaluable("test");

        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, occurred));
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, occurred, [Info.Event("forhor")]));
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, prior));
        ragnar.Person.Says(ragnar.Lie, 1);
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, prior));

        // all: one not satisfied settles it, otherwise one unevaluable makes it unevaluable. any: one satisfied settles it, otherwise one unevaluable makes it unevaluable.
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, DisclosureCondition.Conjunction(unevaluable, occurred)));
        Assert.Equal(ConditionOutcome.Unevaluable, Evaluate(ragnar.Person, world, DisclosureCondition.Conjunction(unevaluable, prior)));
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, DisclosureCondition.Alternative(unevaluable, prior)));
        Assert.Equal(ConditionOutcome.Unevaluable, Evaluate(ragnar.Person, world, DisclosureCondition.Alternative(unevaluable, occurred)));
        Assert.Equal(ConditionOutcome.Unevaluable, Evaluate(ragnar.Person, world, unevaluable));
    }

    [Fact]
    public void A_prior_statement_of_the_entry_must_be_the_persons_own_and_an_entry_of_another_person_is_unevaluable()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar();
        var siv = new Witness("siv");
        var foreign = new PniEntry(new PniEntryId(Info.Authored("test:pni/foreign")), siv.Reference, Evening, AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(Registered)], new DisclosureCondition.PriorStatement(ragnar.Lie.Id));
        ragnar.Person.Says(ragnar.Lie, 1);

        // Ragnar said it, but the entry is Siv's: the evaluator of Ragnar's holdings does not answer for another person's condition.
        Assert.Equal(ConditionOutcome.Unevaluable, new TypedConditionEvaluator(ragnar.Person.Holdings(), world.State).Evaluate(foreign));
    }

    [Fact]
    public void A_presented_statement_needs_a_recorded_statement_of_that_person_and_that_account_presented_to_that_person_and_nothing_else_counts()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar();
        var siv = new Witness("siv");
        var shown = new DisclosureCondition.PresentedStatement(ragnar.Lie.Id);
        var prior = new DisclosureCondition.PriorStatement(ragnar.Lie.Id);

        // Nothing was said: nothing can be presented. A Player quotation, a claim or free text has no form in the language, so it cannot count.
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, shown));

        // Said but never presented: the prior statement holds, the presented statement does not.
        var statement = ragnar.Person.Says(ragnar.Lie, 1);
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, prior));
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, shown));

        // Presented to somebody else: no. The statement of ANOTHER account presented to Ragnar: no.
        world.State.RecordStatementPresentation(statement.Id, siv.Reference, EvidenceWorld.Now);
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, shown));
        var admission = ragnar.Person.Says(ragnar.Partial, 2);
        world.State.RecordStatementPresentation(admission.Id, ragnar.Reference, EvidenceWorld.Now);
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, shown));
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, new DisclosureCondition.PresentedStatement(ragnar.Partial.Id)));

        // A statement of Siv that Siv's entry permitted, presented to Ragnar, is not Ragnar's own account either.
        var sivEntry = siv.Adds("s1", Evening, AssertionMode.Observation, [Info.Yes(Registered)]);
        var sivStatement = siv.Says(sivEntry, 3);
        world.State.RecordStatementPresentation(sivStatement.Id, ragnar.Reference, EvidenceWorld.Now);
        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, new DisclosureCondition.PresentedStatement(sivEntry.Id)));

        // Presented to Ragnar: satisfied. Again and again: still one satisfied condition, never more, and it never satisfies a different account.
        for (var i = 0; i < 3; i++)
        {
            world.State.RecordStatementPresentation(statement.Id, ragnar.Reference, EvidenceWorld.Now);
            Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, shown));
        }

        Assert.Equal(ConditionOutcome.NotSatisfied, Evaluate(ragnar.Person, world, DisclosureCondition.Conjunction(shown, new DisclosureCondition.PresentedStatement(ragnar.Full!.Id))));
    }

    [Fact]
    public void An_earlier_statement_stays_a_historical_fact_and_keeps_satisfying_a_prior_statement_after_it_was_superseded_and_a_confession_changes_no_cooperation_input()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar();
        var lie = ragnar.Person.Says(ragnar.Lie, 1, at: 5_000);
        var prior = new DisclosureCondition.PriorStatement(ragnar.Lie.Id);
        var shown = new DisclosureCondition.PresentedStatement(ragnar.Lie.Id);
        world.State.RecordStatementPresentation(lie.Id, ragnar.Reference, EvidenceWorld.Now);

        // The admission supersedes the lie. The lie stays in the log, stays superseded, and continues to satisfy both conditions.
        var admission = ragnar.Person.Says(ragnar.Partial, 2, at: 6_000, supersedes: lie.Id);
        Assert.Equal(admission, ragnar.Person.Log.SupersededBy(lie.Id));
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, prior));
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, shown));

        // The evaluator has no cooperation, mood or trust input at all (see the reflection test), so a confession cannot change anything it reads. The recorded statement is only a statement.
        var confession = ragnar.Person.Says(ragnar.Full!, 3, at: 7_000, supersedes: admission.Id);
        Assert.Equal(StatementKind.Assertion, confession.Kind);
        Assert.Equal(3, ragnar.Person.Log.Count);
        Assert.Equal(ConditionOutcome.Satisfied, Evaluate(ragnar.Person, world, prior));
    }

    // ==== the change of account =================================================================================================================

    [Fact]
    public void Decisive_evidence_changes_the_account_even_if_the_earlier_account_was_never_spoken_and_the_earlier_statement_stays()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar();

        // Before anything was presented the authored lie is the account. After page 1 was presented the partial admission REPLACES it, although the lie was never spoken: a prior statement is optional.
        Assert.Equal("assert:o", Plan(ragnar.Person, world));
        var page1 = world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1);
        Assert.Equal("assert:o", Plan(ragnar.Person, world));
        world.Present(page1, ragnar.Reference);
        Assert.Equal("assert:n1", Plan(ragnar.Person, world));

        // When the lie WAS spoken, it stays in the log with its provenance, and the admission replaces it all the same. The unchanged log is the core's: the single commit adds the Supersedes link.
        var earlier = ragnar.Person.Says(ragnar.Lie, 1);
        Assert.Equal("assert:n1", Plan(ragnar.Person, world));
        ragnar.Person.Says(ragnar.Partial, 2);
        Assert.Equal(2, ragnar.Person.Log.Count);
        Assert.Same(earlier, ragnar.Person.Log.Find(earlier.Id));
    }

    [Fact]
    public void A_partial_admission_never_becomes_a_full_confession_and_the_full_one_needs_its_own_decisive_record()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar();
        var page1 = world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1);
        var knife = world.Acquire(EvidenceWorld.Knife, AcquisitionMethod.Secure);
        world.Present(page1, ragnar.Reference);
        ragnar.Person.Says(ragnar.Lie, 1);
        Assert.Equal("assert:n1", Plan(ragnar.Person, world));
        ragnar.Person.Says(ragnar.Partial, 2);

        // The partial admission stands however often it is asked and however much else is presented. The confession is a different entry with a different condition.
        foreach (var other in new[] { world.Acquire(EvidenceWorld.Letter, AcquisitionMethod.Copy), world.Acquire(EvidenceWorld.Receipt, AcquisitionMethod.Copy), world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Copy) })
        {
            world.Present(other, ragnar.Reference);
            Assert.Equal("assert:n1", Plan(ragnar.Person, world));
        }

        world.Present(knife, ragnar.Reference);
        Assert.Equal("assert:n2", Plan(ragnar.Person, world));
    }

    [Fact]
    public void A_character_without_a_confession_entry_never_confesses_whatever_is_presented()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar(withConfession: false);
        var records = new[]
        {
            world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1), world.Acquire(EvidenceWorld.Knife, AcquisitionMethod.Secure), world.Acquire(EvidenceWorld.Letter, AcquisitionMethod.Copy),
            world.Acquire(EvidenceWorld.Receipt, AcquisitionMethod.Copy), world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Copy), world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page2),
        };
        ragnar.Person.Says(ragnar.Lie, 1);
        foreach (var record in records)
        {
            world.Present(record, ragnar.Reference);
        }

        Assert.Equal("assert:n1", Plan(ragnar.Person, world));
        ragnar.Person.Says(ragnar.Partial, 2);

        // The admission is all there is. No entry asserts the confession, so no presentation and no repetition produces one.
        for (var i = 0; i < 3; i++)
        {
            foreach (var record in records)
            {
                world.Present(record, ragnar.Reference);
            }

            Assert.Equal("assert:n1", Plan(ragnar.Person, world));
        }

        var siv = new Witness("siv").Knows(Info.Yes(Registered));
        siv.Adds("s1", Evening, AssertionMode.IntentionallyContraryToBelief, [Info.Yes(Home)], contraryTo: [Registered], exemption: Cover);
        foreach (var record in records)
        {
            world.Present(record, siv.Reference);
        }

        Assert.Equal("assert:s1", Plan(siv, world));
    }

    [Fact]
    public void Without_an_explicit_change_of_account_two_accounts_that_both_apply_and_contradict_fail_closed_in_either_order()
    {
        var world = new EvidenceWorld();
        foreach (var reversed in new[] { false, true })
        {
            var person = new Witness("ragnar").Knows(Info.Yes(Registered));
            PniEntry Lie() => person.Adds("o", Evening, AssertionMode.IntentionallyContraryToBelief, [Info.Yes(Home)], contraryTo: [Registered], exemption: Cover);
            PniEntry Admission() => person.Adds("n1", Evening, AssertionMode.Observation, [Info.Yes(Registered)], EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1));
            _ = reversed ? (Admission(), Lie()) : (Lie(), Admission());
            world.Present(world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1), person.Reference);

            // Both apply once page 1 was presented and nothing separates them: nothing is disclosed, and which entry was authored first decides nothing.
            Assert.Equal("nocontent:ConflictingEntries", Plan(person, world));
        }
    }

    [Fact]
    public void A_prior_statement_alone_is_no_change_of_account_because_only_an_explicit_replaces_separates_two_accounts()
    {
        var world = new EvidenceWorld();
        var person = new Witness("ragnar").Knows(Info.Yes(Registered));
        var lie = person.Adds("o", Evening, AssertionMode.IntentionallyContraryToBelief, [Info.Yes(Home)], contraryTo: [Registered], exemption: Cover);
        person.Adds("n1", Evening, AssertionMode.Observation, [Info.Yes(Registered)], DisclosureCondition.Conjunction(EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1), new DisclosureCondition.PriorStatement(lie.Id)));
        world.Present(world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1), person.Reference);
        person.Says(lie, 1);

        // The admission requires the lie to have been said, and it was, but nothing says that it replaces the lie: the two contradict and both apply, so the topic fails closed.
        Assert.Equal("nocontent:ConflictingEntries", Plan(person, world));
    }

    [Fact]
    public void An_unevaluable_condition_or_no_evaluator_never_opens_a_change_of_account()
    {
        var world = new EvidenceWorld();
        var ragnar = new Ragnar();
        world.Present(world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1), ragnar.Reference);
        var lie = ragnar.Person.Says(ragnar.Lie, 1);
        Assert.NotNull(lie);

        var holdings = ragnar.Person.Holdings();
        Assert.Equal("assert:o", Describe(ResponsePlanner.PlanTopic(holdings, Evening)));
        Assert.Equal("assert:o", Describe(ResponsePlanner.PlanTopic(holdings, Evening, UnevaluableConditions.Instance)));
        Assert.Equal("assert:n1", Describe(ResponsePlanner.PlanTopic(holdings, Evening, new TypedConditionEvaluator(holdings, world.State))));
    }

    // ==== replaces: scope, validity, competition ================================================================================================

    [Fact]
    public void A_replacement_lifts_only_the_withholding_entry_it_names_and_every_other_withholding_of_the_topic_still_applies()
    {
        var world = new EvidenceWorld();
        var person = new Witness("siv").Knows(Info.Yes(Registered));
        var first = person.Adds("w1", Evening, AssertionMode.Omission, [], permission: DisclosurePermission.Withhold);
        var second = person.Adds("w2", Evening, AssertionMode.Omission, [], new DisclosureCondition.EventOccurred(Info.Event("e2")), permission: DisclosurePermission.Withhold);
        person.Adds("r", Evening, AssertionMode.Observation, [Info.Yes(Registered)], EvidenceWorld.Shown(EvidenceWorld.Letter), replaces: first);

        // Before the letter: the named withholding applies.
        Assert.Equal("avoid:AuthoredWithhold", Plan(person, world));

        // After the letter: the replacement lifts the withholding it names and nothing else, and the person answers.
        world.Present(world.Acquire(EvidenceWorld.Letter, AcquisitionMethod.Copy), person.Reference);
        Assert.Equal("assert:r", Plan(person, world));

        // The OTHER withholding of the same topic is not lifted: once its own condition holds, the topic is avoided although the replacement is still satisfied.
        Assert.Equal("avoid:AuthoredWithhold", Plan(person, world, [Info.Event("e2")]));
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void A_replacement_applies_only_when_its_own_condition_is_positively_satisfied_an_unevaluable_condition_lifts_nothing()
    {
        var world = new EvidenceWorld();
        var person = new Witness("siv").Knows(Info.Yes(Registered));
        var withhold = person.Adds("w1", Evening, AssertionMode.Omission, [], permission: DisclosurePermission.Withhold);
        person.Adds("r", Evening, AssertionMode.Observation, [Info.Yes(Registered)], new DisclosureCondition.Unevaluable("test"), replaces: withhold);

        Assert.Equal("avoid:AuthoredWithhold", Plan(person, world));
        var holdings = person.Holdings();
        Assert.Equal("avoid:AuthoredWithhold", Describe(ResponsePlanner.PlanTopic(holdings, Evening)));
    }

    [Fact]
    public void A_replacement_with_no_condition_of_its_own_another_topic_another_person_or_nothing_to_assert_replaces_nothing_at_run_time()
    {
        var world = new EvidenceWorld();
        var siv = new Witness("siv").Knows(Info.Yes(Registered));
        var elsewhere = siv.Adds("x", Home, AssertionMode.Observation, [Info.Yes(Registered)]);
        var withhold = siv.Adds("w1", Evening, AssertionMode.Omission, [], permission: DisclosurePermission.Withhold);
        var other = new Witness("ragnar");
        var foreign = other.Adds("f", Evening, AssertionMode.Observation, [Info.Yes(Registered)]);

        var unconditional = new PniEntry(new PniEntryId(Info.Authored("test:pni/u")), siv.Reference, Evening, AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(Registered)], replaces: withhold.Id);
        var otherTopic = new PniEntry(new PniEntryId(Info.Authored("test:pni/t")), siv.Reference, Evening, AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(Registered)], EvidenceWorld.Shown(EvidenceWorld.Letter), replaces: elsewhere.Id);
        var otherPerson = new PniEntry(new PniEntryId(Info.Authored("test:pni/p")), siv.Reference, Evening, AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(Registered)], EvidenceWorld.Shown(EvidenceWorld.Letter), replaces: foreign.Id);
        var silent = new PniEntry(new PniEntryId(Info.Authored("test:pni/s")), siv.Reference, Evening, AssertionMode.Omission, DisclosurePermission.Withhold, PniAuthorship.AuthoredByMystery, [], EvidenceWorld.Shown(EvidenceWorld.Letter), replaces: withhold.Id);
        var all = siv.Pni.Entries.Concat([unconditional, otherTopic, otherPerson, silent]).ToList();

        Assert.Null(AccountTransitions.Replaced(unconditional, all));
        Assert.Null(AccountTransitions.Replaced(otherTopic, all));
        Assert.Null(AccountTransitions.Replaced(otherPerson, all.Concat(other.Pni.Entries)));
        Assert.Null(AccountTransitions.Replaced(silent, all));
    }

    [Fact]
    public void Two_applicable_replacements_of_the_same_entry_with_contradicting_content_fail_closed_whatever_the_order_of_the_entries()
    {
        foreach (var reversed in new[] { false, true })
        {
            var world = new EvidenceWorld();
            var person = new Witness("ragnar").Knows(Info.Yes(Registered));
            var lie = person.Adds("o", Evening, AssertionMode.IntentionallyContraryToBelief, [Info.Yes(Home)], contraryTo: [Registered], exemption: Cover);
            PniEntry Admission() => person.Adds("n1", Evening, AssertionMode.Observation, [Info.Yes(Registered)], EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1), replaces: lie);
            PniEntry Second() => person.Adds("n2", Evening, AssertionMode.Belief, [Info.No(Registered)], EvidenceWorld.Shown(EvidenceWorld.Letter), replaces: lie);
            _ = reversed ? (Second(), Admission()) : (Admission(), Second());

            // Only one applies: no competition. Both apply: they contradict and nothing resolves them, so nothing is disclosed.
            world.Present(world.Acquire(EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1), person.Reference);
            Assert.Equal("assert:n1", Plan(person, world));
            world.Present(world.Acquire(EvidenceWorld.Letter, AcquisitionMethod.Copy), person.Reference);
            Assert.Equal("nocontent:ConflictingEntries", Plan(person, world));
        }
    }

    [Fact]
    public void A_change_of_account_between_two_lies_is_consistent_because_the_replaced_accounts_statements_are_not_standing_for_the_replacement()
    {
        var world = new EvidenceWorld();
        var person = new Witness("ragnar").Knows(Info.Yes(Registered));
        var first = person.Adds("l1", Evening, AssertionMode.IntentionallyContraryToBelief, [Info.Yes(Home)], contraryTo: [Registered], exemption: Cover);
        var second = person.Adds("l2", Evening, AssertionMode.IntentionallyContraryToBelief, [Info.No(Home)], EvidenceWorld.Shown(EvidenceWorld.Letter), contraryTo: [Registered], exemption: Cover, replaces: first);
        person.Says(first, 1);
        world.Present(world.Acquire(EvidenceWorld.Letter, AcquisitionMethod.Copy), person.Reference);

        // The second lie contradicts the standing statement of the first: without the replacement it is inconsistent, with it the first account is the one being changed.
        Assert.Contains(PniViolationKind.ContradictsPriorStatement, PniConsistency.Check(second, person.Holdings().ConsistencyContext()).Select(v => v.Kind));
        Assert.Empty(PniConsistency.Check(second, person.Holdings().ConsistencyContext([first.Id])));
        Assert.Equal("assert:l2", Plan(person, world));
    }

    [Fact]
    public void A_replacement_cycle_removes_nothing_that_can_be_answered_and_is_never_a_resolution()
    {
        var world = new EvidenceWorld();
        var person = new Witness("ragnar").Knows(Info.Yes(Registered));
        var a = new PniEntry(new PniEntryId(Info.Authored("test:pni/a")), person.Reference, Evening, AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(Registered)], EvidenceWorld.Shown(EvidenceWorld.Letter), replaces: new PniEntryId(Info.Authored("test:pni/b")));
        var b = new PniEntry(new PniEntryId(Info.Authored("test:pni/b")), person.Reference, Evening, AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(Registered)], EvidenceWorld.Shown(EvidenceWorld.Letter), replaces: a.Id);
        Assert.True(person.Pni.Add(a));
        Assert.True(person.Pni.Add(b));
        Assert.True(AccountTransitions.IsInReplacementCycle(a, person.Pni.Entries));
        Assert.True(AccountTransitions.IsInReplacementCycle(b, person.Pni.Entries));

        // Fail closed: each replaces the other, so neither stays.
        world.Present(world.Acquire(EvidenceWorld.Letter, AcquisitionMethod.Copy), person.Reference);
        Assert.Equal("avoid:ConditionNotMet", Plan(person, world));
    }

    // ==== how accounts relate ===================================================================================================================

    [Fact]
    public void An_entry_replaces_exactly_the_one_entry_it_names_in_its_own_topic()
    {
        var ragnar = new Ragnar();
        var entries = ragnar.Person.Pni.Entries;
        Assert.Null(AccountTransitions.Replaced(ragnar.Lie, entries));
        Assert.Equal("o", Ids([AccountTransitions.Replaced(ragnar.Partial, entries)!.Id]));
        Assert.Equal("n1", Ids([AccountTransitions.Replaced(ragnar.Full!, entries)!.Id]));

        // Direct only: the confession replaces the admission and not the lie that the admission replaced.
        Assert.True(AccountTransitions.Separates(ragnar.Full!, ragnar.Partial, entries));
        Assert.True(AccountTransitions.Separates(ragnar.Lie, ragnar.Partial, entries));
        Assert.False(AccountTransitions.Separates(ragnar.Full!, ragnar.Lie, entries));

        // A replacement may name a withholding entry, and no entry can follow a withholding by a statement.
        var siv = new Witness("siv");
        var withhold = siv.Adds("w", Evening, AssertionMode.Omission, [], permission: DisclosurePermission.Withhold);
        var change = siv.Adds("c", Evening, AssertionMode.Observation, [Info.Yes(Registered)], EvidenceWorld.Shown(EvidenceWorld.Knife), replaces: withhold);
        var dependent = siv.Adds("d", Evening, AssertionMode.Observation, [Info.Yes(DidIt)], new DisclosureCondition.PriorStatement(withhold.Id));
        Assert.Equal(withhold.Id, AccountTransitions.Replaced(change, siv.Pni.Entries)!.Id);
        Assert.DoesNotContain(withhold.Id, AccountTransitions.Statable(siv.Pni.Entries));
        Assert.Contains(change.Id, AccountTransitions.Statable(siv.Pni.Entries));
        Assert.DoesNotContain(dependent.Id, AccountTransitions.Statable(siv.Pni.Entries));
    }

    [Fact]
    public void Accounts_that_follow_each_other_in_a_cycle_can_never_be_stated_and_never_apply_together_with_anything()
    {
        var siv = new Witness("siv").Knows(Info.Yes(Registered));
        var lie = siv.Adds("o", Evening, AssertionMode.IntentionallyContraryToBelief, [Info.Yes(Home)], contraryTo: [Registered], exemption: Cover);
        var a = siv.Adds("a", Evening, AssertionMode.Observation, [Info.Yes(Registered)], new DisclosureCondition.PriorStatement(new PniEntryId(Info.Authored("test:pni/b"))));
        var b = siv.Adds("b", Evening, AssertionMode.Observation, [Info.No(Registered)], new DisclosureCondition.PresentedStatement(a.Id));
        var statable = AccountTransitions.Statable(siv.Pni.Entries);
        Assert.Contains(lie.Id, statable);
        Assert.DoesNotContain(a.Id, statable);
        Assert.DoesNotContain(b.Id, statable);

        // The lie contradicts both, and neither can ever apply: the pair is not demonstrable and is not a conflict (the validator accepts it, the runtime never sees them apply).
        Assert.False(AccountTransitions.CanApplyTogether(lie, a, siv.Pni.Entries));
        Assert.Null(EntryCompatibility.AcrossAccounts(lie, a, siv.Pni.Entries));
        Assert.Null(EntryCompatibility.AcrossAccounts(lie, b, siv.Pni.Entries));
    }

    [Fact]
    public void Two_contradicting_accounts_are_a_conflict_unless_a_replacement_separates_them_or_one_can_never_apply()
    {
        var ragnar = new Ragnar();
        var entries = ragnar.Person.Pni.Entries;

        // Unseparated: the lie and an entry that only needs evidence. Both can apply together, so the pair is demonstrable.
        var unseparated = ragnar.Person.Adds("n9", Evening, AssertionMode.Observation, [Info.Yes(Registered)], EvidenceWorld.Shown(EvidenceWorld.Letter));
        Assert.Equal(EntryConflict.ContraryToAsserted, EntryCompatibility.AcrossAccounts(ragnar.Lie, unseparated, entries));
        Assert.Equal(EntryConflict.ContraryToAsserted, EntryCompatibility.AcrossAccounts(unseparated, ragnar.Lie, entries));

        // Separated by the explicit replacement, in both argument orders.
        Assert.Null(EntryCompatibility.AcrossAccounts(ragnar.Lie, ragnar.Partial, entries));
        Assert.Null(EntryCompatibility.AcrossAccounts(ragnar.Partial, ragnar.Lie, entries));
    }

    [Fact]
    public void An_entry_cannot_replace_itself()
    {
        var id = new PniEntryId(Info.Authored("test:pni/self"));
        Assert.Throws<ArgumentException>(() => new PniEntry(id, Info.Person("ragnar"), Evening, AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(Registered)], replaces: id));
    }
}
