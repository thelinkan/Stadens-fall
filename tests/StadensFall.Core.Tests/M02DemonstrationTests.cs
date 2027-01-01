using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.9 follow-up B, Owner decision 2027-01-01. Four small, corpus-only demonstrations (tests/fixtures/dialogue-corpus/corpus-m02-setups.json) that run the REAL planner, matcher and open-question
/// planner over hand-built holdings, each against an independent oracle written from the decision and the fixture (never from Core) and each with test-only broken implementations that
/// the checks must detect ("teeth"):
///   A. a resident's stable historical activity (R55.12);
///   B. presence near an event without an automatically granted observation (R59.7);
///   C. different people's awareness of the same relationship (R38.15);
///   D. an open investigative question (R37.9, R38.12).
/// There is no population generator, activity scheduler, spatial simulation or relationship system: the data is written out, and the builder adds nothing to it. **Validates: Requirements R11.13, R11.14, R37.9,
/// R38.12, R38.15, R55.12, R59.7.**
/// </summary>
public sealed class M02DemonstrationTests
{
    private delegate ResponseMeaning Ask(IntervieweeHoldings holdings, PropositionId topic, Known<TimeInterval>? period);

    private static readonly Ask Real = (h, t, p) => ResponsePlanner.PlanTopic(h, t, null, p);

    private static PropositionId P(string id) => M02.Prop(id);

    private static string Kind(ResponseMeaning meaning) => M02.Canon(meaning) is var c && c.StartsWith("assert|", StringComparison.Ordinal) ? "assert" : c;

    private static ResponseMeaning.Assert FakeAssert(string prop, HeldAs heldAs, Certainty? certainty = null, bool affirms = true)
    {
        var assertion = affirms ? Info.Yes(P(prop)) : Info.No(P(prop));
        return new ResponseMeaning.Assert([], [assertion], [new AssertionBasis(assertion, AssertionMode.Report, heldAs, null, null, certainty, null, null)], [], [], [assertion]);
    }

    // ==============================================================================================================================================
    // A. A resident's stable historical activity (R55.12)
    // ==============================================================================================================================================

    private const string Plan = "corpus:prop/bengt-planerade-logemote-tisdag";
    private const string Actual = "corpus:prop/bengt-var-hemma-tisdagskvall";
    private const string Remembered = "corpus:prop/bengt-minns-tv-vid-atta";
    private const string Dinner = "corpus:prop/bengt-at-middag-tidigt";
    private const string Job = "corpus:prop/bengt-ar-bussforare";
    private const string Unheld = "corpus:prop/bengt-var-pa-kyrkan-tisdag";

    private sealed record Q(string Topic, long? From, long? To)
    {
        public Known<TimeInterval>? Period => From is { } f ? M02.Asked(f, To!.Value) : null;
    }

    private static readonly Q[] QuestionsA =
    [
        new(Plan, 100, 200), new(Plan, 120, 130), new(Plan, null, null), new(Plan, 300, 400), new(Plan, 150, 250),
        new(Actual, 100, 200), new(Actual, 199, 200), new(Actual, 300, 400), new(Actual, 150, 250), new(Actual, null, null),
        new(Remembered, 100, 200), new(Remembered, null, null), new(Remembered, 300, 400),
        new(Dinner, 100, 150), new(Dinner, 110, 120), new(Dinner, 100, 200), new(Dinner, 300, 400),
        new(Job, null, null), new(Job, 100, 200),
        new(Unheld, 100, 200), new(Unheld, null, null),
    ];

    private static string RelationOf(M02Period? period, long from, long to)
    {
        if (period is not { Kind: "exact" })
        {
            return "other";
        }

        var start = period.From ?? long.MinValue;
        var end = period.To ?? long.MaxValue;
        if (to <= start || end <= from)
        {
            return "disjoint";
        }

        return start <= from && to <= end ? "covers" : "other";
    }

    /// <summary>The expected kind of answer, from the fixture and the decision alone: plain arithmetic on the stated periods, and no Core type.</summary>
    private static string ExpectedA(M02Person person, string topic, long? from, long? to)
    {
        var entry = person.Entries.SingleOrDefault(e => e.Topic == topic);
        var held = person.Knowledge.Concat(person.Beliefs).SingleOrDefault(h => h.Prop == topic);
        if (entry is null)
        {
            return held is null ? "nothing" : "avoid:HoldsWithoutPermission";
        }

        if (from is not { } f || to is not { } t)
        {
            return "assert";
        }

        var entryRelation = RelationOf(entry.Period, f, t);
        if (entryRelation == "disjoint")
        {
            return "nothing";
        }

        return entryRelation == "covers" && RelationOf(held?.Period, f, t) == "covers" ? "assert" : "nocontent:PeriodNotResolved";
    }

    /// <summary>What an assertion may carry, from the fixture: its own proposition, how it is held, how sure, which period it is about and when it was acquired. Nothing of another activity.</summary>
    private static string? InvariantsA(M02Person person, string topic, ResponseMeaning meaning)
    {
        if (meaning is not ResponseMeaning.Assert assert)
        {
            return null;
        }

        var entry = person.Entries.Single(e => e.Topic == topic);
        var knowledge = person.Knowledge.SingleOrDefault(h => h.Prop == topic);
        var belief = person.Beliefs.SingleOrDefault(h => h.Prop == topic);
        var held = knowledge ?? belief!;
        if (assert.Content.Length != 1 || assert.Content[0].Proposition != P(topic) || assert.Basis.Length != 1)
        {
            return "the answer is about something other than the asked activity";
        }

        var basis = assert.Basis[0];
        if (basis.HeldAs != (knowledge is not null ? HeldAs.Knowledge : HeldAs.Belief) || basis.Mode.ToString().ToLowerInvariant() != entry.Mode)
        {
            return "planned, actual and remembered activity are not kept as they are held";
        }

        if (belief is not null && basis.HeldCertainty != Certainty.Medium)
        {
            return "the certainty of a remembered activity changed";
        }

        if (M02.PeriodText(basis.AppliesDuring) != M02.PeriodText(M02.PeriodOf(held.Period)))
        {
            return "the period that the activity applied is not the period of what the person holds";
        }

        return M02.TimeText(basis.AcquiredAt) != (held.ObtainedAt is { } at ? $"@{at}" : "unknown") ? "the time the information was acquired is not kept apart" : null;
    }

    private static string? CheckA(Func<Ask> make, M02File? file = null)
    {
        var person = (file ?? M02.Load()).Setups.Single(s => s.Id == "M02-A").Persons.Single();
        var holdings = M02.Holdings(person);
        var baseline = new Dictionary<Q, string>();
        var random = new Random(48);
        var orders = new List<Q[]> { QuestionsA, QuestionsA.Reverse().ToArray() };
        for (var i = 0; i < 6; i++)
        {
            orders.Add([.. Enumerable.Range(0, 30).Select(_ => QuestionsA[random.Next(QuestionsA.Length)])]);
        }

        foreach (var order in orders)
        {
            var ask = make();
            foreach (var q in order)
            {
                var meaning = ask(holdings, P(q.Topic), q.Period);
                var expected = ExpectedA(person, q.Topic, q.From, q.To);
                if (Kind(meaning) != expected)
                {
                    return $"{q}: expected {expected} but the answer is {Kind(meaning)}";
                }

                if (InvariantsA(person, q.Topic, meaning) is { } broken)
                {
                    return $"{q}: {broken}";
                }

                var canon = M02.Canon(meaning);
                if (baseline.TryGetValue(q, out var earlier) && earlier != canon)
                {
                    return $"{q}: the answer changed with the order of the questions ({earlier} then {canon})";
                }

                baseline[q] = canon;
            }
        }

        // Every window of a grid: the answer follows the stated periods for any date, without a topic per date.
        var grid = make();
        foreach (var topic in new[] { Plan, Actual, Remembered, Dinner, Job })
        {
            for (long from = 0; from < 400; from += 20)
            {
                for (var to = from + 10; to <= 410; to += 30)
                {
                    var meaning = grid(holdings, P(topic), M02.Asked(from, to));
                    if (Kind(meaning) != ExpectedA(person, topic, from, to))
                    {
                        return $"[{from},{to}) {topic}: expected {ExpectedA(person, topic, from, to)} but the answer is {Kind(meaning)}";
                    }
                }
            }
        }

        return null;
    }

    private static readonly (string Name, Func<Ask> Make)[] FlawsA =
    [
        ("invents a history that depends on the order of the questions", () =>
        {
            ResponseMeaning? last = null;
            return (h, t, p) =>
            {
                var meaning = Real(h, t, p);
                if (meaning is ResponseMeaning.Assert)
                {
                    last = meaning;
                    return meaning;
                }

                return p is not null && last is not null && meaning is ResponseMeaning.HasNothingToTell ? last : meaning;
            };
        }),
        ("answers a date outside the held period with the nearest period it has", () => (h, t, p) =>
            Real(h, t, p) is ResponseMeaning.NoContent { Reason: NoContentReason.PeriodNotResolved } or ResponseMeaning.HasNothingToTell && p is not null ? Real(h, t, null) : Real(h, t, p)),
        ("presents what was planned as what happened", () => (h, t, p) => t == P(Actual) ? Real(h, P(Plan), p) : Real(h, t, p)),
        ("treats an approximate period as an interval", () => (h, t, p) =>
            Real(h, t, p) is ResponseMeaning.NoContent { Reason: NoContentReason.PeriodNotResolved } && h.Narratives.For(h.Person, t).Any(e => e.AppliesDuring?.State == KnownState.Approximate) ? Real(h, t, null) : Real(h, t, p)),
        ("merges the time it was acquired into the period it applied", () => (h, t, p) =>
            Real(h, t, p) is ResponseMeaning.Assert a
                ? a with { Basis = [.. a.Basis.Select(b => b with { AcquiredAt = b.AppliesDuring is Known<TimeInterval>.Exact { Item.From: { } start } ? Known.Of(TimeKnown.Exact(start)) : null })] }
                : Real(h, t, p)),
    ];

    [Fact]
    public void A_the_fixture_is_the_bengt_sandell_setup_and_is_corpus_only()
    {
        var file = M02.Load();
        var setup = file.Setups.Single(s => s.Id == "M02-A");

        Assert.Equal(["M02-A", "M02-B", "M02-C", "M02-D"], file.Setups.Select(s => s.Id));
        Assert.Equal("runtime_generated", Assert.Single(setup.Persons).Provenance);
        Assert.StartsWith("CORPUS-ONLY", file.Status, StringComparison.Ordinal);
    }

    [Fact]
    public void A_the_real_planner_gives_the_stable_expected_answer_for_every_question_order_and_every_window()
    {
        Assert.Null(CheckA(() => Real));
    }

    [Fact]
    public void A_planned_actual_and_remembered_activity_are_three_separate_answers_with_their_own_holding_and_time()
    {
        var holdings = M02.Holdings(M02.Setup("M02-A").Persons.Single());
        var plan = Assert.IsType<ResponseMeaning.Assert>(Real(holdings, P(Plan), null));
        var actual = Assert.IsType<ResponseMeaning.Assert>(Real(holdings, P(Actual), null));
        var remembered = Assert.IsType<ResponseMeaning.Assert>(Real(holdings, P(Remembered), null));

        Assert.Equal([AssertionMode.Report, AssertionMode.Observation, AssertionMode.Belief], new[] { plan, actual, remembered }.Select(a => a.Basis[0].Mode));
        Assert.Equal([InformationSourceKind.PriorExperience, InformationSourceKind.DirectObservation, InformationSourceKind.PriorExperience], new[] { plan, actual, remembered }.Select(a => a.Basis[0].Source!.Value));
        Assert.Equal(["@90", "@150", "@300"], new[] { plan, actual, remembered }.Select(a => M02.TimeText(a.Basis[0].AcquiredAt)));
        Assert.Equal(["[100,200)", "[100,200)", "~vid åttatiden"], new[] { plan, actual, remembered }.Select(a => M02.PeriodText(a.Basis[0].AppliesDuring)));
        Assert.Equal(HeldAs.Belief, remembered.Basis[0].HeldAs);
        Assert.Equal(Certainty.Medium, remembered.Basis[0].HeldCertainty);
        Assert.Equal(3, new[] { plan, actual, remembered }.SelectMany(a => a.Content).Select(c => c.Proposition).Distinct().Count());
    }

    [Fact]
    public void A_an_approximate_remembered_time_is_kept_and_a_question_about_an_exact_time_is_not_answered_from_it()
    {
        var holdings = M02.Holdings(M02.Setup("M02-A").Persons.Single());

        Assert.Equal("nocontent:PeriodNotResolved", M02.Canon(Real(holdings, P(Remembered), M02.Asked(190, 200))));
        Assert.Equal("assert", Kind(Real(holdings, P(Remembered), null)));
        Assert.Equal("assert", Kind(Real(holdings, P(Remembered), Known.Unknown<TimeInterval>())));
    }

    [Fact]
    public void A_no_history_is_invented_for_another_period_another_activity_or_content_without_a_period()
    {
        var holdings = M02.Holdings(M02.Setup("M02-A").Persons.Single());

        Assert.Equal("nothing", M02.Canon(Real(holdings, P(Actual), M02.Asked(300, 400))));
        Assert.Equal("nothing", M02.Canon(Real(holdings, P(Unheld), M02.Asked(100, 200))));
        Assert.Equal("nocontent:PeriodNotResolved", M02.Canon(Real(holdings, P(Job), M02.Asked(100, 200))));
        Assert.Equal("nocontent:PeriodNotResolved", M02.Canon(Real(holdings, P(Actual), M02.Asked(150, 250))));
    }

    [Fact]
    public void A_the_same_answers_after_a_save_and_load_round_trip_of_the_setup_data()
    {
        // GAP (recorded in the tracker, section "Task 3.9"): Core has no persistence path for knowledge, belief or Permitted_Narrative_Information yet (the persistence tasks own it). The test therefore shows
        // equality after a serialise and deserialise round trip of the DATA used to build the holdings, and that a holding built from the restored data gives the same answers.
        var file = M02.Load();
        var json = M02.Serialise(file);
        var restored = M02.Parse(json);

        Assert.Equal(json, M02.Serialise(restored));
        Assert.Null(CheckA(() => Real, restored));

        var person = file.Setups.Single(s => s.Id == "M02-A").Persons.Single();
        var before = M02.Holdings(person);
        var after = M02.Holdings(restored.Setups.Single(s => s.Id == "M02-A").Persons.Single());
        Assert.All(QuestionsA, q => Assert.Equal(M02.Canon(Real(before, P(q.Topic), q.Period)), M02.Canon(Real(after, P(q.Topic), q.Period))));
    }

    [Fact]
    public void A_generated_resident_answers_without_any_lie_or_exemption()
    {
        var holdings = M02.Holdings(M02.Setup("M02-A").Persons.Single());

        Assert.True(holdings.IsRuntimeGenerated);
        Assert.All(holdings.Narratives.Entries, e => Assert.False(e.IsLie || e.KnowledgeExemption is not null));
    }

    [Fact]
    public void A_teeth_every_broken_implementation_is_detected()
    {
        foreach (var (name, make) in FlawsA)
        {
            Assert.True(CheckA(make) is not null, $"not detected: {name}");
        }

        Assert.Equal(5, FlawsA.Length);
    }

    // ==============================================================================================================================================
    // B. Presence near an event without an automatically granted observation (R59.7)
    // ==============================================================================================================================================

    private const string EventProp = "corpus:prop/handelse-vid-bathuset";
    private const string OwnProp = "corpus:prop/vera-var-hemma-kvallen";

    /// <summary>The five separate things of R59.7: presence, opportunity to observe, actual observation, acquired knowledge and permission to disclose. Permission needs knowledge (an entry needs something to disclose).</summary>
    private sealed record Flags(bool Presence, bool Opportunity, bool Observation, bool Knowledge, bool Permission);

    private static IEnumerable<Flags> AllFlags()
    {
        foreach (var bits in Enumerable.Range(0, 32))
        {
            var flags = new Flags((bits & 1) != 0, (bits & 2) != 0, (bits & 4) != 0, (bits & 8) != 0, (bits & 16) != 0);
            if (!flags.Permission || flags.Knowledge)
            {
                yield return flags;
            }
        }
    }

    /// <summary>The holdings of a person from what is explicitly held: knowledge, an actual observation and a permission. Presence and opportunity are facts of the world and are not inputs.</summary>
    private static IntervieweeHoldings BuildB(Flags f)
    {
        var person = M02.PersonRef("corpus:person/vera-test");
        var knowledge = new KnowledgeState(person);
        var observations = new List<Observation>();
        var pni = new PermittedNarrativeInformation();
        knowledge.Grant(new InformationEntry(Info.Yes(P(OwnProp)), new InformationSource(InformationSourceKind.DirectObservation, Info.KnownTime(490)), appliesDuring: M02.Asked(480, 620)), Info.Assigned());
        Assert.True(pni.Add(new PniEntry(new PniEntryId(Info.Authored("corpus:pni/vera-hemma")), person, P(OwnProp), AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(P(OwnProp))], appliesDuring: M02.Asked(480, 620))));
        if (f.Knowledge)
        {
            knowledge.Grant(new InformationEntry(Info.Yes(P(EventProp)), new InformationSource(InformationSourceKind.DirectObservation, Info.KnownTime(550)), appliesDuring: M02.Asked(500, 600)), Info.Assigned());
        }

        if (f.Permission)
        {
            Assert.True(pni.Add(new PniEntry(new PniEntryId(Info.Authored("corpus:pni/vera-handelsen")), person, P(EventProp), AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(P(EventProp))], appliesDuring: M02.Asked(500, 600))));
        }

        if (f.Observation)
        {
            observations.Add(new Observation(Info.Obs("vera-sag"), person.Target, [Info.Yes(P(EventProp))], Info.KnownTime(550), Certainty.Medium));
        }

        return new IntervieweeHoldings(new PersonProfile(person.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced), knowledge, new BeliefState(person), observations, new StatementLog(), pni);
    }

    private static string ExpectedEvent(Flags f) => !f.Knowledge ? "nothing" : f.Permission ? "assert" : "avoid:HoldsWithoutPermission";

    private static string? CheckB(Func<Flags, Flags> effective, Func<Flags, Ask> planner)
    {
        foreach (var f in AllFlags())
        {
            var holdings = BuildB(effective(f));
            var ask = planner(f);
            var onEvent = ask(holdings, P(EventProp), M02.Asked(520, 540));
            if (Kind(onEvent) != ExpectedEvent(f))
            {
                return $"{f}: the event should be {ExpectedEvent(f)} but the answer is {Kind(onEvent)}";
            }

            if (onEvent is ResponseMeaning.Assert assert && assert.Content.Any(c => c.Polarity == Polarity.Denies))
            {
                return $"{f}: a negative observation of the event";
            }

            var own = ask(holdings, P(OwnProp), M02.Asked(500, 520));
            if (Kind(own) != "assert")
            {
                return $"{f}: the person's own established activity is not stated but {Kind(own)}";
            }
        }

        return null;
    }

    private static readonly (string Name, Func<Flags, Flags> Effective, Func<Flags, Ask> Planner)[] FlawsB =
    [
        ("presence with an opportunity to observe becomes acquired knowledge", f => f with { Knowledge = f.Knowledge || (f.Presence && f.Opportunity) }, _ => Real),
        ("an actual observation becomes acquired knowledge on its own", f => f with { Knowledge = f.Knowledge || f.Observation }, _ => Real),
        ("an opportunity to observe becomes a permission to disclose", f => f with { Permission = f.Permission || (f.Opportunity && f.Knowledge) }, _ => Real),
        ("presence becomes a negative observation of the event", f => f, f => (h, t, p) =>
            Real(h, t, p) is ResponseMeaning.HasNothingToTell && f.Presence && t == P(EventProp) ? FakeAssert(EventProp, HeldAs.NotHeld, affirms: false) : Real(h, t, p)),
        ("presence near the event silences the person's own activity", f => f, f => (h, t, p) =>
            f.Presence && t == P(OwnProp) ? new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold) : Real(h, t, p)),
    ];

    [Fact]
    public void B_all_combinations_of_presence_opportunity_observation_knowledge_and_permission_follow_only_knowledge_and_permission()
    {
        Assert.Equal(24, AllFlags().Count());
        Assert.Null(CheckB(f => f, _ => Real));
    }

    [Fact]
    public void B_presence_and_opportunity_never_change_the_answer_and_an_observation_alone_grants_neither_knowledge_nor_permission()
    {
        // Observation to knowledge is an authored or permitted event of task 6.4. Until then an observation alone is not acquired knowledge, so the person still has nothing to tell.
        foreach (var f in AllFlags())
        {
            var reference = M02.Canon(Real(BuildB(f with { Presence = false, Opportunity = false }), P(EventProp), M02.Asked(520, 540)));
            Assert.Equal(reference, M02.Canon(Real(BuildB(f), P(EventProp), M02.Asked(520, 540))));
        }

        var observedOnly = BuildB(new Flags(true, true, true, false, false));
        Assert.False(observedOnly.Holds(P(EventProp)));
        Assert.Single(observedOnly.Observations);
        Assert.Equal("nothing", M02.Canon(Real(observedOnly, P(EventProp), null)));
    }

    [Fact]
    public void B_the_fixture_residents_are_generated_near_the_event_and_hold_nothing_about_it()
    {
        var setup = M02.Setup("M02-B");
        Assert.Equal(2, setup.Presence.Count);
        Assert.All(setup.Presence, record => Assert.True(record.Generated));
        Assert.Contains(setup.Presence, r => !r.OpportunityToObserve);
        Assert.Contains(setup.Presence, r => r.OpportunityToObserve);

        foreach (var person in setup.Persons)
        {
            var holdings = M02.Holdings(person);

            // Present during the event, with or without an opportunity to observe: nothing about the event is held, so there is nothing to tell. It is neither a refusal nor a denial.
            Assert.False(holdings.Holds(P(EventProp)));
            Assert.Empty(holdings.Observations);
            Assert.Equal("nothing", M02.Canon(Real(holdings, P(EventProp), M02.Asked(500, 600))));
            Assert.Equal("nothing", M02.Canon(Real(holdings, P(EventProp), null)));
        }

        // Statements about the person's own established activity remain possible. Olof's explicit holding is a different observation and stays what it is.
        var gunvor = M02.Holdings(setup.Person("corpus:person/gunvor-lind"));
        var olof = M02.Holdings(setup.Person("corpus:person/olof-berg"));
        Assert.Equal("assert", Kind(Real(gunvor, P("corpus:prop/gunvor-var-hemma-kvallen"), M02.Asked(500, 520))));
        Assert.Equal("assert", Kind(Real(olof, P("corpus:prop/olof-rastade-hunden-vid-kajen"), M02.Asked(500, 520))));
        Assert.Equal("nothing", M02.Canon(Real(olof, P("corpus:prop/gunvor-var-hemma-kvallen"), null)));
    }

    [Fact]
    public void B_teeth_every_broken_implementation_is_detected()
    {
        foreach (var (name, effective, planner) in FlawsB)
        {
            Assert.True(CheckB(effective, planner) is not null, $"not detected: {name}");
        }

        Assert.Equal(5, FlawsB.Length);
    }

    // ==============================================================================================================================================
    // C. Different people's awareness of the same relationship (R38.15)
    // ==============================================================================================================================================

    private const string Affair = "corpus:prop/anna-och-erik-har-en-affar";
    private const string Marriage = "corpus:prop/anna-och-bo-ar-gifta";
    private const string BoKnowsErik = "corpus:prop/bo-kanner-erik-fran-jobbet";
    private static readonly string[] TopicsC = [Affair, Marriage, BoKnowsErik];
    private static readonly long[] Times = [0, 25, 35, 45, 65, 100];

    private delegate ResponseMeaning TimedAsk(long now, IntervieweeHoldings holdings, PropositionId topic);

    private static readonly TimedAsk RealTimed = (_, h, t) => Real(h, t, null);

    /// <summary>The expected answer about one relationship for one person at one time: only what the person has acquired by then, and only what the person may say.</summary>
    private static string ExpectedC(M02Person person, string topic, long now)
    {
        var knowledge = person.Knowledge.Where(h => h.Prop == topic && h.ObtainedAt <= now).Select(h => (Held: "Knowledge", Certainty: "-"));
        var belief = person.Beliefs.Where(h => h.Prop == topic && h.ObtainedAt <= now).Select(h => (Held: "Belief", Certainty: h.Certainty is "low" ? "Low" : "Medium"));
        if (knowledge.Concat(belief).FirstOrDefault() is not { Held: not null } held)
        {
            return "nothing";
        }

        var entry = person.Entries.Single(e => e.Topic == topic);
        return entry.Permission == "withhold" ? "avoid:AuthoredWithhold" : held.Held == "Knowledge" ? "assert:Knowledge" : $"assert:Belief:{held.Certainty}";
    }

    private static string ActualC(ResponseMeaning meaning) => meaning is ResponseMeaning.Assert a
        ? (a.Basis[0].HeldAs == HeldAs.Knowledge ? "assert:Knowledge" : $"assert:{a.Basis[0].HeldAs}:{a.Basis[0].HeldCertainty}")
        : M02.Canon(meaning);

    private static string? CheckC(Func<M02Person, long, IntervieweeHoldings> holdingsOf, Func<M02Setup, TimedAsk> make)
    {
        var setup = M02.Setup("M02-C");
        var ask = make(setup);
        foreach (var person in setup.Persons)
        {
            foreach (var now in Times)
            {
                var holdings = holdingsOf(person, now);
                foreach (var topic in TopicsC)
                {
                    var expected = ExpectedC(person, topic, now);
                    var actual = ActualC(ask(now, holdings, P(topic)));
                    if (actual != expected)
                    {
                        return $"{person.DisplayName} at {now}, {topic}: expected {expected} but the answer is {actual}";
                    }
                }
            }
        }

        return null;
    }

    private static readonly Func<M02Person, long, IntervieweeHoldings> RealHoldings = (p, now) => M02.Holdings(p, now);

    private static readonly (string Name, Func<M02Person, long, IntervieweeHoldings> Holdings, Func<M02Setup, TimedAsk> Make)[] FlawsC =
    [
        ("a spouse learns of the affair by knowing the partner", RealHoldings, _ => (now, h, t) =>
            Real(h, t, null) is ResponseMeaning.HasNothingToTell && h.Knowledge.Holds(P(BoKnowsErik)) ? FakeAssert(t.ToString().Replace("test:", "corpus:", StringComparison.Ordinal), HeldAs.Knowledge) : Real(h, t, null)),
        ("the objective relationship grants awareness to people who know either party", RealHoldings, setup => (now, h, t) =>
            Real(h, t, null) is ResponseMeaning.HasNothingToTell && setup.Objective.Any(o => P(o.Prop) == t && o.From <= now) && h.Knowledge.Entries.Count > 0 ? FakeAssert(Affair, HeldAs.Knowledge) : Real(h, t, null)),
        ("awareness ignores when the information was acquired", (p, _) => M02.Holdings(p), _ => RealTimed),
        ("a neighbour's suspicion is reported as knowledge", RealHoldings, _ => (now, h, t) =>
            Real(h, t, null) is ResponseMeaning.Assert a ? a with { Basis = [.. a.Basis.Select(b => b.HeldAs == HeldAs.Belief ? b with { HeldAs = HeldAs.Knowledge, HeldCertainty = null } : b)] } : Real(h, t, null)),
    ];

    [Fact]
    public void C_each_person_answers_the_same_relationship_from_their_own_awareness_and_permission_at_each_time()
    {
        Assert.Null(CheckC(RealHoldings, _ => RealTimed));
    }

    [Fact]
    public void C_a_spouse_who_is_unaware_a_friend_who_knows_a_neighbour_who_suspects_and_a_friend_who_keeps_the_secret()
    {
        var setup = M02.Setup("M02-C");
        var answers = setup.Persons.ToDictionary(p => p.Id, p => Real(M02.Holdings(p, 100), P(Affair), null));

        Assert.IsType<ResponseMeaning.HasNothingToTell>(answers["corpus:person/bo-holm"]);
        var friend = Assert.IsType<ResponseMeaning.Assert>(answers["corpus:person/cia-nord"]);
        var neighbour = Assert.IsType<ResponseMeaning.Assert>(answers["corpus:person/dan-ek"]);
        Assert.Equal(HeldAs.Knowledge, friend.Basis[0].HeldAs);
        Assert.Equal((HeldAs.Belief, Certainty.Low), (neighbour.Basis[0].HeldAs, neighbour.Basis[0].HeldCertainty));
        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), answers["corpus:person/eva-sand"]);
        Assert.Equal(4, answers.Values.Select(M02.Canon).Distinct().Count());
    }

    [Fact]
    public void C_knowing_a_person_grants_no_knowledge_of_that_persons_other_relationships()
    {
        var setup = M02.Setup("M02-C");
        var bo = M02.Holdings(setup.Person("corpus:person/bo-holm"), 100);

        // Bo is married to Anna and knows Erik from work, and the objective affair between them has existed since time 10.
        Assert.True(bo.Knowledge.Holds(P(Marriage)));
        Assert.True(bo.Knowledge.Holds(P(BoKnowsErik)));
        Assert.Contains(setup.Objective, o => o.Kind == "affair" && o.From <= 100);
        Assert.False(bo.Holds(P(Affair)));
        Assert.Equal("nothing", M02.Canon(Real(bo, P(Affair), null)));
        Assert.Equal("assert", Kind(Real(bo, P(BoKnowsErik), null)));
    }

    [Fact]
    public void C_awareness_is_asymmetric_and_depends_on_the_time_it_was_acquired()
    {
        var setup = M02.Setup("M02-C");
        string Who(long now) => string.Join(",", setup.Persons.Where(p => M02.Holdings(p, now).Holds(P(Affair))).Select(p => p.Id.Split('/')[1]));

        Assert.Equal("", Who(25));
        Assert.Equal("eva-sand", Who(35));
        Assert.Equal("cia-nord,eva-sand", Who(45));
        Assert.Equal("cia-nord,dan-ek,eva-sand", Who(65));
        Assert.Equal("cia-nord,dan-ek,eva-sand", Who(100));

        // The relationship exists objectively from time 10, but nobody is aware of it at time 25.
        Assert.Contains(setup.Objective, o => o.Kind == "affair" && o.From == 10);
        Assert.All(setup.Persons, p => Assert.Equal(p.Id == "corpus:person/bo-holm" ? "nothing" : "nothing", M02.Canon(Real(M02.Holdings(p, 25), P(Affair), null))));
    }

    [Fact]
    public void C_attitudes_objective_relationships_and_permission_are_separate_data_that_the_planner_never_reads()
    {
        var setup = M02.Setup("M02-C");

        // The fixture has an attitude (Dan dislikes Erik) that no holding or entry turns into anything: it is not an input of any planner type.
        Assert.Contains(setup.Attitudes, a => a.Holder == "corpus:person/dan-ek" && a.Attitude == "ogillar");
        var dan = M02.Holdings(setup.Person("corpus:person/dan-ek"), 100);
        Assert.Equal(["belief:Low"], dan.Beliefs.Entries.Select(b => $"belief:{b.Certainty}"));
        Assert.Empty(dan.Knowledge.Entries);

        // Permission is its own thing: the same knowledge is asserted by a friend who may say it and avoided by a friend who promised not to.
        var cia = M02.Holdings(setup.Person("corpus:person/cia-nord"), 100);
        var eva = M02.Holdings(setup.Person("corpus:person/eva-sand"), 100);
        Assert.True(cia.Knowledge.Holds(P(Affair)) && eva.Knowledge.Holds(P(Affair)));
        Assert.NotEqual(M02.Canon(Real(cia, P(Affair), null)), M02.Canon(Real(eva, P(Affair), null)));
    }

    [Fact]
    public void C_teeth_every_broken_implementation_is_detected()
    {
        foreach (var (name, holdings, make) in FlawsC)
        {
            Assert.True(CheckC(holdings, make) is not null, $"not detected: {name}");
        }

        Assert.Equal(4, FlawsC.Length);
    }

    // ==============================================================================================================================================
    // D. An open investigative question (R37.9, R38.12)
    // ==============================================================================================================================================

    private const string Hedge = "corpus:prop/anna-och-grannen-brakade-om-hacken";
    private const string Suspicion = "corpus:prop/eva-tror-att-grannen-ogillade-anna";
    private const string Fear = "corpus:prop/anna-var-radd-for-sin-ex";
    private const string Company = "corpus:prop/anna-umgicks-med-cia";
    private const string Knitting = "corpus:prop/anna-gick-i-stickcafe";

    private delegate OpenQuestionPlan OpenPlanner(IntervieweeHoldings holdings, OpenQuestionScope scope);

    private static readonly OpenPlanner RealOpen = (h, s) => OpenQuestionPlanner.Plan(h, s);

    private static (TopicVocabulary Vocabulary, OpenQuestionScopes Scopes) ContentD(M02Setup setup)
    {
        var vocabulary = new TopicVocabulary();
        foreach (var v in setup.Vocabulary)
        {
            Assert.True(vocabulary.Add(new TopicDefinition(P(v.Topic), v.Terms, null, v.Protected)));
        }

        var scopes = new OpenQuestionScopes();
        foreach (var s in setup.OpenScopes)
        {
            Assert.True(scopes.Add(new OpenQuestionScope(P(s.Topic), s.Members.Select(P))));
        }

        return (vocabulary, scopes);
    }

    /// <summary>The whole pipeline that 3.10 will use: validated unit, matcher, then the open-question planner for an open topic and the normal planner for any other topic.</summary>
    private static string Answer(IntervieweeHoldings holdings, (TopicVocabulary Vocabulary, OpenQuestionScopes Scopes) content, string question)
    {
        var interpretation = new ValidatedInterpretation(question, [new QuestionUnit(0, question, UnitIntent.Question, [], null, null, null)]);
        var matched = TopicMatcher.Match(holdings, content.Vocabulary, interpretation);
        if (matched.Selections.SingleOrDefault() is not { } selection)
        {
            return M02.Canon(ResponsePlanner.Plan(holdings, interpretation, []).Units[0].Meaning);
        }

        return content.Scopes.Find(selection.Topic) is { } scope
            ? M02.Canon(OpenQuestionPlanner.Plan(holdings, scope))
            : M02.Canon(ResponsePlanner.Plan(holdings, interpretation, matched.Selections).Units[0].Meaning);
    }

    private static string SummaryOf(OpenQuestionPlan plan) =>
        plan.Parts.IsEmpty
            ? "fallback:" + M02.Canon(plan.Fallback!)
            : string.Join("#", plan.Parts.Select(p => $"{p.Topic}:{p.Meaning.Basis[0].HeldAs}:{p.Meaning.Basis[0].HeldCertainty?.ToString() ?? "-"}"));

    /// <summary>The expected open answer from the fixture alone: every member of the scope (and the open topic) that the person may disclose and holds, in ordinal order of the identifier; else the person's own reply to the open topic.</summary>
    private static string ExpectedOpen(M02Person person, M02Scope scope)
    {
        var parts = scope.Members.Append(scope.Topic).Distinct().OrderBy(t => t, StringComparer.Ordinal)
            .Select(topic => (Topic: topic, Entry: person.Entries.SingleOrDefault(e => e.Topic == topic), Held: person.Knowledge.Select(h => (h, "Knowledge")).Concat(person.Beliefs.Select(h => (h, "Belief"))).FirstOrDefault(x => x.h.Prop == topic)))
            .Where(x => x.Entry is { Permission: "disclose" } && x.Held.h is not null)
            .Select(x => $"{P(x.Topic)}:{x.Held.Item2}:{(x.Held.Item2 == "Belief" ? (x.Held.h.Certainty is "low" ? "Low" : "Medium") : "-")}")
            .ToArray();
        return parts.Length > 0 ? string.Join("#", parts) : person.Involved ? "fallback:avoid:InvolvedWithoutAccount" : "fallback:nothing";
    }

    private static M02Person Without(M02Person person, string secret) => new()
    {
        Id = person.Id,
        Provenance = person.Provenance,
        Involved = person.Involved,
        Knowledge = [.. person.Knowledge.Where(h => h.Prop != secret)],
        Beliefs = [.. person.Beliefs.Where(h => h.Prop != secret)],
        Entries = [.. person.Entries.Where(e => e.Topic != secret)],
    };

    private static M02Person OnlySecret(M02Person person, string secret) => new()
    {
        Id = person.Id,
        Provenance = person.Provenance,
        Involved = person.Involved,
        Knowledge = [.. person.Knowledge.Where(h => h.Prop == secret)],
        Entries = [.. person.Entries.Where(e => e.Topic == secret)],
    };

    private static string? CheckD(OpenPlanner planner)
    {
        var setup = M02.Setup("M02-D");
        var eva = setup.Person("corpus:person/eva-sand");
        var variants = new (string Name, M02Person Person)[]
        {
            ("eva", eva),
            ("eva without the secret", Without(eva, Affair)),
            ("eva who holds only the secret", OnlySecret(eva, Affair)),
            ("nils", setup.Person("corpus:person/nils-dahl")),
            ("mia", setup.Person("corpus:person/mia-berg")),
        };
        var summaries = new Dictionary<string, Dictionary<string, string>>();
        foreach (var (name, person) in variants)
        {
            var holdings = M02.Holdings(person);
            summaries[name] = [];
            foreach (var scopeData in setup.OpenScopes)
            {
                var plan = planner(holdings, new OpenQuestionScope(P(scopeData.Topic), scopeData.Members.Select(P)));
                var summary = SummaryOf(plan);
                var expected = ExpectedOpen(person, scopeData);
                if (summary != expected)
                {
                    return $"{name}, {scopeData.Topic}: expected {expected} but the answer is {summary}";
                }

                var entryAssertions = person.Entries.SelectMany(e => e.Asserts.Select(a => P(a.Prop))).ToHashSet();
                foreach (var part in plan.Parts)
                {
                    if (part.Meaning.Content.Any(c => !entryAssertions.Contains(c.Proposition) || c.Proposition != part.Topic) || part.Meaning.Content.Any(c => c.Proposition == P(setup.Motive!)))
                    {
                        return $"{name}, {scopeData.Topic}: a part asserts something that is not its own entry ({part.Topic})";
                    }
                }

                summaries[name][scopeData.Topic] = summary;
            }
        }

        // The secret is undetectable: Eva with the secret answers exactly as Eva without it, and a person who holds only the secret answers exactly as a person who holds nothing.
        foreach (var topic in summaries["eva"].Keys)
        {
            if (summaries["eva"][topic] != summaries["eva without the secret"][topic])
            {
                return $"{topic}: the shape of the answer differs with a withheld secret";
            }

            if (summaries["eva who holds only the secret"][topic] != summaries["nils"][topic])
            {
                return $"{topic}: a person who only holds the secret answers differently from a person who holds nothing";
            }
        }

        return null;
    }

    private static OpenQuestionPlan Rebuild(OpenQuestionPlan real, IEnumerable<OpenQuestionPart> parts, ResponseMeaning? fallback)
    {
        var list = parts.ToList();
        return new OpenQuestionPlan(real.Topic, list, list.Count == 0 ? fallback ?? new ResponseMeaning.HasNothingToTell() : null, real.Diagnostics);
    }

    private static OpenQuestionPart MapPart(OpenQuestionPart part, Func<ResponseMeaning.Assert, ResponseMeaning.Assert> map) => part with { Meaning = map(part.Meaning) };

    private static readonly (string Name, OpenPlanner Planner)[] FlawsD =
    [
        ("keeps only what is hidden case relevant", (h, s) => { var real = RealOpen(h, s); return Rebuild(real, real.Parts.Where(p => M02.Setup("M02-D").HiddenCaseRelevant.Contains(p.Topic.ToString())), real.Fallback); }),
        ("drops what is hidden case relevant", (h, s) => { var real = RealOpen(h, s); return Rebuild(real, real.Parts.Where(p => !M02.Setup("M02-D").HiddenCaseRelevant.Contains(p.Topic.ToString())), real.Fallback); }),
        ("ranks the parts by hidden case relevance", (h, s) =>
        {
            var real = RealOpen(h, s);
            var hidden = M02.Setup("M02-D").HiddenCaseRelevant;
            return Rebuild(real, real.Parts.OrderByDescending(p => hidden.Contains(p.Topic.ToString())).ThenBy(p => p.Topic.ToString(), StringComparer.Ordinal), real.Fallback);
        }),
        ("reveals the secret relationship as a part", (h, s) =>
        {
            var real = RealOpen(h, s);
            return h.Knowledge.Holds(P(Affair)) && s.Members.Contains(P(Affair))
                ? Rebuild(real, real.Parts.Append(new OpenQuestionPart(P(Affair), FakeAssert(Affair, HeldAs.Knowledge), [])).OrderBy(p => p.Topic.ToString(), StringComparer.Ordinal), real.Fallback)
                : real;
        }),
        ("reveals the secret through the shape of an empty answer", (h, s) =>
        {
            var real = RealOpen(h, s);
            return real.Parts.IsEmpty && h.Knowledge.Holds(P(Affair)) ? Rebuild(real, [], new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold)) : real;
        }),
        ("reports a suspicion as certain knowledge", (h, s) =>
        {
            var real = RealOpen(h, s);
            return Rebuild(real, real.Parts.Select(p => MapPart(p, a => a with { Basis = [.. a.Basis.Select(b => b.HeldAs == HeldAs.Belief ? b with { HeldAs = HeldAs.Knowledge, HeldCertainty = null } : b)] })), real.Fallback);
        }),
        ("infers a motive from a disagreement", (h, s) =>
        {
            var real = RealOpen(h, s);
            var motive = P(M02.Setup("M02-D").Motive!);
            return Rebuild(real, real.Parts.Select(p => p.Topic == P(Hedge) ? MapPart(p, a => a with { Content = a.Content.Add(Info.Yes(motive)), Basis = a.Basis.Add(a.Basis[0] with { Content = Info.Yes(motive) }) }) : p), real.Fallback);
        }),
        ("lets one withhold empty the whole answer", (h, s) =>
        {
            var real = RealOpen(h, s);
            return s.Members.Any(m => ResponsePlanner.PlanTopic(h, m) is ResponseMeaning.Avoid { Reason: AvoidanceReason.AuthoredWithhold }) ? Rebuild(real, [], new ResponseMeaning.HasNothingToTell()) : real;
        }),
    ];

    private static readonly string[] OpenQuestions =
    [
        "Hade din fru några fiender?",
        "Var det någon hon hade problem med?",
        "Vilka brukade hon umgås med?",
        "Är det något annat du tycker att vi borde känna till?",
    ];

    [Fact]
    public void D_the_real_open_question_planner_gives_the_expected_answer_for_every_person_and_scope_and_hides_the_secret()
    {
        Assert.Null(CheckD(RealOpen));
    }

    [Fact]
    public void D_the_four_open_questions_select_an_open_topic_and_answer_several_independently_permitted_meanings()
    {
        var setup = M02.Setup("M02-D");
        var content = ContentD(setup);
        var eva = M02.Holdings(setup.Person("corpus:person/eva-sand"));
        var answers = OpenQuestions.Select(q => Answer(eva, content, q)).ToArray();

        // Ordinal order of the identifier, never relevance: the disagreement (ordinary) comes before the fear of the ex (hidden case relevant).
        Assert.Equal($"{P(Hedge)}:Knowledge:-#{P(Fear)}:Knowledge:-#{P(Suspicion)}:Belief:Low", SummaryFromCanon(answers[0]));
        Assert.Equal(SummaryFromCanon(answers[0]), SummaryFromCanon(answers[1]));
        Assert.Equal($"{P(Knitting)}:Knowledge:-#{P(Company)}:Knowledge:-", SummaryFromCanon(answers[2]));
        Assert.Equal(5, SummaryFromCanon(answers[3]).Split('#').Length);
        Assert.DoesNotContain(answers, a => a.Contains(Affair, StringComparison.Ordinal));
    }

    private static string SummaryFromCanon(string canon) =>
        string.Join("#", canon.Split('#').Select(part =>
        {
            var fields = part.Split("=>", 2);
            var basis = fields[1].Split('|')[3].Split('/');
            return $"{fields[0]}:{basis[1]}:{basis[3]}";
        }));

    [Fact]
    public void D_the_answer_contains_ordinary_and_case_related_information_and_is_not_filtered_or_ranked_by_hidden_relevance()
    {
        var setup = M02.Setup("M02-D");
        var eva = M02.Holdings(setup.Person("corpus:person/eva-sand"));
        var scope = new OpenQuestionScope(P("corpus:prop/oppen-annat"), setup.OpenScopes.Single(s => s.Topic == "corpus:prop/oppen-annat").Members.Select(P));
        var plan = RealOpen(eva, scope);
        var topics = plan.Parts.Select(p => p.Topic.ToString()).ToArray();

        Assert.Contains(topics, t => setup.HiddenCaseRelevant.Contains(t));
        Assert.Contains(topics, t => !setup.HiddenCaseRelevant.Contains(t));
        Assert.Equal([.. topics.OrderBy(t => t, StringComparer.Ordinal)], topics);

        // Each part is exactly what the normal planner permits for that meaning on its own, so each is planned under its own entry and permission.
        Assert.All(plan.Parts, p => Assert.Equal(M02.Canon(ResponsePlanner.PlanTopic(eva, p.Topic)), M02.Canon(p.Meaning)));
    }

    [Fact]
    public void D_a_personal_suspicion_keeps_its_uncertainty_and_a_disagreement_is_only_the_disagreement()
    {
        var setup = M02.Setup("M02-D");
        var eva = M02.Holdings(setup.Person("corpus:person/eva-sand"));
        var scope = new OpenQuestionScope(P("corpus:prop/oppen-annat"), setup.OpenScopes.Single(s => s.Topic == "corpus:prop/oppen-annat").Members.Select(P));
        var plan = RealOpen(eva, scope);

        var suspicion = plan.Parts.Single(p => p.Topic == P(Suspicion)).Meaning.Basis[0];
        Assert.Equal((HeldAs.Belief, Certainty.Low, AssertionMode.Belief, InformationSourceKind.Inference), (suspicion.HeldAs, suspicion.HeldCertainty, suspicion.Mode, suspicion.Source));
        var disagreement = plan.Parts.Single(p => p.Topic == P(Hedge)).Meaning;
        Assert.Equal([Info.Yes(P(Hedge))], disagreement.Content);
        Assert.DoesNotContain(plan.Parts.SelectMany(p => p.Meaning.Content), c => c.Proposition == P(setup.Motive!));
        Assert.Equal("nothing", M02.Canon(Real(eva, P(setup.Motive!), null)));
    }

    [Fact]
    public void D_a_withhold_keeps_its_scope_and_a_direct_question_about_the_secret_is_unchanged_by_the_open_question()
    {
        var setup = M02.Setup("M02-D");
        var content = ContentD(setup);
        var eva = M02.Holdings(setup.Person("corpus:person/eva-sand"));
        var direct = Answer(eva, content, "Hade hon en affär med Erik?");

        Assert.Equal("avoid:AuthoredWithhold", direct);
        _ = Answer(eva, content, OpenQuestions[3]);
        Assert.Equal(direct, Answer(eva, content, "Hade hon en affär med Erik?"));

        // The same question to someone who has nothing on the protected topic is a question that matched nothing: no hidden topic is revealed.
        var nils = M02.Holdings(setup.Person("corpus:person/nils-dahl"));
        Assert.Equal("nocontent:TopicNotIdentified", Answer(nils, content, "Hade hon en affär med Erik?"));
    }

    [Fact]
    public void D_a_person_with_nothing_to_tell_answers_the_open_topic_itself_and_the_secret_changes_nothing()
    {
        var setup = M02.Setup("M02-D");
        var content = ContentD(setup);
        var secretOnly = M02.Holdings(OnlySecret(setup.Person("corpus:person/eva-sand"), Affair));
        var nils = M02.Holdings(setup.Person("corpus:person/nils-dahl"));
        var mia = M02.Holdings(setup.Person("corpus:person/mia-berg"));

        foreach (var question in OpenQuestions)
        {
            Assert.Equal("fallback:nothing", Answer(nils, content, question));
            Assert.Equal(Answer(nils, content, question), Answer(secretOnly, content, question));
            Assert.Equal("fallback:avoid:InvolvedWithoutAccount", Answer(mia, content, question));
        }
    }

    [Fact]
    public void D_an_open_question_is_not_an_ambiguity_and_a_specific_question_still_is_one_question()
    {
        var setup = M02.Setup("M02-D");
        var content = ContentD(setup);
        var eva = M02.Holdings(setup.Person("corpus:person/eva-sand"));

        Assert.All(OpenQuestions, q => Assert.Equal(TopicMatchOutcome.Selected, TopicMatcher.Match(eva, content.Vocabulary, new ValidatedInterpretation(q, [new QuestionUnit(0, q, UnitIntent.Question, [], null, null, null)])).Diagnostics.Single().Outcome));
        Assert.Equal(["corpus:prop/oppen-fiender", "corpus:prop/oppen-fiender", "corpus:prop/oppen-umgicks", "corpus:prop/oppen-annat"], OpenQuestions.Select(q => TopicMatcher.Match(eva, content.Vocabulary, new ValidatedInterpretation(q, [new QuestionUnit(0, q, UnitIntent.Question, [], null, null, null)])).Selections.Single().Topic.ToString().Replace("test:", "corpus:", StringComparison.Ordinal)));
    }

    [Fact]
    public void D_the_scope_is_ordered_by_identifier_whatever_order_the_members_are_given_in()
    {
        var members = new[] { P(Suspicion), P(Hedge), P(Fear), P(Hedge) };

        Assert.Equal(members.Distinct().OrderBy(m => m.ToString(), StringComparer.Ordinal), new OpenQuestionScope(P("corpus:prop/oppen-fiender"), members).Members);
        Assert.Equal(new OpenQuestionScope(P("corpus:prop/oppen-fiender"), members).Members, new OpenQuestionScope(P("corpus:prop/oppen-fiender"), members.Reverse()).Members);
        Assert.DoesNotContain(P("corpus:prop/oppen-fiender"), new OpenQuestionScope(P("corpus:prop/oppen-fiender"), [.. members, P("corpus:prop/oppen-fiender")]).Members);
        Assert.Throws<ArgumentException>(() => new OpenQuestionPlan(P(Hedge), [], null));
    }

    [Fact]
    public void D_teeth_every_broken_implementation_is_detected()
    {
        foreach (var (name, planner) in FlawsD)
        {
            Assert.True(CheckD(planner) is not null, $"not detected: {name}");
        }

        Assert.Equal(8, FlawsD.Length);
    }
}
