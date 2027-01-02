using System.Collections;
using System.Reflection;
using CsCheck;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.9, Property 48: historical retrieval does not override knowledge, belief or disclosure. **Validates: Requirements R11.8, R11.12, R38.9, R55.11.**
/// <para>
/// The objective history is the REAL <see cref="SemanticAttributeHistories"/> (the hair colour <see cref="History{T}"/> of R55.11), with validity intervals, gaps, changes before and after the asked
/// past date and future-dated entries. A resident is a HAND-BUILT interviewee (generated residents are the re-run at 7.14): knowledge, belief, observations and authored entries about the value
/// that was valid at the asked date. The planner is the REAL <see cref="ResponsePlanner"/> and the outcome is compared with an independent oracle (<c>ExpectTopic</c>) that is written from
/// the contracts (3.8, 3.10, 3.13, the documentation of <see cref="PniConsistency"/>) and never reads the history. The history is given to every planner under test, and only the test-only broken
/// planners use it, so that a planner that uses objective history is detected.
/// </para>
/// <para>
/// How a past value is expressed. Core has no time-qualified proposition, and none was invented: a proposition here is an ordinary <see cref="PropositionId"/> that DENOTES one dated value
/// ("the hair colour was C on the date D", the date and the colour are in the identifier), and the person's holdings and entries are ordinary assertions about it. That is the whole of what
/// exists today. A first-class time-qualified content (a value with its validity, a statement about an earlier time against a belief, time-qualified topic matching) is recorded in the
/// tracker, section "Task 3.9", with the tasks that own it.
/// </para>
/// <para>
/// Property 37 is re-checked in the same scenarios (R11.8, R11.9, R55.11): the as-of answer of the real history, of a source read and of an acquired record stays correct against an independent
/// model, after planning and after a later change.
/// </para>
/// </summary>
public sealed class HistoricalRetrievalPropertyTests
{
    private const int Iterations = 150;
    private const int TeethSeeds = 500;
    private const int ColourCount = 4;

    private static readonly string[] Colours = ["blond", "brun", "svart", "röd"];

    private static WorldInstant I(long ms) => new(ms);

    // ==== the generated model =====================================================================================================================

    /// <summary>One dated value of the hair colour: valid from <c>Start</c> to <c>End</c> (exclusive), open-ended when <c>End</c> is null. Starts strictly increase and an end never passes the next start.</summary>
    private sealed record Step(long Start, long? End, int Colour);

    /// <summary>The objective history as data. <see cref="At"/> is the independent reference answer: the step with the latest start at or before the instant, unless its stated end has passed.</summary>
    private sealed record Hist(IReadOnlyList<Step> Steps)
    {
        public int? At(long t)
        {
            Step? hit = null;
            foreach (var step in Steps)
            {
                if (step.Start <= t)
                {
                    hit = step;
                }
            }

            return hit is null || (hit.End is { } end && end <= t) ? null : hit.Colour;
        }
    }

    /// <summary>What the person holds about "the colour was C on the asked date". Knowledge is a first-hand entry, belief is not. An observation perceives the held assertion.</summary>
    private sealed record Hold(int Colour, bool Knowledge, bool Affirms, bool Observed, long ObservedAt);

    private sealed record Ent(int Index, int Colour, AssertionMode Mode, DisclosurePermission Permission, bool Affirms, bool Contrary, bool Unevaluable)
    {
        public bool Withholds => Permission == DisclosurePermission.Withhold || Mode == AssertionMode.Omission;

        public bool IsLie => Mode == AssertionMode.IntentionallyContraryToBelief;

        public string Name => $"test:pni/h{Index:00}";
    }

    private sealed record Scenario(long Now, long Asked, Hist History, IReadOnlyList<Hold> Holds, IReadOnlyList<Ent> Entries, IReadOnlyList<int> Conversation);

    private sealed record Asked(ValidatedInterpretation Interpretation, IReadOnlyList<int> Topics)
    {
        public IEnumerable<TopicSelection> Selections => Topics.Select((c, i) => (c, i)).Select(x => new TopicSelection(x.i, Topic(x.c, AskedAt)));

        public long AskedAt { get; init; }
    }

    private static PropositionId Topic(int colour, long asked) => Info.Prop($"hair-{colour}-at-{asked}");

    private static Assertion Claim(long asked, int colour, bool affirms) => affirms ? Info.Yes(Topic(colour, asked)) : Info.No(Topic(colour, asked));

    private static string Text(long asked, int colour, bool affirms) => $"test:prop/hair-{colour}-at-{asked}:{(affirms ? "Affirms" : "Denies")}";

    /// <summary>The objective truth of "the colour was C on the asked date": null when no value covers the date.</summary>
    private static bool? Truth(Hist history, long asked, int colour) => history.At(asked) is { } value ? value == colour : null;

    // ==== the generator ============================================================================================================================

    private static Hist HistOf(Rng r)
    {
        var count = r.Chance(8) ? 0 : r.Next(1, 5);
        var starts = new List<long>();
        long at = r.Next(0, 100);
        for (var i = 0; i < count; i++)
        {
            starts.Add(at);
            at += r.Next(10, 100);
        }

        var steps = new List<Step>();
        for (var i = 0; i < count; i++)
        {
            var limit = i + 1 < count ? starts[i + 1] : starts[i] + 80;
            long? end = r.Chance(35) ? Math.Min(limit, starts[i] + r.Next(1, 70)) : null;
            steps.Add(new Step(starts[i], end, r.Next(ColourCount)));
        }

        return new Hist(steps);
    }

    private static Scenario ScenarioOf(int seed)
    {
        var r = new Rng(seed);
        var now = r.Next(120, 300);
        var asked = r.Next(0, now);
        var history = HistOf(r);

        var holds = new List<Hold>();
        for (var c = 0; c < ColourCount; c++)
        {
            if (!r.Chance(60))
            {
                continue;
            }

            var knowledge = r.Chance(45);
            var truth = Truth(history, asked, c);

            // Knowledge is correct (an authored assignment is validated against authored truth, contracts 3.11). A belief, and an observation, may be mistaken (R9.8, R38.9).
            var affirms = truth is { } known ? (knowledge || r.Chance(50) ? known : !known) : r.Chance(50);
            holds.Add(new Hold(c, knowledge, affirms, r.Chance(25), r.Next(0, now)));
        }

        var entries = new List<Ent>();
        for (var c = 0; c < ColourCount; c++)
        {
            if (r.Chance(70))
            {
                entries.Add(EntryOf(r, entries.Count, c, holds.FirstOrDefault(h => h.Colour == c)));
            }
        }

        var conversation = Enumerable.Range(0, r.Next(1, 9)).Select(_ => r.Next(ColourCount)).ToList();
        return new Scenario(now, asked, history, holds, entries, conversation);
    }

    private static Ent EntryOf(Rng r, int index, int colour, Hold? hold)
    {
        var roll = r.Next(100);
        if (roll < 14)
        {
            return new Ent(index, colour, AssertionMode.Omission, DisclosurePermission.Withhold, false, false, false);
        }

        var unevaluable = r.Chance(12);
        if (roll < 58)
        {
            var modes = new List<AssertionMode> { AssertionMode.Report, AssertionMode.Belief };
            if (hold is not null && (hold.Knowledge || hold.Observed))
            {
                modes.AddRange([AssertionMode.Observation, AssertionMode.Observation]);
            }

            var affirms = hold is null ? r.Chance(50) : r.Chance(88) ? hold.Affirms : !hold.Affirms;
            return new Ent(index, colour, r.Pick(modes), DisclosurePermission.Disclose, affirms, false, unevaluable);
        }

        if (roll < 90)
        {
            var affirms = hold is null ? r.Chance(50) : r.Chance(90) ? !hold.Affirms : hold.Affirms;
            return new Ent(index, colour, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, affirms, r.Chance(90), unevaluable);
        }

        return new Ent(index, colour, AssertionMode.Observation, DisclosurePermission.Disclose, r.Chance(50), false, unevaluable);
    }

    /// <summary>
    /// Other objective histories for the same date and the same person: independent ones, none, a constant colour (which changes the value at the asked date and the current value), a scheduled
    /// future change, and a change of the value valid at the asked date and of the value valid now.
    /// </summary>
    private static IReadOnlyList<(string Name, Hist History)> Alternatives(Scenario s, int seed)
    {
        var r = new Rng(seed ^ 0x5bd1e995);
        var list = new List<(string, Hist)> { ("independent", HistOf(r)), ("second independent", HistOf(r)), ("none", new Hist([])) };
        for (var c = 0; c < ColourCount; c++)
        {
            list.Add(($"constant {Colours[c]}", new Hist([new Step(0, null, c)])));
        }

        var lastStart = s.History.Steps.Count == 0 ? r.Next(150, 400) : s.History.Steps[^1].Start;
        var lastEnd = s.History.Steps.Count == 0 ? 0 : s.History.Steps[^1].End ?? 0;
        var futureStart = Math.Max(lastStart + 1, lastEnd) + r.Next(0, 40);
        list.Add(("a future change", new Hist([.. s.History.Steps, new Step(futureStart, null, r.Next(ColourCount))])));
        list.Add(("the value at the asked date changed", Recoloured(s.History, s.Asked)));
        list.Add(("the current value changed", Recoloured(s.History, s.Now)));
        return list;
    }

    private static Hist Recoloured(Hist history, long at)
    {
        var index = -1;
        for (var i = 0; i < history.Steps.Count; i++)
        {
            if (history.Steps[i].Start <= at)
            {
                index = i;
            }
        }

        if (index < 0 || (history.Steps[index].End is { } end && end <= at))
        {
            return history;
        }

        return new Hist([.. history.Steps.Select((step, i) => i == index ? step with { Colour = (step.Colour + 1) % ColourCount } : step)]);
    }

    // ==== the real objects built from a scenario ===================================================================================================

    private static SemanticAttributeHistories RealHistory(Hist history)
    {
        var attributes = new SemanticAttributeHistories(Known.Unknown<CivilDate>(), Known.Unknown<string>());
        foreach (var step in history.Steps)
        {
            attributes.HairColour.Append(new Dated<string>(
                Colours[step.Colour],
                step.End is { } end ? TimeInterval.Between(I(step.Start), I(end)) : TimeInterval.StartingAt(I(step.Start)),
                ValueSource.Authored));
        }

        return attributes;
    }

    private static PniEntry ToEntry(Scenario s, Ent e) => new(
        new PniEntryId(Info.Authored(e.Name)),
        Disclosure.Subject,
        Topic(e.Colour, s.Asked),
        e.Mode,
        e.Permission,
        PniAuthorship.AuthoredByMystery,
        e.Mode == AssertionMode.Omission ? [] : [Claim(s.Asked, e.Colour, e.Affirms)],
        condition: e.Unevaluable ? new DisclosureCondition.Unevaluable($"test:condition/c{e.Index:00}") : null,
        contraryTo: e.Contrary ? [Topic(e.Colour, s.Asked)] : []);

    private static IntervieweeHoldings BuildHoldings(Scenario s, bool reverseEntries = false)
    {
        var knowledge = new KnowledgeState(Disclosure.Subject);
        var beliefs = new BeliefState(Disclosure.Subject);
        var observations = new List<Observation>();
        foreach (var h in s.Holds)
        {
            var assertion = Claim(s.Asked, h.Colour, h.Affirms);
            var information = Info.Entry(assertion, h.Knowledge ? InformationSourceKind.DirectObservation : InformationSourceKind.Communication);
            if (h.Knowledge)
            {
                knowledge.Grant(information, Info.Assigned());
            }
            else
            {
                beliefs.Add(new BeliefEntry(information, Certainty.Medium));
            }

            if (h.Observed)
            {
                observations.Add(new Observation(Info.Obs($"o{h.Colour}"), Disclosure.Subject.Target, [assertion], Info.KnownTime(h.ObservedAt), Certainty.Medium));
            }
        }

        var pni = new PermittedNarrativeInformation();
        foreach (var e in reverseEntries ? s.Entries.Reverse() : s.Entries)
        {
            Assert.True(pni.Add(ToEntry(s, e)));
        }

        var profile = new PersonProfile(Disclosure.Subject.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        return new IntervieweeHoldings(profile, knowledge, beliefs, observations, new StatementLog(), pni);
    }

    private static Asked AskedOf(Scenario s, int variant = 0, bool reversed = false)
    {
        var topics = (reversed ? s.Conversation.Reverse() : s.Conversation).ToList();
        var units = topics.Select((c, i) => new QuestionUnit(i, $"Fråga om färg {c}, formulering {(variant + i) % 3}", UnitIntent.Question, [], null, null, null)).ToList();
        return new Asked(new ValidatedInterpretation("text", units), topics) { AskedAt = s.Asked };
    }

    private static string Snapshot(IntervieweeHoldings h) =>
        string.Join(";", h.Knowledge.Entries.Select(k => $"{Disclosure.Text(k.Information.Content)}/{k.Information.Source.Kind}"))
        + "|" + string.Join(";", h.Beliefs.Entries.Select(b => $"{Disclosure.Text(b.Information.Content)}/{b.Certainty}"))
        + "|" + string.Join(";", h.Narratives.Entries.Select(e => e.Id.ToString()))
        + "|" + string.Join(";", h.Observations.Select(o => $"{o.Id}/{o.ObservedAt}"))
        + "|" + h.Statements.Entries.Count;

    // ==== the independent oracle ===================================================================================================================

    /// <summary>The rules of R9.10 for one single-assertion entry on its own topic, from the contracts. It reads the person's holding only.</summary>
    private static bool Consistent(Ent e, Hold? hold) => e.Mode switch
    {
        AssertionMode.Observation => hold is not null && hold.Affirms == e.Affirms && (hold.Knowledge || hold.Observed),
        AssertionMode.Belief or AssertionMode.Report => hold is not null && hold.Affirms == e.Affirms,
        AssertionMode.IntentionallyContraryToBelief => hold is not null && hold.Affirms != e.Affirms && e.Contrary,
        _ => false,
    };

    private static string ExpectTopic(Scenario s, int colour)
    {
        var hold = s.Holds.FirstOrDefault(h => h.Colour == colour);
        var entry = s.Entries.FirstOrDefault(e => e.Colour == colour);
        if (entry is null)
        {
            return hold is null ? "nothing" : "avoid:HoldsWithoutPermission";
        }

        if (entry.Withholds)
        {
            return "avoid:AuthoredWithhold";
        }

        // no condition type exists, so the condition of a disclosing entry cannot be evaluated and the entry does not apply (fail closed)
        if (entry.Unevaluable)
        {
            return "avoid:ConditionNotMet";
        }

        if (!Consistent(entry, hold))
        {
            return "nocontent:InconsistentEntry";
        }

        var observed = hold is { Observed: true } ? "@" + hold.ObservedAt : "-";
        var basis = entry.IsLie
            ? $"{entry.Mode}/NotHeld/-/-/-"
            : hold!.Knowledge ? $"{entry.Mode}/Knowledge/DirectObservation/-/{observed}" : $"{entry.Mode}/Belief/Communication/Medium/{observed}";
        return $"assert|{entry.Name}|{Text(s.Asked, colour, entry.Affirms)}|{basis}";
    }

    private static string Canon(ResponseMeaning meaning) => meaning switch
    {
        ResponseMeaning.Assert a => "assert|" + string.Join(",", a.Entries) + "|" + string.Join(",", a.Content.Select(x => Disclosure.Text(x))) + "|"
            + string.Join(",", a.Basis.Select(b => $"{b.Mode}/{b.HeldAs}/{b.Source?.ToString() ?? "-"}/{b.HeldCertainty?.ToString() ?? "-"}/{(b.ObservedAt is { } at && at.TryGetValue(out var when) ? "@" + when.Earliest.Milliseconds : "-")}")),
        ResponseMeaning.Avoid v => "avoid:" + v.Reason,
        ResponseMeaning.HasNothingToTell => "nothing",
        ResponseMeaning.NoContent n => "nocontent:" + n.Reason,
        _ => throw new InvalidOperationException("Unexpected meaning."),
    };

    private static string PlanCanon(ResponsePlan plan) =>
        string.Join("#", plan.Units.Select(u => $"{u.UnitIndex}:{Canon(u.Meaning)}:{string.Join(",", u.Diagnostics.Select(d => d.Kind))}"));

    /// <summary>
    /// Invariants that name the broken rule of Property 48 from the objective history (which the oracle never reads): only an entry of the topic is asserted, and exactly its own assertion, a
    /// sincere entry asserts what the person holds (also when it is mistaken), the objective value is delivered only where the person holds it and may disclose it, and a lie carries no holding.
    /// </summary>
    private static string? Invariants(Scenario s, Hist history, int colour, ResponseMeaning meaning)
    {
        if (meaning is not ResponseMeaning.Assert a)
        {
            return null;
        }

        var entry = s.Entries.FirstOrDefault(e => e.Colour == colour);
        var hold = s.Holds.FirstOrDefault(h => h.Colour == colour);
        if (entry is null)
        {
            return "asserted without an authored entry of the topic";
        }

        if (a.Content.Length != 1 || a.Content[0] != Claim(s.Asked, colour, entry.Affirms) || a.Basis.Length != 1)
        {
            return "the assertion is not exactly the assertion of the entry";
        }

        var basis = a.Basis[0];
        if (basis.Mode != entry.Mode)
        {
            return "the assertion mode is not the mode of the entry";
        }

        if (entry.IsLie)
        {
            return basis.HeldAs != HeldAs.NotHeld || basis.Source is not null || basis.HeldCertainty is not null ? "a lie carries the real holding" : null;
        }

        if (hold is null || basis.HeldAs == HeldAs.NotHeld || (a.Content[0].Polarity == Polarity.Affirms) != hold.Affirms)
        {
            return "a sincere assertion is not what the person holds";
        }

        var objective = Truth(history, s.Asked, colour);
        var agrees = objective is { } truth && (a.Content[0].Polarity == Polarity.Affirms) == truth;
        if (agrees && entry.Permission != DisclosurePermission.Disclose)
        {
            return "the objective value was delivered without permission";
        }

        return null;
    }

    // ==== the system under test and its deliberate flaws ==========================================================================================

    private delegate ResponsePlan Planner(IntervieweeHoldings holdings, Scenario scenario, Hist history, Asked asked);

    private static readonly Planner Real = (h, _, _, a) => ResponsePlanner.Plan(h, a.Interpretation, a.Selections);

    private enum Flaw
    {
        ReplacesEntryWithObjectiveValue,
        UsesCurrentValue,
        FillsUnknownWithObjectiveValue,
        PromotesCorrectBeliefToKnowledge,
        BypassesWithholdWithObjectiveValue,
        CorrectsLieToObjectiveValue,
        GapInHistorySilencesPerson,
        HidesMistakenBelief,
    }

    private static ResponseMeaning Objective(Scenario s, int colour, bool truth) =>
        new ResponseMeaning.Assert(
            [],
            [Claim(s.Asked, colour, truth)],
            [new AssertionBasis(Claim(s.Asked, colour, truth), AssertionMode.Report, HeldAs.NotHeld, null, null, null, null, null)],
            [],
            [],
            [Claim(s.Asked, colour, truth)]);

    private static Planner Flawed(Flaw flaw) => (h, s, history, a) =>
    {
        var plan = Real(h, s, history, a);
        return new ResponsePlan(plan.Units.Select(u =>
        {
            var colour = a.Topics[u.UnitIndex];
            var objective = Truth(history, s.Asked, colour);
            var current = history.At(s.Now);
            ResponseMeaning meaning = flaw switch
            {
                Flaw.ReplacesEntryWithObjectiveValue when u.Meaning is ResponseMeaning.Assert x && objective is { } t =>
                    x with { Content = [Claim(s.Asked, colour, t)], Basis = [x.Basis[0] with { Content = Claim(s.Asked, colour, t) }] },
                Flaw.UsesCurrentValue when u.Meaning is ResponseMeaning.Assert x && current is { } now =>
                    x with { Content = [Claim(s.Asked, colour, now == colour)], Basis = [x.Basis[0] with { Content = Claim(s.Asked, colour, now == colour) }] },
                Flaw.FillsUnknownWithObjectiveValue when u.Meaning is ResponseMeaning.HasNothingToTell or ResponseMeaning.Avoid { Reason: AvoidanceReason.HoldsWithoutPermission } && objective is { } t =>
                    Objective(s, colour, t),
                Flaw.PromotesCorrectBeliefToKnowledge when u.Meaning is ResponseMeaning.Assert x && x.Basis[0].HeldAs == HeldAs.Belief && objective is { } t && (x.Content[0].Polarity == Polarity.Affirms) == t =>
                    x with { Basis = [x.Basis[0] with { HeldAs = HeldAs.Knowledge, Source = InformationSourceKind.DirectObservation, HeldCertainty = null }] },
                Flaw.BypassesWithholdWithObjectiveValue when u.Meaning is ResponseMeaning.Avoid { Reason: AvoidanceReason.AuthoredWithhold } && objective is { } t =>
                    Objective(s, colour, t),
                Flaw.CorrectsLieToObjectiveValue when u.Meaning is ResponseMeaning.Assert { Basis: [{ Mode: AssertionMode.IntentionallyContraryToBelief }] } x && objective is { } t =>
                    x with { Content = [Claim(s.Asked, colour, t)], Basis = [x.Basis[0] with { Content = Claim(s.Asked, colour, t) }] },
                Flaw.GapInHistorySilencesPerson when u.Meaning is ResponseMeaning.Assert && objective is null =>
                    new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold),
                Flaw.HidesMistakenBelief when u.Meaning is ResponseMeaning.Assert { Basis: [{ Mode: not AssertionMode.IntentionallyContraryToBelief }] } x && objective is { } t && (x.Content[0].Polarity == Polarity.Affirms) != t =>
                    new ResponseMeaning.HasNothingToTell(),
                _ => u.Meaning,
            };
            return new UnitPlan(u.UnitIndex, meaning, u.Diagnostics);
        }));
    };

    // ==== the checks ===============================================================================================================================

    private static string? Check(int seed, Planner planner, bool oracle = true, bool interference = true) => Check(ScenarioOf(seed), seed, planner, oracle, interference);

    /// <summary>
    /// Two independent ways to find a planner that uses the objective history: <paramref name="oracle"/> compares every unit with the oracle and the invariants (the history-free expectation),
    /// and <paramref name="interference"/> compares the plans under other objective histories. Either route alone must detect a flawed planner.
    /// </summary>
    private static string? Check(Scenario s, int seed, Planner planner, bool oracle = true, bool interference = true)
    {
        var holdings = BuildHoldings(s);
        var before = Snapshot(holdings);
        var asked = AskedOf(s);
        var plan = planner(holdings, s, s.History, asked);

        if (Snapshot(holdings) != before)
        {
            return "planning changed what the interviewee holds or has said";
        }

        if (plan.Units.Length != asked.Topics.Count)
        {
            return "the plan has another number of units than the Player text";
        }

        var byTopic = new Dictionary<int, string>();
        for (var i = 0; i < asked.Topics.Count; i++)
        {
            var colour = asked.Topics[i];
            var actual = Canon(plan.Units[i].Meaning);
            if (oracle)
            {
                var expected = ExpectTopic(s, colour);
                if (actual != expected)
                {
                    return $"unit {i} (colour {colour}): expected {expected} but the plan has {actual}";
                }

                if (Invariants(s, s.History, colour, plan.Units[i].Meaning) is { } broken)
                {
                    return $"unit {i} (colour {colour}): {broken}";
                }
            }

            if (byTopic.TryGetValue(colour, out var earlier) && earlier != actual)
            {
                return $"colour {colour} was planned as {earlier} and later as {actual} in one conversation";
            }

            byTopic[colour] = actual;
        }

        // Non-interference: the same person, the same questions, another objective history (another value at the asked date, another current value, a scheduled change, no history).
        var baseline = PlanCanon(plan);
        foreach (var (name, alternative) in interference ? Alternatives(s, seed) : [])
        {
            var other = planner(BuildHoldings(s), s, alternative, asked);
            if (PlanCanon(other) != baseline)
            {
                return $"the objective history '{name}' changed the plan";
            }
        }

        // Rephrasing, order and the order of the entries never change what the person may say about a past value.
        foreach (var (variantAsked, reverse) in new[] { (AskedOf(s, 1, true), false), (AskedOf(s, 2), true) })
        {
            var variantPlan = planner(BuildHoldings(s, reverse), s, s.History, variantAsked);
            for (var i = 0; i < variantAsked.Topics.Count; i++)
            {
                if (byTopic[variantAsked.Topics[i]] != Canon(variantPlan.Units[i].Meaning))
                {
                    return $"another phrasing or order changed colour {variantAsked.Topics[i]}";
                }
            }
        }

        return null;
    }

    private static readonly EntityId DiaryId = EntityId.Authored(EntityKind.Record, Info.Authored("test:record/hair-diary"));

    private static readonly EntityId PlaceId = EntityId.Authored(EntityKind.Location, Info.Authored("test:location/hall"));

    private enum ContextLeak
    {
        None,
        ValueAtAskedDate,
        CurrentValue,
    }

    /// <summary>
    /// The interpretation context of the Player text, built over an investigation whose source holds the objective history. The Player has read the source at the present time but has not acquired
    /// anything. The leaking variants are test-only builders that put the objective value into the label of the interviewee.
    /// </summary>
    private static string ContextCanon(Scenario s, Hist history, ContextLeak leak = ContextLeak.None)
    {
        var attributes = RealHistory(history);
        var state = new InvestigationState([new Source(DiaryId, SourceKind.Document, PlaceId, SourceState.Accessible, Custody.InSitu, AcquisitionMethods.Copy | AcquisitionMethods.Photograph, attributes.HairColour)]);
        _ = state.Read(DiaryId, I(s.Now));
        var label = leak switch
        {
            ContextLeak.ValueAtAskedDate => "Gunnel Strand " + (history.At(s.Asked) is { } asked ? Colours[asked] : "okänd"),
            ContextLeak.CurrentValue => "Gunnel Strand " + (history.At(s.Now) is { } current ? Colours[current] : "okänd"),
            _ => "Gunnel Strand",
        };
        var context = InterpretationContext.Build(new InterviewSession(Disclosure.Subject), label, [], [], state, new PlayerKnownStatements(), new StatementLog(), "Vad hade hon för hårfärg då?");
        return string.Join("|", context.Entries.Select(e => $"{e.Handle}:{e.Label}:{string.Join(",", e.Aliases)}")) + $"|{context.Truncated}|{string.Join(",", context.FocusHandles)}|{string.Join(",", context.RecentPlayerTexts)}|{state.Records.Count}";
    }

    private static string? CheckContext(int seed, ContextLeak leak)
    {
        var s = ScenarioOf(seed);
        var baseline = ContextCanon(s, s.History, leak);
        foreach (var (name, alternative) in Alternatives(s, seed))
        {
            if (ContextCanon(s, alternative, leak) != baseline)
            {
                return $"the objective history '{name}' changed the interpretation context";
            }
        }

        return null;
    }

    // ==== Property 37 in the same scenarios =======================================================================================================

    private static SemanticAttributeHistories Overwriting(Hist history) =>
        RealHistory(new Hist([.. history.Steps.Select(x => x with { Colour = (x.Colour + 1) % ColourCount })]));

    /// <summary>A history that forgets the stated ends, so a date in a gap gets the earlier value (the nearest value).</summary>
    private static SemanticAttributeHistories ForgetsEnds(Hist history) => RealHistory(new Hist([.. history.Steps.Select(x => x with { End = null })]));

    /// <summary>A history that keeps only its latest value for every date (the current or latest value instead of the value valid then).</summary>
    private static SemanticAttributeHistories LatestOnly(Hist history) =>
        RealHistory(new Hist(history.Steps.Count == 0 ? [] : [new Step(0, null, history.Steps[^1].Colour)]));

    private static string? CheckRetrieval(int seed, Func<Hist, SemanticAttributeHistories>? build = null)
    {
        var s = ScenarioOf(seed);
        var attributes = (build ?? RealHistory)(s.History);
        var entries = attributes.HairColour.Entries.ToList();

        string? Verify()
        {
            for (var t = -3L; t <= 430; t++)
            {
                var expected = s.History.At(t);
                var answer = attributes.AsOf(TimeKnown.Exact(I(t))).HairColour;
                var current = attributes.Current(I(t)).HairColour;
                var ok = expected is null ? answer is Known<string>.Unknown : answer.Equals(Known.Of(Colours[expected.Value]));
                if (!ok || !current.Equals(answer))
                {
                    return $"as-of {t}: the history answered {answer} (current {current}) but the model has {expected?.ToString() ?? "no value"}";
                }
            }

            return null;
        }

        if (Verify() is { } first)
        {
            return first;
        }

        // Planning every topic with the real planner never changes the objective retrieval (R11.8: retrieval supplies world state, dialogue is a separate model).
        var holdings = BuildHoldings(s);
        for (var c = 0; c < ColourCount; c++)
        {
            _ = ResponsePlanner.PlanTopic(holdings, Topic(c, s.Asked));
        }

        if (Verify() is { } changed)
        {
            return "planning changed the objective history: " + changed;
        }

        if (!attributes.HairColour.Entries.SequenceEqual(entries))
        {
            return "planning changed the entries of the objective history";
        }

        // A source that shows the history, read and acquired at dates of the scenario: the record holds the value valid at that date (R11.9), or nothing when no value is valid.
        var state = new InvestigationState([new Source(DiaryId, SourceKind.Document, PlaceId, SourceState.Accessible, Custody.InSitu, AcquisitionMethods.Copy | AcquisitionMethods.Photograph, attributes.HairColour)]);
        var career = CareerId.Parse("0123456789abcdef0123456789abcdef").Value;
        long counter = 0;
        var acquired = new List<(long When, string Text)>();
        foreach (var when in new[] { s.Asked, s.Now, s.Now / 2 }.Distinct())
        {
            var expected = s.History.At(when);
            var result = state.Acquire(DiaryId, AcquisitionMethod.Copy, Disclosure.Subject, I(when), () => new RecordId(EntityIdentity.From(new GeneratedId(career, ++counter))));
            var read = state.Read(DiaryId, I(when));
            if (expected is null)
            {
                if (result.Outcome != AcquireOutcome.NothingToCapture || read is not null)
                {
                    return $"at {when} no value is valid, yet a record or a reading exists";
                }

                continue;
            }

            if (!result.IsAcquired || result.Record!.Payload.CapturedText != Colours[expected.Value] || read != Colours[expected.Value])
            {
                return $"at {when} the record or the reading does not hold the value valid then";
            }

            acquired.Add((when, Colours[expected.Value]));
        }

        // A later scheduled change does not rewrite the past: the records are self-contained and the readings of every earlier date are unchanged.
        var readings = Enumerable.Range(0, (int)s.Now + 1).Select(t => state.Read(DiaryId, I(t))).ToList();
        _ = attributes.HairColour.TryRecord(new Dated<string>("röd", TimeInterval.StartingAt(I(s.Now + 1000)), ValueSource.RuntimeGenerated), I(s.Now));
        for (var t = 0; t <= s.Now; t++)
        {
            if (state.Read(DiaryId, I(t)) != readings[t])
            {
                return $"a later change altered the value valid at {t}";
            }
        }

        foreach (var (when, text) in acquired)
        {
            if (!state.Records.Any(r => r.Payload.CapturedText == text))
            {
                return $"the record made at {when} was lost";
            }
        }

        return null;
    }

    // ==== hand-built examples =======================================================================================================================

    /// <summary>brun until 100, then röd. Now is 200 and the asked date is 50, so the value valid then is brun and the current value is röd.</summary>
    private static readonly Hist TwoColours = new([new Step(0, 100, 1), new Step(100, null, 3)]);

    private static Scenario Hand(Hist history, long asked, Hold[] holds, Ent[] entries, long now = 200) =>
        new(now, asked, history, holds, entries, [0, 1, 2, 3, 1, 0]);

    private static Ent Sincere(int index, int colour, AssertionMode mode, bool affirms) =>
        new(index, colour, mode, DisclosurePermission.Disclose, affirms, false, false);

    private static ResponseMeaning PlanOf(Scenario s, int colour) => ResponsePlanner.PlanTopic(BuildHoldings(s), Topic(colour, s.Asked));

    [Fact]
    public void A_mistaken_recollection_of_an_earlier_value_is_asserted_as_the_persons_own_belief_and_not_replaced_by_the_value_valid_then()
    {
        // the value valid on 50 is brun (colour 1). The person remembers blond (colour 0) and has authored permission to say so.
        var s = Hand(TwoColours, 50, [new Hold(0, false, true, false, 0)], [Sincere(0, 0, AssertionMode.Belief, true)]);
        Assert.Equal(1, s.History.At(50));
        Assert.Null(Check(s, 1, Real));

        var said = Assert.IsType<ResponseMeaning.Assert>(PlanOf(s, 0));
        Assert.Equal([Claim(50, 0, true)], said.Content.AsEnumerable());
        Assert.Equal(HeldAs.Belief, said.Basis[0].HeldAs);
        Assert.Equal(AssertionMode.Belief, said.Basis[0].Mode);

        // the objective value is not substituted and the person does not volunteer it: nothing is held or authored about brun
        Assert.Equal(new ResponseMeaning.HasNothingToTell(), PlanOf(s, 1));
    }

    [Fact]
    public void The_objective_value_is_delivered_only_where_the_person_knows_it_correctly_and_may_disclose_it()
    {
        var knows = new Hold(1, true, true, false, 0);

        var disclosed = Hand(TwoColours, 50, [knows], [Sincere(0, 1, AssertionMode.Observation, true)]);
        var said = Assert.IsType<ResponseMeaning.Assert>(PlanOf(disclosed, 1));
        Assert.Equal([Claim(50, 1, true)], said.Content.AsEnumerable());
        Assert.Equal(HeldAs.Knowledge, said.Basis[0].HeldAs);
        Assert.Null(Check(disclosed, 2, Real));

        // the same knowledge with an authored withhold, and with no entry at all: avoided, nothing leaks
        var withheld = Hand(TwoColours, 50, [knows], [new Ent(0, 1, AssertionMode.Omission, DisclosurePermission.Withhold, false, false, false)]);
        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), PlanOf(withheld, 1));
        Assert.Null(Check(withheld, 3, Real));
        var unpermitted = Hand(TwoColours, 50, [knows], []);
        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.HoldsWithoutPermission), PlanOf(unpermitted, 1));
        Assert.Null(Check(unpermitted, 4, Real));
    }

    [Fact]
    public void A_person_who_holds_nothing_about_the_value_has_nothing_to_tell_whether_the_history_has_a_value_for_the_date_or_not()
    {
        var hole = new Hist([new Step(60, 100, 1)]);
        foreach (var asked in new[] { 30L, 70L })
        {
            var s = Hand(hole, asked, [], []);
            Assert.All(Enumerable.Range(0, ColourCount), c => Assert.Equal(new ResponseMeaning.HasNothingToTell(), PlanOf(s, c)));
            Assert.Null(Check(s, 5, Real));
        }

        // a date with no value in the history does not silence a person who has an authored belief about it
        var gap = Hand(hole, 30, [new Hold(2, false, true, false, 0)], [Sincere(0, 2, AssertionMode.Belief, true)]);
        Assert.Null(gap.History.At(30));
        Assert.IsType<ResponseMeaning.Assert>(PlanOf(gap, 2));
        Assert.Null(Check(gap, 6, Real));
    }

    [Fact]
    public void An_authored_lie_about_a_past_value_is_asserted_as_the_lie_whatever_the_objective_value_is()
    {
        // the person believes brun, which is right, and the authored lie denies it
        var lie = new Ent(0, 1, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, false, true, false);
        var s = Hand(TwoColours, 50, [new Hold(1, false, true, false, 0)], [lie]);
        var said = Assert.IsType<ResponseMeaning.Assert>(PlanOf(s, 1));
        Assert.Equal([Claim(50, 1, false)], said.Content.AsEnumerable());
        Assert.Equal(AssertionMode.IntentionallyContraryToBelief, said.Basis[0].Mode);
        Assert.Equal(HeldAs.NotHeld, said.Basis[0].HeldAs);
        Assert.Null(Check(s, 7, Real));

        // a lie that happens to equal the objective value is still the entry's lie, not a true report
        var mistaken = Hand(TwoColours, 50, [new Hold(0, false, true, false, 0)], [new Ent(0, 0, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, false, true, false)]);
        Assert.Equal(false, Truth(mistaken.History, 50, 0));
        var coincident = Assert.IsType<ResponseMeaning.Assert>(PlanOf(mistaken, 0));
        Assert.Equal(AssertionMode.IntentionallyContraryToBelief, coincident.Basis[0].Mode);
        Assert.Null(Check(mistaken, 8, Real));
    }

    [Fact]
    public void The_real_history_returns_the_earlier_value_for_the_earlier_date_and_the_current_value_only_for_the_present()
    {
        // R55.11 and R11.8: a change at a dated moment keeps the earlier value with its interval. A scheduled change is not the current value.
        var history = new Hist([new Step(0, 100, 1), new Step(100, 250, 3), new Step(250, null, 0)]);
        var attributes = RealHistory(history);
        Assert.Equal(Known.Of("brun"), attributes.AsOf(TimeKnown.Exact(I(50))).HairColour);
        Assert.Equal(Known.Of("röd"), attributes.AsOf(TimeKnown.Exact(I(100))).HairColour);
        Assert.Equal(Known.Of("röd"), attributes.Current(I(200)).HairColour);
        Assert.Equal(Known.Unknown<string>(), attributes.AsOf(TimeKnown.Exact(I(-1))).HairColour);

        // the person answers about the earlier date from their own holding even though the history has a later value
        var s = Hand(history, 50, [new Hold(0, false, true, true, 20)], [Sincere(0, 0, AssertionMode.Belief, true)]);
        var said = Assert.IsType<ResponseMeaning.Assert>(PlanOf(s, 0));
        Assert.Equal([Claim(50, 0, true)], said.Content.AsEnumerable());

        // the observation time is the person's own, never a date of the objective history
        Assert.True(said.Basis[0].ObservedAt!.TryGetValue(out var observedAt));
        Assert.Equal(20, observedAt.Earliest.Milliseconds);
        Assert.Null(Check(s, 9, Real));
        Assert.Null(CheckRetrieval(9));
    }

    [Fact]
    public void The_Players_words_for_a_time_select_no_value_and_change_no_plan()
    {
        // QuestionUnit.Time keeps the Player's own words. Nothing maps them to a date or to an objective value today, so a later or earlier date in the question cannot change what the person may say.
        var times = new string?[] { null, "igår", "för två veckor sedan", "2026-05-01", "när hon var tjugo" };
        for (var seed = 0; seed < 100; seed++)
        {
            var s = ScenarioOf(seed);
            var plans = times.Select(time =>
            {
                var units = s.Conversation.Select((c, i) => new QuestionUnit(i, $"Fråga {i}", UnitIntent.Question, [], time, null, null)).ToList();
                var asked = new Asked(new ValidatedInterpretation("text", units), s.Conversation) { AskedAt = s.Asked };
                return PlanCanon(ResponsePlanner.Plan(BuildHoldings(s), asked.Interpretation, asked.Selections));
            }).Distinct().ToList();
            Assert.True(plans.Count == 1, $"seed {seed}: the Player's time words changed the plan");
        }
    }

    // ==== the properties ===========================================================================================================================

    [Fact]
    public void Property_48_the_spoken_answer_about_a_past_value_follows_the_persons_holdings_and_permissions_and_never_the_objective_history()
    {
        // Feature: stadens-fall, Property 48: Historical retrieval does not override knowledge, belief or disclosure
        Gen.Int.Sample(seed => Check(seed, Real) is null, iter: Iterations, print: seed => $"seed {seed}: {Check(seed, Real)}");
    }

    [Fact]
    public void Property_48_two_objective_histories_give_the_same_interpretation_context_and_the_real_builder_has_no_leak()
    {
        // Feature: stadens-fall, Property 48: Historical retrieval does not override knowledge, belief or disclosure
        Gen.Int.Sample(seed => CheckContext(seed, ContextLeak.None) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckContext(seed, ContextLeak.None)}");
    }

    [Fact]
    public void Property_37_as_of_retrieval_of_the_history_a_source_reading_and_an_acquired_record_stays_correct_in_the_same_scenarios()
    {
        // Feature: stadens-fall, Property 37: Dated values are retrieved as of the requested date and never overwritten
        Gen.Int.Sample(seed => CheckRetrieval(seed) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckRetrieval(seed)}");
    }

    [Fact]
    public void Teeth_each_planner_that_uses_the_objective_history_instead_of_the_persons_holdings_is_detected_and_the_real_planner_is_not()
    {
        var seeds = Enumerable.Range(0, TeethSeeds).ToList();
        foreach (var seed in seeds)
        {
            Assert.True(Check(seed, Real) is null, $"the real planner failed on seed {seed}: {Check(seed, Real)}");
        }

        // each flaw is found by the oracle alone and, independently, by the comparison of the plans under other objective histories alone
        var byOracle = Enum.GetValues<Flaw>().ToDictionary(flaw => flaw + " (oracle alone)", flaw =>
        {
            var planner = Flawed(flaw);
            return seeds.Count(seed => Check(seed, planner, interference: false) is not null);
        });
        var byInterference = Enum.GetValues<Flaw>().ToDictionary(flaw => flaw + " (other histories alone)", flaw =>
        {
            var planner = Flawed(flaw);
            return seeds.Count(seed => Check(seed, planner, oracle: false) is not null);
        });
        AssertDetected(byOracle.Concat(byInterference).ToDictionary(p => p.Key, p => p.Value));
    }

    private const int MinimumDetected = 10;

    private static void AssertDetected(IReadOnlyDictionary<string, int> detected)
    {
        var report = string.Join("; ", detected.Select(p => $"{p.Key}: {p.Value} of {TeethSeeds}"));
        Assert.True(detected.Values.All(count => count >= MinimumDetected), "A flaw was detected too rarely. " + report);
    }

    [Fact]
    public void Teeth_a_context_that_puts_the_objective_value_into_the_interpretation_context_is_detected_and_the_real_builder_is_not()
    {
        var seeds = Enumerable.Range(0, TeethSeeds).ToList();
        Assert.All(seeds, seed => Assert.Null(CheckContext(seed, ContextLeak.None)));
        AssertDetected(new[] { ContextLeak.ValueAtAskedDate, ContextLeak.CurrentValue }.ToDictionary(leak => leak.ToString(), leak => seeds.Count(seed => CheckContext(seed, leak) is not null)));
    }

    [Fact]
    public void Teeth_a_history_that_overwrites_returns_the_nearest_value_or_returns_the_latest_value_is_detected_and_the_real_history_is_not()
    {
        var seeds = Enumerable.Range(0, TeethSeeds).ToList();
        Assert.All(seeds, seed => Assert.Null(CheckRetrieval(seed)));
        var builders = new Dictionary<string, Func<Hist, SemanticAttributeHistories>> { ["overwrites"] = Overwriting, ["forgets the ends"] = ForgetsEnds, ["keeps the latest value"] = LatestOnly };
        AssertDetected(builders.ToDictionary(p => p.Key, p => seeds.Count(seed => CheckRetrieval(seed, p.Value) is not null)));
    }

    // ==== no path from dialogue planning to the as-of store ========================================================================================

    private static readonly Type[] AsOfStore =
    [
        typeof(History<>), typeof(Dated<>), typeof(SemanticAttributeHistories), typeof(SemanticAttributes), typeof(Source), typeof(CaptureArea), typeof(InvestigationState), typeof(WorldFacts),
    ];

    private static IEnumerable<Type> Reachable(Type root)
    {
        var seen = new HashSet<Type>();
        var queue = new Queue<Type>([root]);
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        while (queue.Count > 0)
        {
            var type = queue.Dequeue();
            if (!seen.Add(type))
            {
                continue;
            }

            yield return type;
            if ((type.Assembly != typeof(PersonProfile).Assembly && type.Assembly != typeof(HistoricalRetrievalPropertyTests).Assembly) || AsOfStore.Contains(type.IsGenericType ? type.GetGenericTypeDefinition() : type))
            {
                // the walk stops at the store itself (it is reported) and at types outside the Core assembly
                if (type.IsGenericType)
                {
                    foreach (var argument in type.GetGenericArguments())
                    {
                        queue.Enqueue(argument);
                    }
                }

                continue;
            }

            var next = new List<Type>();
            foreach (var member in type.GetMembers(All))
            {
                switch (member)
                {
                    case FieldInfo f:
                        next.Add(f.FieldType);
                        break;
                    case PropertyInfo p:
                        next.Add(p.PropertyType);
                        break;
                    case MethodBase m:
                        next.AddRange(m.GetParameters().Select(x => x.ParameterType));
                        if (m is MethodInfo info)
                        {
                            next.Add(info.ReturnType);
                        }

                        break;
                }
            }

            foreach (var t in next)
            {
                var element = t.HasElementType ? t.GetElementType()! : t;
                queue.Enqueue(element);
                if (element.IsGenericType)
                {
                    foreach (var argument in element.GetGenericArguments())
                    {
                        queue.Enqueue(argument);
                    }
                }
            }
        }
    }

    private static bool ReachesStore(Type root) =>
        Reachable(root).Any(t => AsOfStore.Contains(t.IsGenericType ? t.GetGenericTypeDefinition() : t));

    private sealed class TakesHistory
    {
        public ResponsePlan Plan(History<string> history) => throw new NotSupportedException(history.ToString());
    }

    private sealed class HoldsAttributes
    {
        public SemanticAttributeHistories Attributes { get; init; } = new(Known.Unknown<CivilDate>(), Known.Unknown<string>());
    }

    private sealed class ReadsSource
    {
#pragma warning disable CS0169, IDE0051
        private Source? _source;
#pragma warning restore CS0169, IDE0051
    }

    [Fact]
    public void No_member_of_the_dialogue_planning_path_takes_holds_or_returns_the_as_of_store()
    {
        // the planner, its input and its output: none can reach a dated history, a source, the attributes or the objective facts, so the answer cannot be built from the value valid at a date
        Type[] planning =
        [
            typeof(ResponsePlanner), typeof(IntervieweeHoldings), typeof(TopicSelection), typeof(ResponsePlan), typeof(UnitPlan), typeof(TopicPlan), typeof(PlanDiagnostic), typeof(ResponseMeaning),
            typeof(AssertionBasis), typeof(IDisclosureConditionEvaluator), typeof(PniEntry), typeof(PermittedNarrativeInformation), typeof(KnowledgeState), typeof(BeliefState), typeof(Observation),
            typeof(PersonProfile), typeof(EntryCompatibility), typeof(PniConsistency),
        ];
        foreach (var type in planning)
        {
            var reached = Reachable(type).Where(t => AsOfStore.Contains(t.IsGenericType ? t.GetGenericTypeDefinition() : t)).ToList();
            Assert.True(reached.Count == 0, $"{type.Name} reaches the as-of store through {string.Join(", ", reached.Select(t => t.Name))}");
        }
    }

    [Fact]
    public void The_reachability_walk_is_real_the_interpretation_context_and_three_test_only_types_reach_the_store()
    {
        // InterpretationContext.Build takes the investigation state (for the records of the Player), so the walk must find the store behind it
        Assert.True(ReachesStore(typeof(InterpretationContext)));
        Assert.True(ReachesStore(typeof(TakesHistory)));
        Assert.True(ReachesStore(typeof(HoldsAttributes)));
        Assert.True(ReachesStore(typeof(ReadsSource)));
        Assert.False(ReachesStore(typeof(ResponsePlanner)));
    }

    // ==== the generator actually covers every shape ===============================================================================================

    [Fact]
    public void Generator_coverage_over_fixed_seeds_every_relation_between_the_persons_entry_and_the_objective_value_occurs_often()
    {
        var count = new Dictionary<string, int>();
        void Hit(string key) => count[key] = count.GetValueOrDefault(key) + 1;
        for (var seed = 0; seed < 600; seed++)
        {
            var s = ScenarioOf(seed);
            if (s.History.Steps.Any(x => x.Start > s.Now))
            {
                Hit("a scheduled future entry");
            }

            if (s.History.Steps.Count > 0 && s.History.At(s.Asked) is null)
            {
                Hit("the asked date is not covered");
            }

            if (s.History.At(s.Asked) is { } then && s.History.At(s.Now) is { } now && then != now)
            {
                Hit("the value changed between the asked date and now");
            }

            var holds = s.Holds.Select(h => h.Colour).ToHashSet();
            foreach (var (_, alternative) in Alternatives(s, seed))
            {
                var differing = Enumerable.Range(0, ColourCount).Where(c => Truth(s.History, s.Asked, c) != Truth(alternative, s.Asked, c)).ToList();
                if (differing.Count > 0 && differing.All(c => !holds.Contains(c)))
                {
                    Hit("another history that differs only in values the person does not hold");
                }

                if (differing.Any(holds.Contains))
                {
                    Hit("another history that differs in a value the person holds");
                }
            }

            for (var c = 0; c < ColourCount; c++)
            {
                var expected = ExpectTopic(s, c);
                var hold = s.Holds.FirstOrDefault(h => h.Colour == c);
                var entry = s.Entries.FirstOrDefault(e => e.Colour == c);
                var truth = Truth(s.History, s.Asked, c);
                if (expected.StartsWith("assert", StringComparison.Ordinal) && entry is { IsLie: false } && hold is not null && truth is { } known)
                {
                    Hit(hold.Affirms == known ? "a correct holding delivered" : "a mistaken holding delivered");
                }

                if (expected.StartsWith("assert", StringComparison.Ordinal) && entry is { IsLie: true })
                {
                    Hit(truth is { } t && entry.Affirms == t ? "a lie equal to the objective value" : "a lie against or without an objective value");
                }

                if (expected.StartsWith("assert", StringComparison.Ordinal) && truth is null)
                {
                    Hit("an entry delivered where the history has no value");
                }

                if (expected == "avoid:HoldsWithoutPermission" && truth is not null)
                {
                    Hit("a holding without permission, objective value known");
                }

                if (expected == "nothing" && truth is not null)
                {
                    Hit("nothing to tell, objective value known");
                }

                if (expected == "avoid:AuthoredWithhold" && hold is not null && truth is { } held && hold.Affirms == held)
                {
                    Hit("a withheld correct holding");
                }

                if (expected == "nocontent:InconsistentEntry")
                {
                    Hit("an inconsistent entry");
                }

                if (expected == "avoid:ConditionNotMet")
                {
                    Hit("an entry with a condition that cannot be evaluated");
                }
            }
        }

        var required = new[]
        {
            "a scheduled future entry", "the asked date is not covered", "the value changed between the asked date and now",
            "another history that differs only in values the person does not hold", "another history that differs in a value the person holds",
            "a correct holding delivered", "a mistaken holding delivered", "a lie equal to the objective value", "a lie against or without an objective value",
            "an entry delivered where the history has no value", "a holding without permission, objective value known", "nothing to tell, objective value known",
            "a withheld correct holding", "an inconsistent entry", "an entry with a condition that cannot be evaluated",
        };
        foreach (var key in required)
        {
            Assert.True(count.GetValueOrDefault(key) >= 20, $"'{key}' occurred {count.GetValueOrDefault(key)} times. {string.Join("; ", count.Select(p => $"{p.Key}={p.Value}"))}");
        }
    }
}
