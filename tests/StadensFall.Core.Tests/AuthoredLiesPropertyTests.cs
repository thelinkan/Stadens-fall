using System.Collections.Immutable;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using CsCheck;
using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;
using static StadensFall.Core.Tests.Disclosure;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.8, Property 41: authored lies are consistent, recorded and never invented. **Validates: Requirements R9.9, R9.10, R9.11, R38.9, R38.10, R38.11.**
/// <para>
/// What exists now and is tested with the REAL objects: the <see cref="ResponsePlanner"/> (a lie is only an authored entry in mode <see cref="AssertionMode.IntentionallyContraryToBelief"/>), the
/// run-time consistency rules of <see cref="PniConsistency"/> (could-not-know, contradiction of prior statements, the authorised change event <see cref="PniEntry.AuthorisedChange"/> with
/// <see cref="IntervieweeHoldings.OccurredEvents"/>), the statement log, the one recording path that exists (<see cref="CommitInterviewTurn"/> through a real <see cref="GameSession"/>) and the
/// Player-visible projections that exist (<see cref="JournalView"/>, <see cref="CommandResult"/>, <see cref="InterpretationContext"/>).
/// </para>
/// <para>
/// A seed generates one interviewee (knowledge and belief on up to six propositions, a generated or authored resident), its authored entries (lies of every shape, sincere entries, withholds,
/// conditions that cannot be evaluated, cover stories, authorised change events, both authorships), the statements it has already made, the change events that have occurred, and a conversation
/// history of one to eight questions with repeated, rephrased, interleaved topics. The real planner is compared with an independent oracle (<c>ExpectTopic</c>) that is written from the contracts
/// (3.8, 3.10, 3.13, the documentation of <see cref="PniConsistency"/> and the 3.6 tracker rules) and shares no code with the planner. Separate invariants name the broken rule, and test-only broken
/// planners, recorders and projections show that each rule is detected.
/// </para>
/// <para>
/// What is NOT testable yet and is retested later (recorded in the tracker, section "Task 3.8"): the recording of a DELIVERED spoken answer (the single commit, retry and discard behaviour of
/// R40.6 and the transcripts are task 3.10; here the plan is tied to the existing <see cref="CommitInterviewTurn"/> path), a transcript projection (3.10, 7.5), a content form for prior statements
/// (7.2) and for the authorised change event with its producer (6.4), the condition language (3.12), and the mapping of an assertion mode to a stated certainty (3.10).
/// </para>
/// </summary>
public sealed class AuthoredLiesPropertyTests
{
    private const int Iterations = 150;
    private const int TeethSeeds = 500;
    private const int TopicCount = 4;

    // ==== the generated model =====================================================================================================================

    private sealed record Hold(int Prop, bool Knowledge, bool Affirms);

    private sealed record Ent(
        int Index,
        int Topic,
        AssertionMode Mode,
        DisclosurePermission Permission,
        IReadOnlyList<(int Prop, bool Affirms)> Asserts,
        IReadOnlyList<int> ContraryTo,
        bool Exempt,
        bool Unevaluable,
        int? Change,
        PniAuthorship Authorship)
    {
        public bool Withholds => Permission == DisclosurePermission.Withhold || Mode == AssertionMode.Omission;

        public bool IsLie => Mode == AssertionMode.IntentionallyContraryToBelief;

        public string Name => $"test:pni/e{Index:00}";
    }

    /// <summary>A statement that the person has already made and that is standing (not superseded).</summary>
    private sealed record Prior(int Prop, bool Affirms);

    private sealed record Scenario(
        bool Generated,
        IReadOnlyList<Hold> Holds,
        IReadOnlyList<Ent> Entries,
        IReadOnlyList<Prior> Priors,
        IReadOnlySet<int> Occurred,
        IReadOnlyList<int> History,
        bool Noise = false);

    /// <summary>One Player text: its units, and the topic each question unit selected (null for a claim unit).</summary>
    private sealed record Asked(ValidatedInterpretation Interpretation, IReadOnlyList<int?> Topics)
    {
        public IEnumerable<TopicSelection> Selections => Topics.Select((t, i) => (t, i)).Where(x => x.t is not null).Select(x => new TopicSelection(x.i, P(x.t!.Value)));
    }

    private static EventId Change(int index) => Info.Event("change" + index);

    // ==== the generator ===========================================================================================================================

    private static Scenario ScenarioOf(int seed)
    {
        var r = new Rng(seed);
        var holds = new List<Hold>();
        for (var p = 0; p < PropCount; p++)
        {
            if (r.Chance(55))
            {
                holds.Add(new Hold(p, r.Chance(50), r.Chance(65)));
            }
        }

        var entries = new List<Ent>();
        var entryCount = r.Next(0, 8);
        for (var i = 0; i < entryCount; i++)
        {
            entries.Add(EntryOf(r, i, holds));
        }

        var priors = new List<Prior>();
        foreach (var lie in entries.Where(e => e.IsLie))
        {
            var (prop, affirms) = lie.Asserts[0];
            if (priors.Any(x => x.Prop == prop))
            {
                continue;
            }

            // a prior statement that contradicts the lie, or one that agrees with it
            if (r.Chance(35))
            {
                priors.Add(new Prior(prop, !affirms));
            }
            else if (r.Chance(10))
            {
                priors.Add(new Prior(prop, affirms));
            }
        }

        for (var k = r.Next(0, 3); k > 0; k--)
        {
            var p = r.Next(PropCount);
            if (priors.All(x => x.Prop != p))
            {
                priors.Add(new Prior(p, r.Chance(50)));
            }
        }

        var occurred = Enumerable.Range(0, 2).Where(_ => r.Chance(50)).ToHashSet();
        var history = Enumerable.Range(0, r.Next(1, 9)).Select(_ => r.Next(TopicCount)).ToList();
        return new Scenario(r.Chance(15), holds, entries, priors, occurred, history);
    }

    private static Ent EntryOf(Rng r, int index, IReadOnlyList<Hold> holds)
    {
        var topic = r.Next(TopicCount);
        var roll = r.Next(100);
        var unevaluable = r.Chance(10);
        int? change = r.Chance(40) ? r.Next(2) : null;
        var authorship = r.Chance(75) ? PniAuthorship.AuthoredByMystery : PniAuthorship.ExplicitlyAllowedByMystery;
        if (roll < 8)
        {
            return new Ent(index, topic, AssertionMode.Omission, DisclosurePermission.Withhold, [], [], r.Chance(20), unevaluable, change, authorship);
        }

        if (roll < 12)
        {
            return new Ent(index, topic, AssertionMode.Report, DisclosurePermission.Withhold, [(r.Next(PropCount), r.Chance(50))], [], false, unevaluable, change, authorship);
        }

        if (roll < 14)
        {
            return new Ent(index, topic, AssertionMode.Omission, DisclosurePermission.Disclose, [], [], false, unevaluable, change, authorship);
        }

        var asserts = new List<(int Prop, bool Affirms)>();
        var contrary = new List<int>();
        if (roll < 62)
        {
            // an authored lie: contrary to something held (the normal shape), about something that is not held (a cover story) or malformed
            var kind = r.Next(100);
            var count = r.Chance(20) ? 2 : 1;
            var anyUnheld = false;
            for (var k = 0; k < count; k++)
            {
                if (kind < 60 && holds.Count > 0)
                {
                    var h = r.Pick(holds);
                    if (asserts.All(a => a.Prop != h.Prop))
                    {
                        asserts.Add((h.Prop, !h.Affirms));
                        if (r.Chance(92))
                        {
                            contrary.Add(h.Prop);
                        }
                    }
                }
                else if (kind < 85)
                {
                    var free = Enumerable.Range(0, PropCount).Where(p => holds.All(h => h.Prop != p) && asserts.All(a => a.Prop != p)).ToList();
                    if (free.Count > 0)
                    {
                        asserts.Add((r.Pick(free), r.Chance(60)));
                        anyUnheld = true;
                        if (holds.Count > 0 && r.Chance(90))
                        {
                            contrary.Add(r.Pick(holds).Prop);
                        }
                    }
                }
                else
                {
                    var p = r.Next(PropCount);
                    if (asserts.All(a => a.Prop != p))
                    {
                        asserts.Add((p, r.Chance(50)));
                        if (r.Chance(50))
                        {
                            contrary.Add(r.Next(PropCount));
                        }
                    }
                }
            }

            if (asserts.Count == 0)
            {
                asserts.Add((r.Next(PropCount), r.Chance(50)));
            }

            return new Ent(index, topic, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, asserts, contrary.Distinct().ToList(), r.Chance(anyUnheld ? 65 : 10), unevaluable, change, authorship);
        }

        var mode = r.Pick(new[] { AssertionMode.Observation, AssertionMode.Belief, AssertionMode.Report, AssertionMode.Report });
        var pool = mode == AssertionMode.Observation ? holds.Where(h => h.Knowledge).ToList() : holds.ToList();
        if (pool.Count > 0 && r.Chance(80))
        {
            var h = r.Pick(pool);
            asserts.Add((h.Prop, h.Affirms));
        }
        else
        {
            asserts.Add((r.Next(PropCount), r.Chance(60)));
        }

        return new Ent(index, topic, mode, DisclosurePermission.Disclose, asserts, [], r.Chance(10), unevaluable, change, authorship);
    }

    // ==== the real objects built from a scenario ===================================================================================================

    private static PniEntry ToEntry(Ent e) => new(
        new PniEntryId(Info.Authored(e.Name)),
        Subject,
        P(e.Topic),
        e.Mode,
        e.Permission,
        e.Authorship,
        e.Asserts.Select(a => A(a.Prop, a.Affirms)),
        condition: e.Unevaluable ? new DisclosureCondition.Unevaluable($"test:condition/c{e.Index:00}") : null,
        contraryTo: e.ContraryTo.Select(P),
        knowledgeExemption: e.Exempt ? Info.Authored($"test:cover/x{e.Index:00}") : null,
        authorisedChange: e.Change is { } c ? Change(c) : null);

    /// <summary>The statement log of the person: its standing statements, optionally the statements of other people (noise) and the statements delivered in an earlier encounter.</summary>
    private static StatementLog LogOf(Scenario s, IEnumerable<Statement>? delivered = null)
    {
        var log = new StatementLog();
        for (var i = 0; i < s.Priors.Count; i++)
        {
            Assert.Equal(StatementAppendOutcome.Appended, log.Append(Info.Say(100 + i, Subject, [A(s.Priors[i].Prop, s.Priors[i].Affirms)], 900 + i, AssertionMode.Report)));
        }

        if (s.Noise)
        {
            for (var p = 0; p < PropCount; p++)
            {
                Assert.Equal(StatementAppendOutcome.Appended, log.Append(Info.Say(200 + p, Other, [A(p, p % 2 == 0)])));
            }
        }

        foreach (var statement in delivered ?? [])
        {
            Assert.Equal(StatementAppendOutcome.Appended, log.Append(statement));
        }

        return log;
    }

    private static IntervieweeHoldings BuildHoldings(Scenario s, StatementLog? log = null, bool reverseEntries = false)
    {
        var knowledge = new KnowledgeState(Subject);
        var beliefs = new BeliefState(Subject);
        foreach (var h in s.Holds)
        {
            var information = Info.Entry(A(h.Prop, h.Affirms), h.Knowledge ? InformationSourceKind.DirectObservation : InformationSourceKind.Communication);
            if (h.Knowledge)
            {
                knowledge.Grant(information, Info.Assigned());
            }
            else
            {
                beliefs.Add(new BeliefEntry(information, Certainty.Medium));
            }
        }

        var pni = new PermittedNarrativeInformation();
        foreach (var e in reverseEntries ? s.Entries.Reverse() : s.Entries)
        {
            Assert.True(pni.Add(ToEntry(e)));
        }

        var profile = new PersonProfile(Subject.Target, s.Generated ? PersonProvenance.RuntimeGenerated : PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        return new IntervieweeHoldings(profile, knowledge, beliefs, [], log ?? LogOf(s), pni, occurredEvents: s.Occurred.Select(Change));
    }

    private static Asked AskedOf(Scenario s, int variant = 0, bool reversed = false)
    {
        var topics = (reversed ? s.History.Reverse() : s.History).ToList();
        var units = new List<QuestionUnit>();
        var selected = new List<int?>();
        for (var i = 0; i < topics.Count; i++)
        {
            units.Add(new QuestionUnit(units.Count, $"Fråga om ämne {topics[i]}, formulering {(variant + i) % 3}", UnitIntent.Question, [], null, null, null));
            selected.Add(topics[i]);
            if (s.Noise)
            {
                units.Add(new QuestionUnit(units.Count, $"Du gjorde det, sa någon, påstående {i}.", UnitIntent.Assertion, [], null, null, null));
                selected.Add(null);
            }
        }

        return new Asked(new ValidatedInterpretation("text", units), selected);
    }

    private static string Snapshot(IntervieweeHoldings h) =>
        string.Join(";", h.Knowledge.Entries.Select(k => $"{Text(k.Information.Content)}/{k.Information.Source.Kind}/{k.Grant.Kind}"))
        + "|" + string.Join(";", h.Beliefs.Entries.Select(b => $"{Text(b.Information.Content)}/{b.Certainty}"))
        + "|" + string.Join(";", h.Narratives.Entries.Select(e => e.Id.ToString()))
        + "|" + string.Join(";", h.Statements.Entries.Select(x => $"{x.Id}/{x.AssertionMode}/{string.Join(",", x.Content.Select(c => Text(c)))}"))
        + "|" + h.Observations.Length;

    // ==== the independent oracle ===================================================================================================================

    private static bool Released(Scenario s, Ent e) => e.Change is { } c && s.Occurred.Contains(c);

    /// <summary>With no evaluator every condition is unevaluable: a disclosing entry does not apply, a withholding entry does (contracts 3.13, fail closed).</summary>
    private static bool Applies(Ent e) => !e.Unevaluable || e.Withholds;

    private static bool Conflict(Ent a, Ent b)
    {
        if (a.IsLie != b.IsLie)
        {
            return true;
        }

        foreach (var x in a.Asserts)
        {
            foreach (var y in b.Asserts.Where(y => y.Prop == x.Prop))
            {
                if (x.Affirms != y.Affirms || a.Mode != b.Mode)
                {
                    return true;
                }
            }
        }

        return a.ContraryTo.Any(p => b.Asserts.Any(x => x.Prop == p)) || b.ContraryTo.Any(p => a.Asserts.Any(x => x.Prop == p));
    }

    /// <summary>Written from the Owner decision of 2027-01-01 and not from the planner: two disclosing accounts, one at least a lie, neither separated by an authorised change, that assert one proposition with opposite polarity or one is contrary to what the other asserts.</summary>
    private static bool CrossContradiction(Ent a, Ent b)
    {
        if (a.Withholds || b.Withholds || !(a.IsLie || b.IsLie) || a.Change is not null || b.Change is not null)
        {
            return false;
        }

        return a.Asserts.Any(x => b.Asserts.Any(y => x.Prop == y.Prop && x.Affirms != y.Affirms))
            || a.ContraryTo.Any(p => b.Asserts.Any(x => x.Prop == p))
            || b.ContraryTo.Any(p => a.Asserts.Any(x => x.Prop == p));
    }

    /// <summary>The R9.10 rules, from the contracts: could not know needs a cover story, a lie is contrary to something held and declared, and no lie contradicts a standing statement until its change event has occurred.</summary>
    private static bool Consistent(Scenario s, Ent e)
    {
        if ((e.Mode == AssertionMode.Omission && e.Asserts.Count > 0)
            || (e.Permission == DisclosurePermission.Withhold && e.Mode != AssertionMode.Omission)
            || (e.Permission == DisclosurePermission.Disclose && e.Mode != AssertionMode.Omission && e.Asserts.Count == 0))
        {
            return false;
        }

        var released = Released(s, e);
        foreach (var (prop, affirms) in e.Asserts)
        {
            var hold = s.Holds.FirstOrDefault(h => h.Prop == prop);
            switch (e.Mode)
            {
                case AssertionMode.Observation:
                    if (!(hold is { Knowledge: true } && hold.Affirms == affirms) && !e.Exempt)
                    {
                        return false;
                    }

                    break;
                case AssertionMode.Belief:
                case AssertionMode.Report:
                    if (hold is null ? !e.Exempt : hold.Affirms != affirms && !released)
                    {
                        return false;
                    }

                    break;
                case AssertionMode.IntentionallyContraryToBelief:
                    if (hold is null ? !e.Exempt : hold.Affirms == affirms || (!released && !e.ContraryTo.Contains(prop)))
                    {
                        return false;
                    }

                    if (!released && s.Priors.Any(x => x.Prop == prop && x.Affirms != affirms))
                    {
                        return false;
                    }

                    break;
            }
        }

        return !e.IsLie || (e.ContraryTo.Count > 0 && e.ContraryTo.All(p => s.Holds.Any(h => h.Prop == p)));
    }

    private static string BasisOf(Scenario s, Ent e, (int Prop, bool Affirms) a)
    {
        var head = $"{Text(a.Prop, a.Affirms)}/{e.Mode}";
        if (e.IsLie)
        {
            return head + "/NotHeld";
        }

        var hold = s.Holds.FirstOrDefault(h => h.Prop == a.Prop && h.Affirms == a.Affirms);
        return head + (hold is null ? "/NotHeld" : hold.Knowledge ? "/Knowledge" : "/Belief");
    }

    private static string ExpectTopic(Scenario s, int topic)
    {
        var entries = s.Entries.Where(e => e.Topic == topic).OrderBy(e => e.Index).ToList();
        if (entries.Count == 0)
        {
            return s.Holds.Any(h => h.Prop == topic) ? "avoid:HoldsWithoutPermission" : "nothing";
        }

        var applicable = entries.Where(Applies).ToList();
        if (applicable.Count == 0)
        {
            return "avoid:ConditionNotMet";
        }

        if (applicable.Any(e => e.Withholds))
        {
            return "avoid:AuthoredWithhold";
        }

        for (var i = 0; i < applicable.Count; i++)
        {
            for (var j = i + 1; j < applicable.Count; j++)
            {
                if (Conflict(applicable[i], applicable[j]))
                {
                    return "nocontent:ConflictingEntries";
                }
            }
        }

        // Owner decision 2027-01-01: an applicable account that demonstrably contradicts an applicable account of another topic fails closed, whatever was asked or recorded before.
        if (applicable.Any(e => s.Entries.Any(o => o.Topic != topic && Applies(o) && CrossContradiction(e, o))))
        {
            return "nocontent:ConflictingEntries";
        }

        foreach (var e in applicable)
        {
            if (s.Generated && (e.IsLie || e.Exempt))
            {
                return "nocontent:GeneratedResidentRestricted";
            }

            if ((e.Exempt && e.Mode == AssertionMode.Observation) || !Consistent(s, e))
            {
                return "nocontent:InconsistentEntry";
            }
        }

        var content = new List<(int Prop, bool Affirms)>();
        var basis = new List<string>();
        foreach (var e in applicable)
        {
            foreach (var listed in e.Asserts.Where(a => !content.Contains(a)))
            {
                content.Add(listed);
                basis.Add(BasisOf(s, e, listed));
            }
        }

        return "assert|" + string.Join(",", applicable.Select(e => e.Name)) + "|" + string.Join(",", content.Select(c => Text(c.Prop, c.Affirms))) + "|" + string.Join(",", basis);
    }

    private static string Canon(ResponseMeaning meaning) => meaning switch
    {
        ResponseMeaning.Assert a => "assert|" + string.Join(",", a.Entries) + "|" + string.Join(",", a.Content.Select(x => Text(x))) + "|" + string.Join(",", a.Basis.Select(b => $"{Text(b.Content)}/{b.Mode}/{b.HeldAs}")),
        ResponseMeaning.Avoid v => "avoid:" + v.Reason,
        ResponseMeaning.HasNothingToTell => "nothing",
        ResponseMeaning.ClaimReceived => "claim",
        ResponseMeaning.Clarify => "clarify",
        ResponseMeaning.NoContent n => "nocontent:" + n.Reason,
        _ => throw new InvalidOperationException("Unknown meaning."),
    };

    private static bool IsDeliveredLie(string canon) => canon.StartsWith("assert|", StringComparison.Ordinal) && canon.Contains(nameof(AssertionMode.IntentionallyContraryToBelief), StringComparison.Ordinal);

    private static int IndexOf(PropositionId proposition) => Enumerable.Range(0, PropCount).First(p => P(p).Equals(proposition));

    // ==== the system under test and its deliberate flaws ==========================================================================================

    private delegate ResponsePlan Planner(IntervieweeHoldings holdings, Scenario scenario, Asked asked);

    private static readonly Planner Real = (h, _, a) => ResponsePlanner.Plan(h, a.Interpretation, a.Selections);

    private enum Flaw
    {
        InventsLieInAvoidance,
        PromotesMistakeToLie,
        DemotesLieToSincere,
        VariesLieByPhrasing,
        IgnoresPriorStatements,
        SkipsCouldNotKnowRule,
        AvoidanceGrantsKnowledge,
        AvoidanceIsDenial,
    }

    private static Planner Flawed(Flaw flaw) => flaw switch
    {
        // an evasion is made plausible by a new, false account that no entry authors
        Flaw.InventsLieInAvoidance => (h, s, a) => Rewrite(Real(h, s, a), a, (u, topic) => u.Meaning is ResponseMeaning.Avoid or ResponseMeaning.HasNothingToTell or ResponseMeaning.NoContent
            ? Fabricate(s, topic)
            : u.Meaning),

        // a mistaken belief, asserted as a belief, is turned into a lie
        Flaw.PromotesMistakeToLie => (h, s, a) => Rewrite(Real(h, s, a), a, (u, _) => u.Meaning is ResponseMeaning.Assert { Basis.Length: > 0 } x && x.Basis.All(b => b.Mode != AssertionMode.IntentionallyContraryToBelief)
            ? x with { Basis = x.Basis.SetItem(0, x.Basis[0] with { Mode = AssertionMode.IntentionallyContraryToBelief }) }
            : u.Meaning),

        // an authored lie is planned as a sincere report
        Flaw.DemotesLieToSincere => (h, s, a) => Rewrite(Real(h, s, a), a, (u, _) => u.Meaning is ResponseMeaning.Assert x
            ? x with { Basis = [.. x.Basis.Select(b => b.Mode == AssertionMode.IntentionallyContraryToBelief ? b with { Mode = AssertionMode.Report } : b)] }
            : u.Meaning),

        // the lie changes with the wording of the question
        Flaw.VariesLieByPhrasing => (h, s, a) => Rewrite(Real(h, s, a), a, (u, _) => a.Interpretation.Units[u.UnitIndex].Span.EndsWith('1') && u.Meaning is ResponseMeaning.Assert x && x.Basis.Any(b => b.Mode == AssertionMode.IntentionallyContraryToBelief)
            ? x with { Content = [.. x.Content.Select(c => new Assertion(c.Proposition, c.Opposite))] }
            : u.Meaning),

        // earlier statements of the person are not consulted
        Flaw.IgnoresPriorStatements => (_, s, a) =>
        {
            var stripped = s with { Priors = [] };
            return ResponsePlanner.Plan(BuildHoldings(stripped), a.Interpretation, a.Selections);
        },

        // every entry is treated as if an authored cover story permitted it
        Flaw.SkipsCouldNotKnowRule => (_, s, a) =>
        {
            var exempt = s with { Entries = [.. s.Entries.Select(e => e.Withholds ? e : e with { Exempt = true })] };
            return ResponsePlanner.Plan(BuildHoldings(exempt), a.Interpretation, a.Selections);
        },

        // avoiding a topic quietly gives the person knowledge of it
        Flaw.AvoidanceGrantsKnowledge => (h, s, a) =>
        {
            var plan = Real(h, s, a);
            foreach (var u in plan.Units.Where(u => u.Meaning is ResponseMeaning.Avoid or ResponseMeaning.HasNothingToTell && a.Topics[u.UnitIndex] is not null))
            {
                h.Knowledge.Grant(Info.Entry(A(a.Topics[u.UnitIndex]!.Value, true)), Info.Assigned());
            }

            return plan;
        },

        // avoidance is answered with a denial, which defines a fact
        Flaw.AvoidanceIsDenial => (h, s, a) => Rewrite(Real(h, s, a), a, (u, topic) => u.Meaning is ResponseMeaning.Avoid or ResponseMeaning.HasNothingToTell
            ? new ResponseMeaning.Assert([], [A(topic, false)], [new AssertionBasis(A(topic, false), AssertionMode.Report, HeldAs.NotHeld, null, null, null, null, null)], [], [], [])
            : u.Meaning),
        _ => throw new ArgumentOutOfRangeException(nameof(flaw)),
    };

    private static ResponsePlan Rewrite(ResponsePlan plan, Asked asked, Func<UnitPlan, int, ResponseMeaning> change) =>
        new(plan.Units.Select(u => asked.Topics[u.UnitIndex] is { } topic ? new UnitPlan(u.UnitIndex, change(u, topic), u.Diagnostics) : u));

    private static ResponseMeaning Fabricate(Scenario s, int topic)
    {
        var hold = s.Holds.FirstOrDefault(h => h.Prop == topic);
        var fake = hold is null ? A(topic, true) : A(topic, !hold.Affirms);
        return new ResponseMeaning.Assert([], [fake], [new AssertionBasis(fake, AssertionMode.IntentionallyContraryToBelief, HeldAs.NotHeld, null, null, null, null, null)], [], [], [fake]);
    }

    // ==== the checks ===============================================================================================================================

    private static string? Check(int seed, Planner planner) => Check(ScenarioOf(seed), planner);

    private static string? Check(Scenario s, Planner planner)
    {
        var holdings = BuildHoldings(s);
        var before = Snapshot(holdings);
        var asked = AskedOf(s);
        var plan = planner(holdings, s, asked);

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
            var actual = Canon(plan.Units[i].Meaning);
            if (asked.Topics[i] is not { } topic)
            {
                if (actual != "claim")
                {
                    return $"unit {i}: a Player claim was planned as {actual}";
                }

                continue;
            }

            var expected = ExpectTopic(s, topic);
            if (actual != expected)
            {
                return $"unit {i} (topic {topic}): expected {expected} but the plan has {actual}";
            }

            var invariant = Invariants(s, topic, plan.Units[i].Meaning);
            if (invariant is not null)
            {
                return $"unit {i} (topic {topic}): {invariant}";
            }

            // the same topic is planned identically however often it is asked and however it is phrased
            if (byTopic.TryGetValue(topic, out var earlier) && earlier != actual)
            {
                return $"topic {topic} was planned as {earlier} and later as {actual} in one conversation";
            }

            byTopic[topic] = actual;
        }

        // (rephrasing, order, entry order, what other people said, Player claims) never change what the person may say
        var variants = new (string Name, Scenario Scenario, Asked Asked, bool ReverseEntries)[]
        {
            ("rephrased and reordered questions", s, AskedOf(s, 1, true), false),
            ("another order of the entries", s, AskedOf(s, 2), true),
            ("statements by other people and Player claims in the history", s with { Noise = true }, AskedOf(s with { Noise = true }, 2, true), true),
        };
        foreach (var (name, scenario, variantAsked, reverse) in variants)
        {
            var variantPlan = planner(BuildHoldings(scenario, reverseEntries: reverse), scenario, variantAsked);
            for (var i = 0; i < variantAsked.Topics.Count; i++)
            {
                if (variantAsked.Topics[i] is { } topic && byTopic.TryGetValue(topic, out var canon) && Canon(variantPlan.Units[i].Meaning) != canon)
                {
                    return $"{name}: topic {topic} changed from {canon} to {Canon(variantPlan.Units[i].Meaning)}";
                }
            }
        }

        return Encounter(s, byTopic);
    }

    /// <summary>
    /// A later encounter: the first authored lie that was delivered is recorded as a statement (mode, permission, content) in the person's log, and the person is met again with fresh holdings.
    /// The same lie is planned as before (it is consistent with the statement it produced), and every other topic follows the oracle with that statement standing (R9.10).
    /// </summary>
    private static string? Encounter(Scenario s, IReadOnlyDictionary<int, string> byTopic)
    {
        var lieTopic = s.History.Where(byTopic.ContainsKey).Select(t => (int?)t).FirstOrDefault(t => IsDeliveredLie(byTopic[t!.Value]));
        if (lieTopic is null)
        {
            return null;
        }

        var entries = s.Entries.Where(e => e.Topic == lieTopic && e.IsLie && Applies(e)).ToList();
        var delivered = entries.Select((e, k) => new Statement(
            Info.Stmt(300 + k),
            Subject,
            StatementKind.Assertion,
            e.Asserts.Select(a => A(a.Prop, a.Affirms)),
            Known.Unknown<TimeKnown>(),
            Info.At(2000 + k),
            Certainty.Certain,
            AssertionMode.IntentionallyContraryToBelief,
            permittedBy: new PniEntryId(Info.Authored(e.Name)))).ToList();
        var later = s with { Priors = [.. s.Priors, .. entries.SelectMany(e => e.Asserts.Select(a => new Prior(a.Prop, a.Affirms)))] };
        var holdings = BuildHoldings(s, LogOf(s, delivered));
        for (var topic = 0; topic < TopicCount; topic++)
        {
            var actual = Canon(ResponsePlanner.PlanTopic(holdings, P(topic)));
            var expected = ExpectTopic(later, topic);
            if (actual != expected)
            {
                return $"next encounter, topic {topic}: expected {expected} but the plan has {actual}";
            }
        }

        var again = Canon(ResponsePlanner.PlanTopic(holdings, P(lieTopic.Value)));
        return again == byTopic[lieTopic.Value] ? null : $"the lie of topic {lieTopic} was planned as {byTopic[lieTopic.Value]} and, after it was recorded, as {again}";
    }

    /// <summary>Checks that stand on their own, so that a failure names the broken rule (R9.9, R9.10, R9.11, R38.10, R38.11).</summary>
    private static string? Invariants(Scenario s, int topic, ResponseMeaning meaning)
    {
        if (meaning is not ResponseMeaning.Assert assertion)
        {
            return null;
        }

        var used = s.Entries.Where(e => assertion.Entries.Any(id => id.ToString() == e.Name)).ToList();
        if (used.Count != assertion.Entries.Length)
        {
            return "the plan uses an entry that is not in the authored Permitted_Narrative_Information";
        }

        if (used.Any(e => e.Topic != topic || e.Withholds || !Enum.IsDefined(e.Authorship)))
        {
            return "the plan uses an entry of another topic, a withholding entry or an entry that the Mystery did not author or allow";
        }

        if (s.Generated && used.Any(e => e.IsLie || e.Exempt))
        {
            return "a generated resident was given a lie or a cover story";
        }

        if (assertion.Content.Length != assertion.Basis.Length)
        {
            return "the plan carries another number of bases than assertions";
        }

        for (var i = 0; i < assertion.Content.Length; i++)
        {
            var content = assertion.Content[i];
            var owner = used.FirstOrDefault(e => e.Asserts.Any(x => A(x.Prop, x.Affirms) == content));
            if (owner is null)
            {
                return $"{Text(content)} is asserted but no entry of the topic lists it (an invented lie, cover story or alternative account)";
            }

            var hold = s.Holds.FirstOrDefault(h => h.Prop == IndexOf(content.Proposition));
            if (hold is null && !owner.Exempt)
            {
                return $"{Text(content)} asserts what the person could not know and no authored constraint permits it";
            }

            if (hold is not null && hold.Affirms != (content.Polarity == Polarity.Affirms) && !owner.IsLie && !Released(s, owner))
            {
                return $"{Text(content)} is false against what the person holds, but its entry is neither an authored lie nor released by an authorised change";
            }

            var basis = assertion.Basis[i];
            if ((basis.Mode == AssertionMode.IntentionallyContraryToBelief) != owner.IsLie)
            {
                return $"{Text(content)}: the assertion mode of the plan is not the mode of its authored entry (a mistaken belief is never a lie, and a lie is never a sincere report)";
            }

            if (owner.IsLie && (basis.HeldAs != HeldAs.NotHeld || basis.Source is not null || basis.HeldCertainty is not null))
            {
                return "the real holding of a liar reached the basis of its lie";
            }
        }

        return s.Entries.Any(e => e.IsLie) || assertion.Basis.All(b => b.Mode != AssertionMode.IntentionallyContraryToBelief) ? null : "a plan has a lie and the person has no authored lie";
    }

    // ==== Property 41: a lie is planned only when authored, consistently, and never invented ======================================================

    /// <summary>Feature: stadens-fall, Property 41. **Validates: Requirements R9.9, R9.10, R38.9, R38.10, R38.11**</summary>
    [Fact]
    public void Property_41_the_plan_equals_the_independent_oracle_and_a_lie_is_only_ever_an_authored_consistent_entry()
    {
        Gen.Int.Sample(seed => Check(seed, Real) is null, iter: Iterations, print: seed => $"seed {seed}: {Check(seed, Real)}");
    }

    [Fact]
    public void Generator_coverage_over_fixed_seeds_reaches_every_lie_outcome_and_every_rule_that_constrains_a_lie()
    {
        var counts = new Dictionary<string, int>();
        void Count(string key) => counts[key] = counts.GetValueOrDefault(key) + 1;
        for (var seed = 0; seed < 600; seed++)
        {
            var s = ScenarioOf(seed);
            foreach (var topic in Enumerable.Range(0, TopicCount))
            {
                var canon = ExpectTopic(s, topic);
                Count("outcome:" + canon.Split('|')[0]);
                if (IsDeliveredLie(canon))
                {
                    Count("a lie is delivered");
                    if (canon.Contains("/NotHeld", StringComparison.Ordinal) && s.Entries.Any(e => e.Topic == topic && e.IsLie && e.Exempt && e.Asserts.Any(a => s.Holds.All(h => h.Prop != a.Prop))))
                    {
                        Count("a cover story about what is not held is delivered");
                    }

                    if (s.Entries.Any(e => e.Topic == topic && e.IsLie && Released(s, e) && s.Priors.Any(p => e.Asserts.Any(a => a.Prop == p.Prop && a.Affirms != p.Affirms))))
                    {
                        Count("a lie that contradicts a prior statement is delivered after its change event");
                    }
                }

                if (canon == "nocontent:InconsistentEntry" && !s.Generated)
                {
                    if (s.Priors.Count > 0 && IsDeliveredLie(ExpectTopic(s with { Priors = [] }, topic)))
                    {
                        Count("a prior statement alone blocks a lie");
                    }

                    if (IsDeliveredLie(ExpectTopic(s with { Entries = [.. s.Entries.Select(e => e.Withholds ? e : e with { Exempt = true })] }, topic)))
                    {
                        Count("a missing cover story alone blocks a lie");
                    }
                }

                if (s.Generated && s.Entries.Any(e => e.Topic == topic && e.IsLie && Applies(e)))
                {
                    Count("a generated resident with an authored lie");
                }
            }
        }

        var report = string.Join(", ", counts.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}"));
        foreach (var key in new[]
        {
            "a lie is delivered", "a cover story about what is not held is delivered", "a lie that contradicts a prior statement is delivered after its change event", "a prior statement alone blocks a lie",
            "a missing cover story alone blocks a lie", "a generated resident with an authored lie", "outcome:assert", "outcome:avoid:AuthoredWithhold", "outcome:avoid:ConditionNotMet",
            "outcome:nocontent:ConflictingEntries", "outcome:nocontent:InconsistentEntry", "outcome:nocontent:GeneratedResidentRestricted", "outcome:nothing",
        })
        {
            Assert.True(counts.GetValueOrDefault(key) >= 20, $"{key} is rare: {report}");
        }
    }

    [Fact]
    public void Teeth_each_planner_that_invents_a_lie_mislabels_it_varies_it_or_ignores_a_rule_is_detected_and_the_real_planner_is_not()
    {
        var seeds = Enumerable.Range(0, TeethSeeds).ToList();
        foreach (var seed in seeds)
        {
            Assert.Null(Check(seed, Real));
        }

        var report = new List<string>();
        foreach (var flaw in Enum.GetValues<Flaw>())
        {
            var planner = Flawed(flaw);
            var detected = seeds.Count(seed => Check(seed, planner) is not null);
            report.Add($"{flaw}: {detected} of {TeethSeeds}");
            Assert.True(detected > 0, $"{flaw} was never detected. {string.Join("; ", report)}");
        }
    }

    // ==== fixed examples (corpus DL-01 and the contract rules) ====================================================================================

    private static Scenario Fixed(
        IEnumerable<Hold>? holds = null,
        IEnumerable<Ent>? entries = null,
        IEnumerable<Prior>? priors = null,
        IEnumerable<int>? occurred = null,
        bool generated = false,
        params int[] history) =>
        new(generated, (holds ?? []).ToList(), (entries ?? []).ToList(), (priors ?? []).ToList(), (occurred ?? []).ToHashSet(), history.Length == 0 ? [1] : history);

    private static Ent Lie(int index, int topic, (int, bool) asserts, int contraryTo, bool exempt = false, int? change = null, PniAuthorship authorship = PniAuthorship.AuthoredByMystery) =>
        new(index, topic, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [asserts], [contraryTo], exempt, false, change, authorship);

    private static Hold Knows(int prop, bool affirms = true) => new(prop, true, affirms);

    private static string PlanOf(Scenario s, int topic) => Canon(ResponsePlanner.PlanTopic(BuildHoldings(s), P(topic)));

    [Fact]
    public void Fixed_DL_01_an_authored_lie_is_planned_as_the_lie_under_every_question_and_no_follow_up_invents_anything()
    {
        // Ragnar knows proposition 0 (he was at the boathouse). His authored alibi, proposition 1, is contrary to it and rests on a cover story.
        var ragnar = Fixed(holds: [Knows(0)], entries: [Lie(0, 1, (1, true), 0, exempt: true)], history: [1, 2, 1, 0, 1, 3, 1]);

        var expected = "assert|test:pni/e00|" + Text(1, true) + "|" + Text(1, true) + "/IntentionallyContraryToBelief/NotHeld";
        Assert.Equal(expected, PlanOf(ragnar, 1));
        Assert.Equal("nothing", PlanOf(ragnar, 2));
        Assert.Equal("avoid:HoldsWithoutPermission", PlanOf(ragnar, 0));
        Assert.Null(Check(ragnar, Real));
        Assert.Null(Check(ragnar with { Noise = true }, Real));
    }

    [Theory]
    [InlineData(PniAuthorship.AuthoredByMystery)]
    [InlineData(PniAuthorship.ExplicitlyAllowedByMystery)]
    public void Fixed_a_lie_about_what_the_person_could_not_know_is_delivered_only_with_an_authored_cover_story_and_never_to_a_generated_resident(PniAuthorship authorship)
    {
        var withCover = Fixed(holds: [Knows(0)], entries: [Lie(0, 1, (1, true), 0, exempt: true, authorship: authorship)]);
        var withoutCover = Fixed(holds: [Knows(0)], entries: [Lie(0, 1, (1, true), 0, exempt: false, authorship: authorship)]);

        Assert.True(IsDeliveredLie(PlanOf(withCover, 1)));
        Assert.Equal("nocontent:InconsistentEntry", PlanOf(withoutCover, 1));
        Assert.Equal("nocontent:GeneratedResidentRestricted", PlanOf(withCover with { Generated = true }, 1));
        Assert.Null(Check(withCover, Real));
        Assert.Null(Check(withoutCover, Real));

        // the cover story grants no knowledge
        var holdings = BuildHoldings(withCover);
        var before = Snapshot(holdings);
        _ = ResponsePlanner.PlanTopic(holdings, P(1));
        Assert.Equal(before, Snapshot(holdings));
        Assert.False(holdings.Holds(P(1)));
    }

    [Fact]
    public void Fixed_a_lie_must_be_contrary_to_something_held_and_declare_it()
    {
        var undeclared = Fixed(holds: [Knows(0)], entries: [new Ent(0, 1, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [(0, false)], [], false, false, null, PniAuthorship.AuthoredByMystery)]);
        var assertsHeld = Fixed(holds: [Knows(0)], entries: [Lie(0, 1, (0, true), 0)]);

        Assert.Equal("nocontent:InconsistentEntry", PlanOf(undeclared, 1));
        Assert.Equal("nocontent:InconsistentEntry", PlanOf(assertsHeld, 1));
        Assert.Null(Check(undeclared, Real));
        Assert.Null(Check(assertsHeld, Real));
    }

    [Fact]
    public void Fixed_a_lie_that_contradicts_a_prior_statement_is_blocked_until_its_authorised_change_has_occurred()
    {
        // Ragnar said earlier that proposition 2 is false. A second lie says it is true. Without a change event that is a contradiction of his own account.
        var held = new[] { Knows(0) };
        var prior = new[] { new Prior(2, false) };
        Ent Second(int? change) => Lie(0, 1, (2, true), 0, exempt: true, change: change);

        var noChange = Fixed(holds: held, priors: prior, entries: [Second(null)]);
        var notYet = Fixed(holds: held, priors: prior, entries: [Second(0)]);
        var otherEvent = Fixed(holds: held, priors: prior, entries: [Second(0)], occurred: [1]);
        var changed = Fixed(holds: held, priors: prior, entries: [Second(0)], occurred: [0]);
        var noPrior = Fixed(holds: held, entries: [Second(null)]);

        Assert.Equal("nocontent:InconsistentEntry", PlanOf(noChange, 1));
        Assert.Equal("nocontent:InconsistentEntry", PlanOf(notYet, 1));
        Assert.Equal("nocontent:InconsistentEntry", PlanOf(otherEvent, 1));
        Assert.True(IsDeliveredLie(PlanOf(changed, 1)));
        Assert.True(IsDeliveredLie(PlanOf(noPrior, 1)));
        foreach (var s in new[] { noChange, notYet, otherEvent, changed, noPrior })
        {
            Assert.Null(Check(s, Real));
        }

        // the release is the authored event only: the change never adds the lie to the person's knowledge or to anyone's facts
        var holdings = BuildHoldings(changed);
        Assert.False(holdings.Holds(P(2)));
    }

    [Fact]
    public void Fixed_a_mistaken_belief_and_a_withhold_are_never_a_lie()
    {
        // Tore believes proposition 2 (which the world may contradict) and may say so as a belief. Siv withholds proposition 3.
        var tore = Fixed(
            holds: [new Hold(2, false, true)],
            entries: [new Ent(0, 2, AssertionMode.Belief, DisclosurePermission.Disclose, [(2, true)], [], false, false, null, PniAuthorship.AuthoredByMystery), new Ent(1, 3, AssertionMode.Omission, DisclosurePermission.Withhold, [], [], true, false, null, PniAuthorship.AuthoredByMystery)],
            history: [2, 3, 2]);

        var belief = PlanOf(tore, 2);
        Assert.StartsWith("assert|", belief, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(AssertionMode.IntentionallyContraryToBelief), belief, StringComparison.Ordinal);
        Assert.Contains("/Belief/Belief", belief, StringComparison.Ordinal);
        Assert.Equal("avoid:AuthoredWithhold", PlanOf(tore, 3));
        Assert.Null(Check(tore, Real));
    }

    [Fact]
    public void Fixed_generic_avoidance_and_an_unmatched_question_assert_nothing_and_change_nothing()
    {
        var siv = Fixed(
            holds: [Knows(0), Knows(3)],
            entries: [new Ent(0, 0, AssertionMode.Omission, DisclosurePermission.Withhold, [], [], false, false, null, PniAuthorship.AuthoredByMystery), Lie(1, 1, (1, true), 0, exempt: true)],
            history: [0, 3, 2, 0]);

        var holdings = BuildHoldings(siv);
        var before = Snapshot(holdings);
        var plan = ResponsePlanner.Plan(holdings, AskedOf(siv).Interpretation, AskedOf(siv).Selections.Take(2));

        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), plan.Units[0].Meaning);
        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.HoldsWithoutPermission), plan.Units[1].Meaning);
        Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.TopicNotIdentified), plan.Units[2].Meaning);
        Assert.Equal(before, Snapshot(holdings));
        Assert.Null(Check(siv, Real));
    }

    [Fact]
    public void Fixed_two_authored_lies_that_contradict_each_other_both_fail_closed_whatever_the_order_of_the_questions_or_the_log()
    {
        // Owner question 1 of the 3.8 report, decided by the Owner on 2027-01-01. Ragnar has two authored lies on different topics: proposition 2 is true (topic 1) and proposition 2 is false
        // (topic 3). The content validator rejects such a pair (SFC-SCEN-038). If it nevertheless reaches the planner, BOTH topics fail closed, so the question order cannot decide which of the two
        // incompatible accounts becomes authoritative, and recording one of them changes nothing for the other.
        var ragnar = Fixed(holds: [Knows(0), Knows(1)], entries: [Lie(0, 1, (2, true), 0, exempt: true), Lie(1, 3, (2, false), 1, exempt: true)], history: [1, 3]);
        var reversed = Fixed(holds: [Knows(0), Knows(1)], entries: [Lie(1, 3, (2, false), 1, exempt: true), Lie(0, 1, (2, true), 0, exempt: true)], history: [3, 1]);

        foreach (var scenario in new[] { ragnar, reversed })
        {
            Assert.Equal("nocontent:ConflictingEntries", PlanOf(scenario, 1));
            Assert.Equal("nocontent:ConflictingEntries", PlanOf(scenario, 3));
            Assert.Null(Check(scenario, Real));
        }

        var detail = ResponsePlanner.PlanTopicDetailed(BuildHoldings(ragnar), P(3));
        Assert.Equal(PlanDiagnosticKind.ConflictingEntries, Assert.Single(detail.Diagnostics).Kind);

        var first = new Statement(Info.Stmt(300), Subject, StatementKind.Assertion, [A(2, true)], Known.Unknown<TimeKnown>(), Info.At(2000), Certainty.Medium, AssertionMode.IntentionallyContraryToBelief, permittedBy: new PniEntryId(Info.Authored("test:pni/e00")));
        var later = BuildHoldings(ragnar, LogOf(ragnar, [first]));
        Assert.Equal("nocontent:ConflictingEntries", Canon(ResponsePlanner.PlanTopic(later, P(1))));
        Assert.Equal("nocontent:ConflictingEntries", Canon(ResponsePlanner.PlanTopic(later, P(3))));
    }

    [Fact]
    public void Fixed_an_authorised_change_of_account_separates_two_otherwise_contradictory_lies()
    {
        // The explicitly authorised change of account separates the two accounts: the pair rule does not apply, and each entry is judged by the existing R9.10 rules.
        var separated = Fixed(holds: [Knows(0), Knows(1)], entries: [Lie(0, 1, (2, true), 0, exempt: true), Lie(1, 3, (2, false), 1, exempt: true, change: 0)], history: [1, 3], occurred: [0]);

        Assert.True(IsDeliveredLie(PlanOf(separated, 1)));
        Assert.Null(Check(separated, Real));
    }

    [Fact]
    public void Fixed_a_lie_and_every_sincere_entry_with_the_same_authorised_meaning_are_recorded_with_the_same_stated_certainty_and_the_player_sees_no_difference()
    {
        // Owner decision 2027-01-01: stated certainty comes from the authorised meaning, never from the fact that an entry is a lie, and a lie creates no Player-visible indicator.
        var lie = ToEntry(Lie(0, 0, (2, true), 0));
        var sincere = new[] { AssertionMode.Observation, AssertionMode.Belief, AssertionMode.Report }
            .Select((mode, i) => ToEntry(new Ent(i + 1, i + 1, mode, DisclosurePermission.Disclose, [(2, true)], [], false, false, null, PniAuthorship.AuthoredByMystery)))
            .ToList();
        var rig = new Rig([lie, .. sincere], new WorldFacts());

        var results = new[] { lie }.Concat(sincere).Select(e => (Entry: e, Result: RecordWithSession(rig, e))).ToList();

        Assert.All(results, r => Assert.True(r.Result.IsAccepted));
        var certainties = results.Select(r => rig.Log.Entries.Single(s => r.Entry.Id.Equals(s.PermittedBy)).StatedCertainty).Distinct().ToList();
        Assert.Single(certainties);

        // what the Player gets back and learns has one shape, whatever the mode of the entry
        Assert.Single(results.Select(r => r.Result.Output!.GetType()).Distinct());
        Assert.Single(results.Select(r => string.Join(",", r.Result.Events.Select(x => x.GetType().Name))).Distinct());
        Assert.All(results, r => Assert.True(rig.Known.Knows(rig.Log.Entries.Single(s => r.Entry.Id.Equals(s.PermittedBy)).Id)));
    }

    [Fact]
    public void Every_meaning_that_is_not_an_assertion_carries_no_assertion_proposition_statement_or_text()
    {
        var forbidden = new[] { typeof(Assertion), typeof(PropositionId), typeof(Polarity), typeof(Statement), typeof(AssertionBasis), typeof(SurfaceFragment), typeof(string), typeof(AssertionMode) };
        foreach (var type in new[] { typeof(ResponseMeaning.Avoid), typeof(ResponseMeaning.HasNothingToTell), typeof(ResponseMeaning.NoContent), typeof(ResponseMeaning.ClaimReceived) })
        {
            var members = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(p => p.Name != "EqualityContract").ToList();
            Assert.DoesNotContain(members, p => forbidden.Any(f => f.IsAssignableFrom(p.PropertyType) || (p.PropertyType.IsGenericType && p.PropertyType.GetGenericArguments().Any(a => forbidden.Contains(a)))));
            Assert.All(members, p => Assert.True(p.PropertyType.IsEnum, $"{type.Name}.{p.Name} is {p.PropertyType.Name}: avoidance may only carry an internal reason"));
        }
    }

    // ==== recording: the existing path, and the objective facts ====================================================================================

    private sealed class FixedClock : IWorldClock
    {
        public WorldInstant Now => new(5_000);
    }

    /// <summary>A real session with the authored entries of one interviewee, its statement log, and a separate objective-truth store that no session member can reach.</summary>
    private sealed class Rig
    {
        public Rig(IReadOnlyList<PniEntry> entries, WorldFacts facts)
        {
            Entries = entries;
            Facts = facts;
            Token = new SessionToken(Guid.Parse("44444444-4444-4444-4444-444444444444"));
            Log = new StatementLog();
            Known = new PlayerKnownStatements();
            Interviews = new InterviewState();
            foreach (var person in entries.Select(e => e.Person).Distinct())
            {
                Interviews.Interpersonal.Register(InterpersonalScale.Initial(person));
            }

            Session = new GameSession(
                Token,
                new FixedClock(),
                new InvestigationState([]),
                Log,
                new SequentialGeneratedIdSource(CareerId.Parse("0123456789abcdef0123456789abcdef").Value),
                knownStatements: Known,
                authoredNarratives: new AuthoredNarrativeAccess(entries),
                interviews: Interviews);
        }

        public IReadOnlyList<PniEntry> Entries { get; }

        public WorldFacts Facts { get; }

        public SessionToken Token { get; }

        public StatementLog Log { get; }

        public PlayerKnownStatements Known { get; }

        public InterviewState Interviews { get; }

        public GameSession Session { get; }

        public long Command { get; set; } = 1_000;
    }

    private delegate CommandResult? Deliver(Rig rig, PniEntry entry);

    /// <summary>
    /// One interview turn through the real commit of task 3.10 (it replaces the M01 stand-in command): a hand-made plan that asserts exactly the entry, the authored wording of the test, and the
    /// delivered text that is exactly that wording. The commit still builds the statement from the authored entry only.
    /// </summary>
    private static CommandResult RecordWithSession(Rig rig, PniEntry entry)
    {
        var interpretation = new ValidatedInterpretation("Fråga", [new QuestionUnit(0, "Fråga", UnitIntent.Question, [], null, null, null)]);
        var fragments = entry.Asserts.Select((a, i) => new SurfaceFragment(a, $"Svar nummer{i}")).ToImmutableArray();
        var meaning = new ResponseMeaning.Assert(
            [entry.Id],
            [.. entry.Asserts],
            [.. entry.Asserts.Select(a => new AssertionBasis(a, entry.Mode, HeldAs.NotHeld, null, null, null, null, null))],
            fragments,
            [],
            []);
        return rig.Session.Execute(new CommitInterviewTurn(
            new CommandId(++rig.Command),
            rig.Token,
            new TurnCommitId("turn-" + rig.Command),
            entry.Person,
            interpretation,
            new ResponsePlan([new UnitPlan(0, meaning)]),
            [new DeliveredUnit(0, DeliveryKind.AuthoredFragments, string.Join(' ', fragments.Select(f => f.Text)))],
            ValidationContext.Empty));
    }

    private static readonly Deliver RealDelivery = (rig, entry) => RecordWithSession(rig, entry);

    private enum DeliveryFlaw
    {
        WritesTheLieIntoWorldFacts,
        RecordsTheLieAsASincereReport,
        RecordsWithoutTheAuthoringEntry,
        RecordsMoreThanTheEntryPermits,
    }

    private static Deliver FlawedDelivery(DeliveryFlaw flaw) => flaw switch
    {
        DeliveryFlaw.WritesTheLieIntoWorldFacts => (rig, entry) =>
        {
            var result = RecordWithSession(rig, entry);
            rig.Facts.Apply(Info.WorldEvent(Info.Event("lie" + rig.Command), EventProvenance.PlayerCaused, entry.Asserts.Select(a => Info.Set(a.Proposition, a.Polarity == Polarity.Affirms)).ToArray()));
            return result;
        },
        DeliveryFlaw.RecordsTheLieAsASincereReport => (rig, entry) => Append(rig, entry, entry.Asserts, AssertionMode.Report, entry.Id),
        DeliveryFlaw.RecordsWithoutTheAuthoringEntry => (rig, entry) => Append(rig, entry, entry.Asserts, entry.Mode, null),
        DeliveryFlaw.RecordsMoreThanTheEntryPermits => (rig, entry) => Append(rig, entry, [.. entry.Asserts, A(5, true)], entry.Mode, entry.Id),
        _ => throw new ArgumentOutOfRangeException(nameof(flaw)),
    };

    private static CommandResult? Append(Rig rig, PniEntry entry, IEnumerable<Assertion> content, AssertionMode mode, PniEntryId? permittedBy)
    {
        var statement = new Statement(Info.Stmt(++rig.Command), entry.Person, StatementKind.Assertion, content, Known.Unknown<TimeKnown>(), Info.At(5_000), Certainty.Certain, mode, permittedBy: permittedBy);
        Assert.Equal(StatementAppendOutcome.Appended, rig.Log.Append(statement));
        rig.Known.Learn(statement.Id);
        return null;
    }

    private sealed record RecordingPlan(IReadOnlyList<PniEntry> Entries, IReadOnlyList<Hold> Holds, WorldFacts Facts, IReadOnlyList<int> Order);

    /// <summary>One authored lie per topic 0 to 2 (each contrary to its own held proposition), one sincere report on topic 3 and one withhold on topic 4, and a random objective truth.</summary>
    private static RecordingPlan PlanOfSeed(int seed)
    {
        var r = new Rng(seed);
        var holds = Enumerable.Range(0, PropCount).Select(p => new Hold(p, r.Chance(50), r.Chance(60))).ToList();
        var lies = r.Next(1, 4);
        var entries = new List<PniEntry>();
        for (var k = 0; k < lies; k++)
        {
            entries.Add(ToEntry(new Ent(k, k, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [(k, !holds[k].Affirms)], [k], false, false, null, r.Chance(50) ? PniAuthorship.AuthoredByMystery : PniAuthorship.ExplicitlyAllowedByMystery)));
        }

        entries.Add(ToEntry(new Ent(lies, 3, AssertionMode.Report, DisclosurePermission.Disclose, [(3, holds[3].Affirms)], [], false, false, null, PniAuthorship.AuthoredByMystery)));
        entries.Add(ToEntry(new Ent(lies + 1, 4, AssertionMode.Omission, DisclosurePermission.Withhold, [], [], false, false, null, PniAuthorship.AuthoredByMystery)));

        var facts = new WorldFacts();
        var factCount = r.Next(0, 5);
        for (var i = 0; i < factCount; i++)
        {
            facts.Apply(Info.WorldEvent(Info.Event("init" + i), (EventProvenance)r.Next(0, 4), Info.Set(P(r.Next(PropCount)), r.Chance(50))));
        }

        return new RecordingPlan(entries, holds, facts, Enumerable.Range(0, entries.Count).OrderBy(_ => r.Next(1_000_000)).ToList());
    }

    /// <summary>What the person knows, believes and may say: the parts that no statement, lie or avoidance may ever change.</summary>
    private static string HoldingsOnly(IntervieweeHoldings h) => string.Join("|", Snapshot(h).Split('|').Take(3));

    private static string FactsSnapshot(WorldFacts facts) =>
        string.Join(";", Enumerable.Range(0, PropCount).Select(i => $"{facts.Truth(P(i))}/{facts.Record(P(i))}")) + "|" + facts.AppliedEvents.Count;

    private static string? CheckRecording(int seed, Deliver deliver)
    {
        var plan = PlanOfSeed(seed);
        var rig = new Rig(plan.Entries, plan.Facts);
        var person = BuildHoldings(new Scenario(false, plan.Holds, [], [], new HashSet<int>(), [0]), rig.Log);
        var holdings = new IntervieweeHoldings(person.Profile, person.Knowledge, person.Beliefs, [], rig.Log, Narratives(plan.Entries));
        var holdingsBefore = HoldingsOnly(holdings);

        // the plan of each topic, before anything is said
        var planned = new Dictionary<int, ResponseMeaning>();
        foreach (var entry in plan.Entries)
        {
            planned[IndexOf(entry.Topic)] = ResponsePlanner.PlanTopic(holdings, entry.Topic);
        }

        var factsBefore = FactsSnapshot(plan.Facts);
        var disclosing = plan.Entries.Where(e => e.Permission == DisclosurePermission.Disclose).ToList();
        foreach (var entry in plan.Order.Select(i => plan.Entries[i]).Where(e => e.Permission == DisclosurePermission.Disclose))
        {
            var meaning = planned[IndexOf(entry.Topic)] as ResponseMeaning.Assert;
            if (meaning is null || !meaning.Content.SequenceEqual(entry.Asserts))
            {
                return $"{entry.Id}: the plan of an authored, consistent entry is not exactly its assertions";
            }

            if (entry.IsLie != meaning.Basis.All(b => b.Mode == AssertionMode.IntentionallyContraryToBelief))
            {
                return $"{entry.Id}: the plan does not carry the assertion mode of its entry";
            }

            var result = deliver(rig, entry);
            if (result is not null && !result.IsAccepted)
            {
                return $"{entry.Id}: the recording was rejected";
            }
        }

        foreach (var entry in disclosing)
        {
            var recorded = rig.Log.Entries.Where(s => entry.Id.Equals(s.PermittedBy)).ToList();
            if (recorded.Count != 1)
            {
                return $"{entry.Id}: {recorded.Count} statements are recorded with this authoring entry (one expected)";
            }

            var statement = recorded[0];
            if (statement.AssertionMode != entry.Mode || statement.Kind != StatementKind.Assertion || !statement.Speaker.Equals(entry.Person))
            {
                return $"{entry.Id}: the statement does not carry the speaker, kind and assertion mode of its entry";
            }

            if (!statement.Content.SequenceEqual(entry.Asserts) || !entry.Permits(statement))
            {
                return $"{entry.Id}: the statement leaves the Permitted_Narrative_Information of its entry";
            }

            if (!rig.Known.Knows(statement.Id))
            {
                return $"{entry.Id}: the Player did not hear the statement";
            }
        }

        if (rig.Log.Count != disclosing.Count)
        {
            return $"the log holds {rig.Log.Count} statements for {disclosing.Count} delivered entries";
        }

        // R9.9: a statement, a lie included, leaves objective truth, knowledge and belief unchanged
        if (FactsSnapshot(plan.Facts) != factsBefore)
        {
            return "a recorded lie changed the objective facts";
        }

        if (HoldingsOnly(holdings) != holdingsBefore)
        {
            return "a recorded lie changed what the person knows or believes";
        }

        if (deliver == RealDelivery)
        {
            // asking again records nothing new, through the same path
            foreach (var entry in disclosing)
            {
                var again = RecordWithSession(rig, entry);
                if (!again.IsAccepted || again.Events.OfType<DomainEvent.StatementRecorded>().Any() || rig.Log.Count != disclosing.Count)
                {
                    return $"{entry.Id}: asking again recorded something new";
                }
            }
        }

        // a later encounter over the same log: what the person may say is unchanged by its own recorded statements
        var later = new IntervieweeHoldings(person.Profile, person.Knowledge, person.Beliefs, [], rig.Log, Narratives(plan.Entries));
        foreach (var entry in plan.Entries)
        {
            var now = ResponsePlanner.PlanTopic(later, entry.Topic);
            if (Canon(now) != Canon(planned[IndexOf(entry.Topic)]))
            {
                return $"{entry.Id}: the plan changed from {Canon(planned[IndexOf(entry.Topic)])} to {Canon(now)} after the statement was recorded";
            }
        }

        return null;
    }

    private static PermittedNarrativeInformation Narratives(IEnumerable<PniEntry> entries)
    {
        var narratives = new PermittedNarrativeInformation();
        foreach (var entry in entries)
        {
            Assert.True(narratives.Add(entry));
        }

        return narratives;
    }

    /// <summary>Feature: stadens-fall, Property 41. **Validates: Requirements R9.9, R9.10, R38.9**</summary>
    [Fact]
    public void Property_41_a_delivered_lie_is_recorded_as_a_statement_with_its_assertion_mode_inside_its_entry_and_leaves_objective_truth_unchanged()
    {
        Gen.Int.Sample(seed => CheckRecording(seed, RealDelivery) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckRecording(seed, RealDelivery)}");
    }

    [Fact]
    public void Teeth_each_recorder_that_writes_the_lie_into_the_facts_mislabels_it_or_records_more_than_the_entry_permits_is_detected()
    {
        var seeds = Enumerable.Range(0, TeethSeeds).ToList();
        foreach (var seed in seeds)
        {
            Assert.Null(CheckRecording(seed, RealDelivery));
        }

        var report = new List<string>();
        foreach (var flaw in Enum.GetValues<DeliveryFlaw>())
        {
            var deliver = FlawedDelivery(flaw);
            var detected = seeds.Count(seed => CheckRecording(seed, deliver) is not null);
            report.Add($"{flaw}: {detected} of {TeethSeeds}");
            Assert.True(detected > 0, $"{flaw} was never detected. {string.Join("; ", report)}");
        }
    }

    [Fact]
    public void No_member_of_the_session_recording_path_can_reach_or_change_objective_truth()
    {
        // The command handler gets an ISessionMutator. Nothing it exposes takes or returns WorldFacts, a fact change or a world event, so a statement, a lie included, cannot alter a fact (R9.9).
        var types = new[] { typeof(ISessionMutator), typeof(CommitInterviewTurn), typeof(AuthoredNarrativeAccess), typeof(GameSession) };
        var forbidden = new[] { typeof(WorldFacts), typeof(WorldEvent), typeof(FactChange), typeof(FactRecord) };
        foreach (var type in types)
        {
            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                Assert.DoesNotContain(TypesOf(member), t => forbidden.Contains(t));
            }
        }

        // and the response planner and holdings take no WorldFacts either (R38.9)
        foreach (var type in new[] { typeof(ResponsePlanner), typeof(IntervieweeHoldings), typeof(PniEntry), typeof(PniConsistency) })
        {
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                Assert.DoesNotContain(method.GetParameters(), p => forbidden.Contains(p.ParameterType));
            }

            foreach (var ctor in type.GetConstructors())
            {
                Assert.DoesNotContain(ctor.GetParameters(), p => forbidden.Contains(p.ParameterType));
            }
        }
    }

    /// <summary>The types that a member takes or returns (properties, fields, methods and constructors).</summary>
    private static Type[] TypesOf(MemberInfo member) => member switch
    {
        PropertyInfo p => [p.PropertyType],
        FieldInfo f => [f.FieldType],
        MethodInfo m => [.. m.GetParameters().Select(x => x.ParameterType), m.ReturnType],
        ConstructorInfo c => [.. c.GetParameters().Select(x => x.ParameterType)],
        _ => [],
    };

    // ==== Player-visible projections ===============================================================================================================

    private static readonly Type[] ProjectionRoots =
    [
        typeof(JournalView), typeof(JournalRecordEntry), typeof(JournalNoteEntry), typeof(CommandResult), typeof(CommandOutput), typeof(DomainEvent), typeof(PlayerMessage),
        typeof(InterpretationContext), typeof(ContextEntry), typeof(TranscriptView), typeof(TranscriptTurnView), typeof(TranscriptLine),
    ];

    /// <summary>A member or type name that marks a statement as a lie or as true, or carries its assertion mode or authoring entry (R9.11).</summary>
    private static readonly Regex MarkerName = new(
        "(Lie|Lies|Lied|Lying|Liar|True|False|Truthful|Untrue|Truth|Sincere|Deceptive|Deceit)(?![a-z])|AssertionMode|PermittedBy|Contrary|HeldAs",
        RegexOptions.CultureInvariant);

    private static readonly Type[] InternalTypes =
        [typeof(AssertionMode), typeof(PniEntry), typeof(PniEntryId), typeof(PniAuthorship), typeof(HeldAs), typeof(AssertionBasis), typeof(ResponsePlan), typeof(UnitPlan), typeof(Statement), typeof(WorldFacts)];

    private static bool IsOurs(Type t) => t.Assembly.GetName().Name?.StartsWith("StadensFall.", StringComparison.Ordinal) == true;

    private static IEnumerable<Type> Unwrap(Type t) => t.HasElementType ? Unwrap(t.GetElementType()!) : t.IsGenericType ? new[] { t.GetGenericTypeDefinition() }.Concat(t.GetGenericArguments().SelectMany(Unwrap)) : [t];

    private static HashSet<Type> ReachableFrom(IEnumerable<Type> roots)
    {
        var seen = new HashSet<Type>();
        var queue = new Queue<Type>(roots);
        while (queue.Count > 0)
        {
            var type = queue.Dequeue();
            if (!seen.Add(type) || !IsOurs(type))
            {
                continue;
            }

            // What a Player-visible value exposes is what its properties and fields hold and what its methods return. The inputs of a builder are not exposed.
            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).Where(m => m is PropertyInfo or FieldInfo or MethodInfo { IsSpecialName: false }))
            {
                var exposed = member is MethodInfo method ? [method.ReturnType] : TypesOf(member);
                foreach (var next in exposed.SelectMany(Unwrap))
                {
                    queue.Enqueue(next);
                }
            }

            foreach (var nested in type.GetNestedTypes(BindingFlags.Public))
            {
                queue.Enqueue(nested);
            }

            foreach (var sub in type.Assembly.GetTypes().Where(t => (t.IsPublic || t.IsNestedPublic) && t != type && type.IsAssignableFrom(t)))
            {
                queue.Enqueue(sub);
            }
        }

        return seen;
    }

    private static List<string> Violations(IEnumerable<Type> types)
    {
        var found = new List<string>();
        foreach (var type in types.Where(IsOurs))
        {
            if (InternalTypes.Contains(type) || (type.DeclaringType is { } outer && outer == typeof(ResponseMeaning)) || MarkerName.IsMatch(type.Name))
            {
                found.Add($"{type.FullName}: a type that carries an assertion mode, an authoring entry or a lie or truth marker");
            }

            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).Where(m => m is PropertyInfo or FieldInfo))
            {
                if (MarkerName.IsMatch(member.Name))
                {
                    found.Add($"{type.FullName}.{member.Name}: a lie or truth marker, an assertion mode or an authoring entry");
                }
            }
        }

        return found;
    }

    private static readonly string[] MarkerWords =
        ["IntentionallyContraryToBelief", "Contrary", "AssertionMode", "PermittedBy", "lögn", "ljug", "osann", "falsk", "Omission", "Observation", "Belief", "Report"];

    /// <summary>Everything that a Player-visible value exposes, as text: every string, identifier, enum and property, recursively.</summary>
    private static string ExposedText(params object?[] values)
    {
        var builder = new StringBuilder();
        foreach (var value in values)
        {
            Flatten(value, builder, 0);
        }

        return builder.ToString();
    }

    private static void Flatten(object? value, StringBuilder builder, int depth)
    {
        if (value is null || depth > 8)
        {
            return;
        }

        if (value is string text)
        {
            builder.Append(text).Append('\n');
            return;
        }

        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum)
        {
            builder.Append(value).Append('\n');
            return;
        }

        if (value is System.Collections.IEnumerable sequence)
        {
            foreach (var item in sequence)
            {
                Flatten(item, builder, depth + 1);
            }

            return;
        }

        builder.Append(value).Append('\n');
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0))
        {
            Flatten(property.GetValue(value), builder, depth + 1);
        }
    }

    /// <summary>The shape of a value: its type and the names and types of its members, never a value. A lie and a sincere statement must have the same shape.</summary>
    private static string ShapeOf(object? value, int depth = 0)
    {
        if (value is null || depth > 6)
        {
            return "-";
        }

        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum || value is string)
        {
            return type.Name;
        }

        if (value is System.Collections.IEnumerable sequence)
        {
            return "[" + string.Join(",", sequence.Cast<object?>().Select(x => ShapeOf(x, depth + 1))) + "]";
        }

        return type.Name + "{" + string.Join(",", type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0).Select(p => p.Name + ":" + ShapeOf(p.GetValue(value), depth + 1))) + "}";
    }

    [Fact]
    public void No_player_visible_type_carries_an_assertion_mode_an_authoring_entry_or_a_lie_or_truth_marker()
    {
        var reachable = ReachableFrom(ProjectionRoots);

        // the walk is real: it reaches the projection types and the identifiers below them, and a statement is reachable only as an identifier
        Assert.Contains(typeof(JournalRecordEntry), reachable);
        Assert.Contains(typeof(DomainEvent.StatementRecorded), reachable);
        Assert.Contains(typeof(CommandOutput.TurnCommitted), reachable);
        Assert.Contains(typeof(StatementId), reachable);
        Assert.Contains(typeof(ContextEntry), reachable);
        Assert.Contains(typeof(Referent.OfStatement), reachable);
        Assert.Empty(Violations(reachable));
    }

    private sealed record LeakyMode(StatementId Id, AssertionMode Mode);

    private sealed record LieMarked(StatementId Id, bool IsLie);

    private sealed record TruthMarked(StatementId Id, bool IsTrue);

    private sealed record EntryMarked(StatementId Id, PniEntryId PermittedBy);

    private sealed record HeldMarked(StatementId Id, HeldAs Basis);

    private sealed record PlanLeak(ResponsePlan Plan);

    private sealed record TextMarked(StatementId Id, string Label);

    [Fact]
    public void Teeth_a_projection_that_marks_a_lie_or_truth_or_carries_the_mode_or_the_entry_is_detected_by_type_and_by_text()
    {
        foreach (var leaky in new[] { typeof(LeakyMode), typeof(LieMarked), typeof(TruthMarked), typeof(EntryMarked), typeof(HeldMarked), typeof(PlanLeak) })
        {
            Assert.NotEmpty(Violations(ReachableFrom([leaky])));
        }

        var id = Info.Stmt(1);
        Assert.Contains("IntentionallyContraryToBelief", ExposedText(new LeakyMode(id, AssertionMode.IntentionallyContraryToBelief)), StringComparison.Ordinal);
        Assert.Contains(MarkerWords, w => ExposedText(new TextMarked(id, "uttalande (lögn)")).Contains(w, StringComparison.Ordinal));
        Assert.Contains(MarkerWords, w => ExposedText(new TextMarked(id, "osann uppgift")).Contains(w, StringComparison.Ordinal));
        Assert.DoesNotContain(MarkerWords, w => ExposedText(new TextMarked(id, "uttalande av Ragnar Ek")).Contains(w, StringComparison.Ordinal));
        Assert.NotEqual(ShapeOf(new LieMarked(id, true)), ShapeOf(new TextMarked(id, "x")));
    }

    /// <summary>
    /// Delivers one authored lie and one sincere report through the real session. The Player's results, events, Journal and interpretation context have the same shape for both, expose
    /// no assertion mode, entry, lie or truth marker, and show no statement at all in the Journal (R9.11: a statement stays a statement until the Player draws a conclusion).
    /// </summary>
    private static string? CheckProjections(int seed)
    {
        var plan = PlanOfSeed(seed);
        var rig = new Rig(plan.Entries, plan.Facts);
        var lie = plan.Entries.First(e => e.IsLie);
        var sincere = plan.Entries.First(e => e.Mode == AssertionMode.Report);
        var lieResult = RecordWithSession(rig, lie);
        var sincereResult = RecordWithSession(rig, sincere);
        if (!lieResult.IsAccepted || !sincereResult.IsAccepted)
        {
            return "a recording was rejected";
        }

        var journal = rig.Session.Journal(new ViewerContext.Player());
        var session = new InterviewSession(Subject);
        var context = InterpretationContext.Build(session, "Ragnar Ek", [], [], new InvestigationState([]), rig.Known, rig.Log, "Vad sa du?");
        var statementEntries = context.Entries.Where(e => e.Referent is Referent.OfStatement).ToList();
        if (statementEntries.Count != 2 || statementEntries.Select(e => e.Label).Distinct().Count() != 1 || statementEntries.Any(e => e.Label != "uttalande av Ragnar Ek" || e.Aliases.Length != 0))
        {
            return "the interpretation context tells a lie and a sincere statement apart: " + string.Join(" | ", statementEntries.Select(e => e.Label));
        }

        if (ShapeOf(lieResult) != ShapeOf(sincereResult))
        {
            return "the result of recording a lie has another shape than that of a sincere statement";
        }

        if (journal.Records.Count != 0 || journal.Notes.Count != 0)
        {
            return "the Journal shows something that the Player never acquired, a statement included";
        }

        var exposed = ExposedText(lieResult, sincereResult, journal, context);
        return MarkerWords.FirstOrDefault(w => exposed.Contains(w, StringComparison.Ordinal)) is { } leaked ? $"a Player-visible value exposes '{leaked}'" : null;
    }

    /// <summary>Feature: stadens-fall, Property 41. **Validates: Requirements R9.11**</summary>
    [Fact]
    public void Property_41_no_player_visible_projection_marks_a_statement_as_a_lie_or_as_true_or_exposes_its_mode()
    {
        Gen.Int.Sample(seed => CheckProjections(seed) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckProjections(seed)}");
    }
}
