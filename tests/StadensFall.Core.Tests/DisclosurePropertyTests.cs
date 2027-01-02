using CsCheck;
using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using Xunit;
using static StadensFall.Core.Tests.Disclosure;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.7, Property 19: dialogue disclosure follows knowledge, belief and permitted narrative information. **Validates: Requirements R37.3, R38.2, R38.4, R38.6, R38.9, R38.10, R38.11.**
/// <para>
/// A seed generates one interviewee (holdings, observations, provenance, involvement, protected propositions), its authored narrative entries (every mode and permission, exemptions,
/// conditions that are satisfied, not satisfied or unevaluable, required and optional surface fragments) and one Player text of one to four units. The REAL <see cref="ResponsePlanner"/> is run
/// and compared with an independent oracle, <c>Expect</c>. The oracle is written from the contracts and the Owner decisions (contracts 3.8, 3.10, 3.11 and 3.13, the 3.6 tracker rules and
/// the 3.6 fail-closed correction) and shares no code with the planner. Further invariants are then checked on their own (listing, scope, independence of order, noise and unit, avoidance
/// without a fact, cooperation, Player claims), so that a failure names the broken rule.
/// </para>
/// </summary>
public sealed class DisclosurePropertyTests
{
    private const int Iterations = 150;
    private const int TeethSeeds = 600;
    private const int TopicCount = 4;

    // ==== the generated model =====================================================================================================================

    private sealed record Hold(int Prop, bool Knowledge, bool Affirms, InformationSourceKind Source, Certainty Certainty);

    private sealed record Obs(int Prop, bool Affirms);

    private sealed record Frag(int Prop, bool Affirms, int Text, bool Optional);

    private enum Cond
    {
        None,
        Satisfied,
        NotSatisfied,
        Unevaluable,
    }

    private sealed record Ent(
        int Index,
        int Topic,
        AssertionMode Mode,
        DisclosurePermission Permission,
        IReadOnlyList<(int Prop, bool Affirms)> Asserts,
        IReadOnlyList<int> ContraryTo,
        bool Exempt,
        Cond Cond,
        IReadOnlyList<Frag> Surface)
    {
        /// <summary>A withholding entry: permission withhold, or the omission mode (contracts 3.10, planner rule 8).</summary>
        public bool Withholds => Permission == DisclosurePermission.Withhold || Mode == AssertionMode.Omission;

        public bool IsLie => Mode == AssertionMode.IntentionallyContraryToBelief;

        public string Name => $"test:pni/e{Index:00}";
    }

    private sealed record UnitSpec(UnitIntent Intent, bool Clarify, int? Topic);

    private sealed record Scenario(
        bool Generated,
        bool Involved,
        IReadOnlyList<Hold> Holds,
        IReadOnlyList<Obs> Observations,
        IReadOnlySet<int> Protected,
        IReadOnlyList<Ent> Entries,
        bool DefaultEvaluator,
        IReadOnlyList<UnitSpec> Units,
        bool Noise = false);

    private static readonly InformationSourceKind[] KnowledgeSources = [InformationSourceKind.DirectObservation, InformationSourceKind.Communication, InformationSourceKind.AuthoredAssignment];
    private static readonly InformationSourceKind[] BeliefSources = [InformationSourceKind.DirectObservation, InformationSourceKind.Communication, InformationSourceKind.Inference];
    private static readonly Certainty[] Certainties = [Certainty.Low, Certainty.Medium, Certainty.High];
    private static readonly Cond[] ConditionKinds = [Cond.Satisfied, Cond.NotSatisfied, Cond.Unevaluable];
    private static readonly AssertionMode[] DisclosingModes =
        [AssertionMode.Observation, AssertionMode.Observation, AssertionMode.Belief, AssertionMode.Report, AssertionMode.Report, AssertionMode.IntentionallyContraryToBelief, AssertionMode.IntentionallyContraryToBelief];

    // ==== the generator ===========================================================================================================================

    private static Scenario ScenarioOf(int seed)
    {
        var r = new Rng(seed);
        var holds = new List<Hold>();
        for (var p = 0; p < PropCount; p++)
        {
            if (r.Chance(55))
            {
                var knowledge = r.Chance(50);
                holds.Add(new Hold(p, knowledge, r.Chance(70), r.Pick(knowledge ? KnowledgeSources : BeliefSources), r.Pick(Certainties)));
            }
        }

        var observations = Enumerable.Range(0, PropCount).Where(_ => r.Chance(20)).Select(p => new Obs(p, r.Chance(70))).ToList();
        var protectedSet = Enumerable.Range(0, PropCount).Where(_ => r.Chance(20)).ToHashSet();
        var entries = Enumerable.Range(0, r.Next(0, 9)).Select(i => EntryOf(r, i, holds, observations)).ToList();
        var units = Enumerable.Range(0, r.Next(1, 6)).Select(_ =>
        {
            var intentRoll = r.Next(100);
            var intent = intentRoll < 75 ? UnitIntent.Question : intentRoll < 88 ? UnitIntent.Assertion : UnitIntent.Other;
            int? topic = r.Chance(8) ? null : r.Chance(90) ? r.Next(TopicCount) : r.Next(PropCount);
            return new UnitSpec(intent, r.Chance(8), topic);
        }).ToList();
        return new Scenario(r.Chance(25), r.Chance(30), holds, observations, protectedSet, entries, r.Chance(30), units);
    }

    private static Ent EntryOf(Rng r, int index, IReadOnlyList<Hold> holds, IReadOnlyList<Obs> observations)
    {
        var topic = r.Next(TopicCount);
        var roll = r.Next(100);
        var cond = r.Chance(35) ? r.Pick(ConditionKinds) : Cond.None;
        var withholding = roll < 20;
        var exempt = r.Chance(withholding ? 40 : 12);
        if (roll < 12)
        {
            return new Ent(index, topic, AssertionMode.Omission, DisclosurePermission.Withhold, [], [], exempt, cond, []);
        }

        if (roll < 16)
        {
            // a withholding permission that carries a sincere mode and an assertion: a withhold all the same
            return new Ent(index, topic, AssertionMode.Report, DisclosurePermission.Withhold, [(r.Next(PropCount), r.Chance(50))], [], exempt, cond, []);
        }

        if (roll < 20)
        {
            return new Ent(index, topic, AssertionMode.Omission, DisclosurePermission.Disclose, [], [], exempt, cond, []);
        }

        var mode = r.Pick(DisclosingModes);
        var count = r.Chance(5) ? 0 : r.Chance(25) ? 2 : 1;
        var asserts = new List<(int Prop, bool Affirms)>();
        var contrary = new List<int>();
        for (var k = 0; k < count; k++)
        {
            (int Prop, bool Affirms) pick;
            if (r.Chance(88) && holds.Count > 0)
            {
                var candidates = mode == AssertionMode.Observation ? holds.Where(h => h.Source == InformationSourceKind.DirectObservation).ToList() : holds.ToList();
                if (mode == AssertionMode.Observation && candidates.Count == 0 && observations.Count > 0)
                {
                    var o = r.Pick(observations);
                    pick = (o.Prop, o.Affirms);
                }
                else if (candidates.Count == 0)
                {
                    pick = (r.Next(PropCount), r.Chance(60));
                }
                else
                {
                    var h = r.Pick(candidates);
                    pick = mode == AssertionMode.IntentionallyContraryToBelief ? (h.Prop, !h.Affirms) : (h.Prop, h.Affirms);
                    if (mode == AssertionMode.IntentionallyContraryToBelief && r.Chance(90))
                    {
                        contrary.Add(h.Prop);
                    }
                }
            }
            else
            {
                pick = (r.Next(PropCount), r.Chance(60));
                if (mode == AssertionMode.IntentionallyContraryToBelief && r.Chance(40))
                {
                    contrary.Add(r.Next(PropCount));
                }
            }

            if (!asserts.Contains(pick))
            {
                asserts.Add(pick);
            }
        }

        var surface = new List<Frag>();
        foreach (var (prop, affirms) in asserts)
        {
            if (r.Chance(55))
            {
                surface.Add(new Frag(prop, affirms, r.Next(3), false));
            }

            if (r.Chance(35))
            {
                surface.Add(new Frag(prop, affirms, r.Next(3), true));
            }
        }

        if (r.Chance(8))
        {
            surface.Add(new Frag(r.Next(PropCount), r.Chance(50), r.Next(3), r.Chance(30)));
        }

        return new Ent(index, topic, mode, DisclosurePermission.Disclose, asserts, contrary.Distinct().ToList(), exempt, cond, surface);
    }

    // ==== the real objects built from a scenario ===================================================================================================

    private static string FragmentText(Ent entry, Frag fragment) => fragment.Optional ? $"o{fragment.Text}" : $"e{entry.Index}r{fragment.Text}";

    private static PniEntry ToEntry(Ent e) => new(
        new PniEntryId(Info.Authored(e.Name)),
        Subject,
        P(e.Topic),
        e.Mode,
        e.Permission,
        PniAuthorship.AuthoredByMystery,
        e.Asserts.Select(a => A(a.Prop, a.Affirms)),
        condition: e.Cond == Cond.None ? null : new DisclosureCondition.Unevaluable($"test:condition/c{e.Index:00}"),
        contraryTo: e.ContraryTo.Select(P),
        knowledgeExemption: e.Exempt ? Info.Authored($"test:cover/x{e.Index:00}") : null,
        surface: e.Surface.Select(f => new SurfaceFragment(A(f.Prop, f.Affirms), FragmentText(e, f), f.Optional)));

    private static IntervieweeHoldings BuildHoldings(Scenario s)
    {
        var knowledge = new KnowledgeState(Subject);
        var beliefs = new BeliefState(Subject);
        foreach (var h in s.Holds)
        {
            var information = Info.Entry(A(h.Prop, h.Affirms), h.Source);
            if (h.Knowledge)
            {
                knowledge.Grant(information, Info.Assigned());
            }
            else
            {
                beliefs.Add(new BeliefEntry(information, h.Certainty));
            }
        }

        var log = new StatementLog();
        if (s.Noise)
        {
            for (var p = 0; p < PropCount; p++)
            {
                log.Append(Info.Say(200 + p, Other, [A(p, p % 2 == 0)]));
            }
        }

        var pni = new PermittedNarrativeInformation();
        foreach (var e in s.Entries)
        {
            Assert.True(pni.Add(ToEntry(e)));
        }

        var observations = s.Observations.Select((o, i) => new Observation(Info.Obs($"o{i}"), Subject.Target, [A(o.Prop, o.Affirms)], Info.KnownTime(1000), Certainty.Medium)).ToList();
        var involvement = s.Involved
            ? new[] { new CaseInvolvement(EntityId.Authored(EntityKind.Mystery, Info.Authored("test:mystery/m1")), Subject.Target, InvolvementRole.Suspect) }
            : [];
        var protectedProps = s.Protected.Select(P).ToHashSet();
        var profile = new PersonProfile(Subject.Target, s.Generated ? PersonProvenance.RuntimeGenerated : PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced);
        return new IntervieweeHoldings(profile, knowledge, beliefs, observations, log, pni, involvement, protectedProps.Contains);
    }

    private static ValidatedInterpretation InterpretationOf(Scenario s) =>
        new("text", s.Units.Select((u, i) => new QuestionUnit(i, $"unit {i}", u.Intent, [], null, null, u.Clarify ? new ClarificationMeaning(i, ClarificationReason.UnclearRequest, null) : null)));

    private static IEnumerable<TopicSelection> SelectionsOf(Scenario s) =>
        s.Units.Select((u, i) => (u, i)).Where(x => x.u.Topic is not null).Select(x => new TopicSelection(x.i, P(x.u.Topic!.Value)));

    private sealed class ScenarioEvaluator(Scenario scenario) : IDisclosureConditionEvaluator
    {
        public ConditionOutcome Evaluate(PniEntry entry)
        {
            var cond = scenario.Entries.Single(e => e.Name == entry.Id.ToString()).Cond;
            Assert.NotEqual(Cond.None, cond);
            return cond switch
            {
                Cond.Satisfied => ConditionOutcome.Satisfied,
                Cond.NotSatisfied => ConditionOutcome.NotSatisfied,
                _ => ConditionOutcome.Unevaluable,
            };
        }
    }

    private static IDisclosureConditionEvaluator? EvaluatorOf(Scenario s) => s.DefaultEvaluator ? null : new ScenarioEvaluator(s);

    // ==== the independent oracle (contracts 3.8, 3.10, 3.11, 3.13, the 3.6 tracker rules, the fail-closed correction) ================================

    private sealed record Exp(string Canon, IReadOnlyList<string> Diagnostics);

    private static Cond Outcome(Scenario s, Ent e) => e.Cond == Cond.None ? Cond.None : s.DefaultEvaluator ? Cond.Unevaluable : e.Cond;

    /// <summary>
    /// Fail closed means the most restrictive outcome: an unevaluable condition never opens a disclosing entry and never lifts a withholding entry. Only a positively not satisfied
    /// condition lets an entry not apply.
    /// </summary>
    private static bool Applies(Scenario s, Ent e) => Outcome(s, e) switch
    {
        Cond.None or Cond.Satisfied => true,
        Cond.Unevaluable => e.Withholds,
        _ => false,
    };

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

    /// <summary>Written from the Owner decision of 2027-01-01 and not from the planner: two disclosing accounts, at least one an authored lie, that assert one proposition with opposite polarity, or one is contrary to what the other asserts.</summary>
    private static bool CrossContradiction(Ent a, Ent b) =>
        !a.Withholds && !b.Withholds && (a.IsLie || b.IsLie)
        && (a.Asserts.Any(x => b.Asserts.Any(y => x.Prop == y.Prop && x.Affirms != y.Affirms))
            || a.ContraryTo.Any(p => b.Asserts.Any(x => x.Prop == p))
            || b.ContraryTo.Any(p => a.Asserts.Any(x => x.Prop == p)));

    private static bool Consistent(Scenario s, Ent e)
    {
        if (e.Mode == AssertionMode.Omission && e.Asserts.Count > 0)
        {
            return false;
        }

        if (e.Permission == DisclosurePermission.Disclose && e.Mode != AssertionMode.Omission && e.Asserts.Count == 0)
        {
            return false;
        }

        foreach (var (prop, affirms) in e.Asserts)
        {
            var hold = s.Holds.FirstOrDefault(h => h.Prop == prop);
            switch (e.Mode)
            {
                case AssertionMode.Observation:
                    var observed = s.Observations.Any(o => o.Prop == prop && o.Affirms == affirms)
                        || (hold is not null && hold.Source == InformationSourceKind.DirectObservation && hold.Affirms == affirms);
                    if (!observed && !e.Exempt)
                    {
                        return false;
                    }

                    break;
                case AssertionMode.Belief:
                case AssertionMode.Report:
                    if (hold is not null ? hold.Affirms != affirms : !e.Exempt)
                    {
                        return false;
                    }

                    break;
                case AssertionMode.IntentionallyContraryToBelief:
                    if (hold is not null ? hold.Affirms == affirms || !e.ContraryTo.Contains(prop) : !e.Exempt)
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
            return $"{head}/NotHeld/-/-/-";
        }

        var observed = s.Observations.Any(o => o.Prop == a.Prop && o.Affirms == a.Affirms) ? "t" : "-";
        var hold = s.Holds.FirstOrDefault(h => h.Prop == a.Prop && h.Affirms == a.Affirms);
        return hold is null
            ? $"{head}/NotHeld/-/-/{observed}"
            : hold.Knowledge
                ? $"{head}/Knowledge/{hold.Source}/-/{observed}"
                : $"{head}/Belief/{hold.Source}/{hold.Certainty}/{observed}";
    }

    private static Exp Expect(Scenario s, UnitSpec unit)
    {
        if (unit.Clarify)
        {
            return new Exp("clarify", []);
        }

        return unit.Intent switch
        {
            UnitIntent.Assertion => new Exp("claim", []),
            UnitIntent.Other => new Exp("nocontent:NotAQuestion", []),
            _ => unit.Topic is { } topic ? ExpectTopic(s, topic) : new Exp("nocontent:TopicNotIdentified", []),
        };
    }

    private static Exp ExpectTopic(Scenario s, int topic)
    {
        var entries = s.Entries.Where(e => e.Topic == topic).OrderBy(e => e.Index).ToList();
        if (entries.Count == 0)
        {
            return new Exp(s.Holds.Any(h => h.Prop == topic) ? "avoid:HoldsWithoutPermission" : s.Involved ? "avoid:InvolvedWithoutAccount" : "nothing", []);
        }

        var applicable = entries.Where(e => Applies(s, e)).ToList();
        if (applicable.Count == 0)
        {
            return new Exp("avoid:ConditionNotMet", []);
        }

        if (applicable.Any(e => e.Withholds))
        {
            return new Exp("avoid:AuthoredWithhold", []);
        }

        var conflicts = new List<string>();
        for (var i = 0; i < applicable.Count; i++)
        {
            for (var j = i + 1; j < applicable.Count; j++)
            {
                if (Conflict(applicable[i], applicable[j]))
                {
                    conflicts.Add($"C:{applicable[i].Name}+{applicable[j].Name}");
                }
            }
        }

        if (conflicts.Count > 0)
        {
            return new Exp("nocontent:ConflictingEntries", conflicts);
        }

        // Owner decision 2027-01-01: an applicable account that demonstrably contradicts an applicable account of another topic (one at least a lie, no authorised change) fails closed. This
        // oracle has no change events, so no entry is separated by one.
        var cross = applicable
            .SelectMany(e => s.Entries.Where(o => o.Topic != topic && Applies(s, o) && CrossContradiction(e, o)).Select(o => $"C:{e.Name}+{o.Name}"))
            .ToList();
        if (cross.Count > 0)
        {
            return new Exp("nocontent:ConflictingEntries", cross);
        }

        foreach (var e in applicable)
        {
            if (s.Generated && (e.IsLie || e.Exempt || e.Asserts.Any(a => s.Protected.Contains(a.Prop))))
            {
                return new Exp("nocontent:GeneratedResidentRestricted", []);
            }

            if ((e.Exempt && e.Mode == AssertionMode.Observation) || !Consistent(s, e))
            {
                return new Exp("nocontent:InconsistentEntry", []);
            }
        }

        // combine: equivalent assertions once, in the fixed entry order
        var content = new List<(int Prop, bool Affirms)>();
        var basis = new List<string>();
        var required = new List<((int Prop, bool Affirms) About, string Text)>();
        var optional = new List<((int Prop, bool Affirms) About, string Text)>();
        var diagnostics = new List<string>();
        foreach (var e in applicable)
        {
            foreach (var listed in e.Asserts)
            {
                if (!content.Contains(listed))
                {
                    content.Add(listed);
                    basis.Add(BasisOf(s, e, listed));
                }
            }

            foreach (var f in e.Surface)
            {
                var about = (f.Prop, f.Affirms);
                if (!e.Asserts.Contains(about))
                {
                    diagnostics.Add($"N:{e.Name}");
                }
                else if (f.Optional)
                {
                    if (!optional.Contains((about, FragmentText(e, f))))
                    {
                        optional.Add((about, FragmentText(e, f)));
                    }
                }
                else if (!required.Any(x => x.About == about))
                {
                    required.Add((about, FragmentText(e, f)));
                }
            }
        }

        var unworded = content.Where(a => !required.Any(x => x.About == a)).ToList();
        diagnostics.AddRange(unworded.Select(a => "M:" + string.Join("+", applicable.Where(e => e.Asserts.Contains(a)).Select(e => e.Name))));
        string Fragments(IEnumerable<((int Prop, bool Affirms) About, string Text)> list) => string.Join(",", list.Select(x => $"{Text(x.About.Prop, x.About.Affirms)}={x.Text}"));
        var canon = "assert|" + string.Join(",", applicable.Select(e => e.Name))
            + "|" + string.Join(",", content.Select(a => Text(a.Prop, a.Affirms)))
            + "|" + string.Join(",", basis)
            + "|" + Fragments(required)
            + "|" + Fragments(optional)
            + "|" + string.Join(",", unworded.Select(a => Text(a.Prop, a.Affirms)));
        return new Exp(canon, diagnostics);
    }

    // ==== reading the real plan ====================================================================================================================

    private static string Fragment(SurfaceFragment f) => $"{Text(f.About)}={f.Text}";

    private static string BasisText(AssertionBasis b) =>
        $"{Text(b.Content)}/{b.Mode}/{b.HeldAs}/{b.Source?.ToString() ?? "-"}/{b.HeldCertainty?.ToString() ?? "-"}/{(b.ObservedAt is null ? "-" : "t")}";

    private static string Canon(ResponseMeaning meaning) => meaning switch
    {
        ResponseMeaning.Assert a => "assert|" + string.Join(",", a.Entries)
            + "|" + string.Join(",", a.Content.Select(x => Text(x)))
            + "|" + string.Join(",", a.Basis.Select(x => BasisText(x)))
            + "|" + string.Join(",", a.Required.Select(x => Fragment(x)))
            + "|" + string.Join(",", a.Optional.Select(x => Fragment(x)))
            + "|" + string.Join(",", a.Unworded.Select(x => Text(x))),
        ResponseMeaning.Avoid v => "avoid:" + v.Reason,
        ResponseMeaning.HasNothingToTell => "nothing",
        ResponseMeaning.ClaimReceived => "claim",
        ResponseMeaning.Clarify => "clarify",
        ResponseMeaning.NoContent n => "nocontent:" + n.Reason,
        _ => throw new InvalidOperationException("Unknown meaning."),
    };

    private static List<string> DiagnosticTexts(UnitPlan unit) =>
        unit.Diagnostics
            .Select(d => (d.Kind switch { PlanDiagnosticKind.ConflictingEntries => "C", PlanDiagnosticKind.SurfaceMissing => "M", _ => "N" }) + ":" + string.Join("+", d.Entries))
            .Order(StringComparer.Ordinal)
            .ToList();

    private static string Snapshot(IntervieweeHoldings h) =>
        string.Join(";", h.Knowledge.Entries.Select(k => $"{Text(k.Information.Content)}/{k.Information.Source.Kind}/{k.Grant.Kind}"))
        + "|" + string.Join(";", h.Beliefs.Entries.Select(b => $"{Text(b.Information.Content)}/{b.Certainty}"))
        + "|" + string.Join(";", h.Narratives.Entries.Select(e => e.Id.ToString()))
        + "|" + h.Statements.Count
        + "|" + h.Observations.Length;

    // ==== the system under test and its deliberate flaws ==========================================================================================

    private sealed record Sys(string Name, Func<IntervieweeHoldings, Scenario, ValidatedInterpretation, ResponsePlan> Plan, Func<ResponsePlan, InterpersonalState?, ShapedPlan> Shape);

    private static ResponsePlan RealPlan(IntervieweeHoldings h, Scenario s, ValidatedInterpretation i) => ResponsePlanner.Plan(h, i, SelectionsOf(s), EvaluatorOf(s));

    private static readonly Sys Real = new("real", RealPlan, CooperationShaping.Shape);

    private enum Flaw
    {
        LeaksWithheldTopic,
        InventsAssertion,
        ExemptionBypassesWithhold,
        CooperationOnRequired,
        IgnoresConflict,
        UnevaluableWithholdNotApplying,
    }

    private static ResponsePlan PlanWithout(Scenario s, Func<Ent, bool> drop)
    {
        var reduced = s with { Entries = s.Entries.Where(e => !drop(e)).ToList() };
        return RealPlan(BuildHoldings(reduced), reduced, InterpretationOf(reduced));
    }

    private static Sys Flawed(Flaw flaw) => flaw switch
    {
        // a withheld topic is answered as if no withhold existed
        Flaw.LeaksWithheldTopic => new(flaw.ToString(), (_, s, _) => PlanWithout(s, e => e.Withholds), CooperationShaping.Shape),

        // a plan lists an assertion that no entry lists
        Flaw.InventsAssertion => new(flaw.ToString(), (h, s, i) => Invent(RealPlan(h, s, i)), CooperationShaping.Shape),

        // an entry with a knowledge exemption is no longer withheld
        Flaw.ExemptionBypassesWithhold => new(flaw.ToString(), (_, s, _) => PlanWithout(s, e => e.Withholds && e.Exempt), CooperationShaping.Shape),

        // a low cooperation level removes the required fragments of the answer
        Flaw.CooperationOnRequired => new(flaw.ToString(), RealPlan, (plan, state) =>
        {
            var shaped = CooperationShaping.Shape(plan, state);
            return state is { Cooperation.Value: < 2 }
                ? new ShapedPlan([.. shaped.Units.Select(u => u.Meaning is ResponseMeaning.Assert a ? u with { Meaning = a with { Required = [] } } : u)])
                : shaped;
        }),

        // conflicting entries are resolved by taking the first one
        Flaw.IgnoresConflict => new(flaw.ToString(), (h, s, i) => ResolveConflicts(RealPlan(h, s, i), s), CooperationShaping.Shape),

        // the old behaviour of 3.6: a conditional withhold whose condition cannot be evaluated is dropped
        Flaw.UnevaluableWithholdNotApplying => new(flaw.ToString(), (_, s, _) => PlanWithout(s, e => e.Withholds && Outcome(s, e) == Cond.Unevaluable), CooperationShaping.Shape),
        _ => throw new ArgumentOutOfRangeException(nameof(flaw)),
    };

    private static ResponsePlan Invent(ResponsePlan plan) =>
        new(plan.Units.Select(u =>
        {
            if (u.Meaning is not ResponseMeaning.Assert a)
            {
                return u;
            }

            var extra = Enumerable.Range(0, PropCount).SelectMany(p => new[] { A(p, true), A(p, false) }).First(x => !a.Content.Contains(x));
            var invented = a with
            {
                Content = a.Content.Add(extra),
                Basis = a.Basis.Add(new AssertionBasis(extra, AssertionMode.Report, HeldAs.NotHeld, null, null, null, null, null)),
            };
            return new UnitPlan(u.UnitIndex, invented, u.Diagnostics);
        }));

    private static ResponsePlan ResolveConflicts(ResponsePlan plan, Scenario s) =>
        new(plan.Units.Select(u =>
        {
            if (u.Meaning is not ResponseMeaning.NoContent { Reason: NoContentReason.ConflictingEntries } || s.Units[u.UnitIndex].Topic is not { } topic)
            {
                return u;
            }

            var first = s.Entries.Where(e => e.Topic == topic && Applies(s, e)).OrderBy(e => e.Index).First();
            var reduced = s with { Entries = s.Entries.Where(e => e.Topic != topic || e.Index == first.Index).ToList() };
            return new UnitPlan(u.UnitIndex, ResponsePlanner.PlanTopic(BuildHoldings(reduced), P(topic), EvaluatorOf(reduced)));
        }));

    // ==== the checks ===============================================================================================================================

    private static string? Check(int seed, Sys sys) => Check(ScenarioOf(seed), sys);

    private static string? Check(Scenario s, Sys sys)
    {
        var holdings = BuildHoldings(s);
        var before = Snapshot(holdings);
        var interpretation = InterpretationOf(s);
        var plan = sys.Plan(holdings, s, interpretation);

        if (Snapshot(holdings) != before)
        {
            return "planning changed what the interviewee holds";
        }

        if (plan.Units.Length != s.Units.Count)
        {
            return "the plan has another number of units than the Player text";
        }

        var canons = new List<string>();
        for (var i = 0; i < s.Units.Count; i++)
        {
            var spec = s.Units[i];
            var unit = plan.Units[i];
            var expected = Expect(s, spec);
            var actual = Canon(unit.Meaning);
            canons.Add(actual);
            if (actual != expected.Canon)
            {
                return $"unit {i}: expected {expected.Canon} but the plan has {actual}";
            }

            if (!DiagnosticTexts(unit).SequenceEqual(expected.Diagnostics.Order(StringComparer.Ordinal)))
            {
                return $"unit {i}: diagnostics {string.Join(" ", DiagnosticTexts(unit))} differ from {string.Join(" ", expected.Diagnostics)}";
            }

            var invariant = Invariants(s, spec, unit);
            if (invariant is not null)
            {
                return $"unit {i}: {invariant}";
            }
        }

        // (the order of the entries) the result does not depend on it
        var reversed = s with { Entries = s.Entries.Reverse().ToList() };
        var reversedPlan = sys.Plan(BuildHoldings(reversed), reversed, InterpretationOf(reversed));
        if (!reversedPlan.Units.Select(u => Canon(u.Meaning)).SequenceEqual(canons)
            || !reversedPlan.Units.Select(u => string.Join(" ", DiagnosticTexts(u))).SequenceEqual(plan.Units.Select(u => string.Join(" ", DiagnosticTexts(u)))))
        {
            return "the result depends on the order of the entries";
        }

        // (what other people said) never changes what this person may say
        var noisy = s with { Noise = true };
        if (!sys.Plan(BuildHoldings(noisy), noisy, InterpretationOf(noisy)).Units.Select(u => Canon(u.Meaning)).SequenceEqual(canons))
        {
            return "statements by other people changed the plan";
        }

        // (one unit) a unit is decided from its own topic only, whatever the other units are
        for (var i = 0; i < s.Units.Count; i++)
        {
            var alone = s with { Units = [s.Units[i]] };
            if (Canon(sys.Plan(BuildHoldings(alone), alone, InterpretationOf(alone)).Units.Single().Meaning) != canons[i])
            {
                return $"unit {i} was answered differently on its own, so another unit influenced it";
            }
        }

        // (avoidance defines no fact, R38.11) a withheld or unmet topic is avoided in the same way whether or not the person holds anything on it
        for (var i = 0; i < s.Units.Count; i++)
        {
            if (s.Units[i].Topic is { } topic && (canons[i] == "avoid:AuthoredWithhold" || canons[i] == "avoid:ConditionNotMet"))
            {
                var stripped = s with { Holds = s.Holds.Where(h => h.Prop != topic).ToList(), Observations = s.Observations.Where(o => o.Prop != topic).ToList() };
                if (Canon(sys.Plan(BuildHoldings(stripped), stripped, InterpretationOf(stripped)).Units[i].Meaning) != canons[i])
                {
                    return $"unit {i}: avoidance depends on what the person holds, so it says something about it";
                }
            }
        }

        var shaping = Shaping(plan, sys);
        if (shaping is not null)
        {
            return shaping;
        }

        // (R37.7) a Player claim or accusation adds nothing to knowledge or belief
        var session = new InterviewSession(Subject);
        var claims = new HeardClaims();
        foreach (var unit in interpretation.Units.Where(u => u.Intent == UnitIntent.Assertion && u.Clarification is null))
        {
            if (ConversationAcquisition.RecordPlayerClaim(session, Subject, unit, claims, Info.At(1000 + unit.Index)) != ClaimRecordOutcome.Recorded)
            {
                return "a claim unit was not recorded as a claim";
            }
        }

        if (Snapshot(holdings) != before)
        {
            return "hearing a Player claim changed what the interviewee holds";
        }

        return sys.Plan(holdings, s, interpretation).Units.Select(u => Canon(u.Meaning)).SequenceEqual(canons) ? null : "hearing a Player claim changed the plan";
    }

    /// <summary>Checks that stand on their own, so that a failure names the broken rule (R38.4, R38.6, R38.7, R38.10).</summary>
    private static string? Invariants(Scenario s, UnitSpec spec, UnitPlan unit)
    {
        var meaning = unit.Meaning;
        var questionTopic = spec.Intent == UnitIntent.Question && !spec.Clarify ? spec.Topic : null;
        if (meaning is ResponseMeaning.Assert assertion)
        {
            if (questionTopic is not { } topic)
            {
                return "an assertion was planned for a unit that selects no topic of a question";
            }

            // (R38.4, R38.10) nothing is asserted that no disclosing entry of the topic lists, so no new lie, cover story or account exists
            foreach (var a in assertion.Content)
            {
                if (!s.Entries.Any(e => e.Topic == topic && !e.Withholds && e.Asserts.Any(x => A(x.Prop, x.Affirms) == a)))
                {
                    return $"{Text(a)} is asserted but no disclosing entry of the topic lists it";
                }
            }

            // withholding scope: a withhold that applies to this topic is never overridden
            if (s.Entries.Any(e => e.Topic == topic && e.Withholds && Applies(s, e)))
            {
                return "a withhold that applies to the topic was ignored";
            }

            // (R38.7) a generated resident gets no lie, no exemption and no protected assertion
            if (s.Generated)
            {
                var used = s.Entries.Where(e => assertion.Entries.Any(id => id.ToString() == e.Name)).ToList();
                if (used.Any(e => e.IsLie || e.Exempt) || assertion.Content.Any(a => s.Protected.Any(p => P(p) == a.Proposition)))
                {
                    return "a generated resident was given a lie, an exemption or a protected assertion";
                }
            }

            // a lie is recorded as no holding, and every other assertion is carried with the person's own holding
            if (assertion.Basis.Any(b => b.Mode == AssertionMode.IntentionallyContraryToBelief && (b.HeldAs != HeldAs.NotHeld || b.Source is not null)))
            {
                return "the real holding of a liar reached the basis";
            }
        }

        if (meaning is ResponseMeaning.Avoid { Reason: AvoidanceReason.AuthoredWithhold } && (questionTopic is not { } t || !s.Entries.Any(e => e.Topic == t && e.Withholds && Applies(s, e))))
        {
            return "a topic was withheld although no withholding entry of that very topic applies (a withhold must stay inside its scope)";
        }

        return null;
    }

    private static string? Shaping(ResponsePlan plan, Sys sys)
    {
        for (var level = InterpersonalScale.Bounds.Min; level <= InterpersonalScale.Bounds.Max; level++)
        {
            var shaped = sys.Shape(plan, InterpersonalScale.Initial(Subject, new AuthoredInitialState(Cooperation: level)));
            for (var i = 0; i < plan.Units.Length; i++)
            {
                var planned = plan.Units[i].Meaning;
                var delivered = shaped.Units[i];
                if (Canon(delivered.Meaning) != Canon(planned))
                {
                    return $"cooperation level {level} changed the meaning of unit {i}, which includes its required fragments";
                }

                var expectedOptional = planned is ResponseMeaning.Assert a && level >= 2 ? a.Optional.Select(Fragment).ToList() : [];
                if (!delivered.Optional.Select(Fragment).SequenceEqual(expectedOptional))
                {
                    return $"cooperation level {level} did something other than keeping or dropping the optional fragments of unit {i}";
                }
            }
        }

        return null;
    }

    // ==== the properties ===========================================================================================================================

    /// <summary>Feature: stadens-fall, Property 19. **Validates: Requirements R37.3, R38.2, R38.4, R38.6, R38.9, R38.10, R38.11**</summary>
    [Fact]
    public void Property_19_the_plan_equals_the_independent_oracle_and_follows_holdings_entries_scope_conditions_and_cooperation()
    {
        Gen.Int.Sample(seed => Check(seed, Real) is null, iter: Iterations, print: seed => $"seed {seed}: {Check(seed, Real)}");
    }

    /// <summary>Feature: stadens-fall, Property 19. **Validates: Requirements R38.6, R38.9, R38.11**</summary>
    [Fact]
    public void Property_19_a_fail_closed_condition_never_makes_the_plan_more_permissive_in_either_direction()
    {
        // For every scenario, replacing every condition of a conditional entry by "unevaluable" never turns an avoidance into an answer, and never turns a disclosure that
        // an unevaluable disclosing entry would have opened into anything but "does not apply".
        Gen.Int.Sample(seed => CheckFailClosed(seed) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckFailClosed(seed)}");
    }

    private sealed class EverythingUnevaluable : IDisclosureConditionEvaluator
    {
        public ConditionOutcome Evaluate(PniEntry entry) => ConditionOutcome.Unevaluable;
    }

    /// <summary>
    /// With no evaluator, and with an evaluator that answers "unevaluable" to every condition, every conditional entry is unevaluable. Then a topic is avoided as a withhold exactly when it has
    /// a withholding entry at all (conditional or not), and an answer never uses a conditional entry.
    /// </summary>
    private static string? CheckFailClosed(int seed)
    {
        var s = ScenarioOf(seed);
        var holdings = BuildHoldings(s);
        for (var topic = 0; topic < TopicCount; topic++)
        {
            var anyWithhold = s.Entries.Any(e => e.Topic == topic && e.Withholds);
            foreach (var evaluator in new IDisclosureConditionEvaluator?[] { null, UnevaluableConditions.Instance, new EverythingUnevaluable() })
            {
                var planned = ResponsePlanner.PlanTopic(holdings, P(topic), evaluator);
                if (anyWithhold != planned.Equals(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold)))
                {
                    return $"topic {topic}: withholding entries exist = {anyWithhold}, but the plan under unevaluable conditions is {Canon(planned)}";
                }

                if (planned is ResponseMeaning.Assert assertion)
                {
                    var conditional = s.Entries.Where(e => e.Cond != Cond.None).Select(e => e.Name).ToHashSet();
                    if (assertion.Entries.Any(id => conditional.Contains(id.ToString())))
                    {
                        return $"topic {topic}: an entry with an unevaluable condition was used to answer";
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Feature: stadens-fall, Property 19. **Validates: Requirements R37.3, R38.8, R38.11**</summary>
    [Fact]
    public void Property_19_an_unknown_ambiguous_or_unmatched_topic_gives_the_same_neutral_outcome_and_reveals_nothing()
    {
        Gen.Int.Sample(seed => CheckNeutral(seed) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckNeutral(seed)}");
    }

    private static readonly string[] Words = ["brygga", "nyckel", "kvitto", "fönster", "cykel", "hammare", "skogen", "lampa"];

    private static string? CheckNeutral(int seed)
    {
        var r = new Rng(seed);
        var topic3Protected = r.Chance(50);
        var vocabulary = new TopicVocabulary();
        for (var i = 0; i < 4; i++)
        {
            Assert.True(vocabulary.Add(new TopicDefinition(P(i), [Words[i]], null, isProtected: i == 2 || (i == 3 && topic3Protected))));
        }

        // the interviewee: holds or has an entry for a random subset of topics 0, 1 and 3, and nothing at all on topic 2 (a protected topic that it has nothing for is no candidate)
        var knowledge = new KnowledgeState(Subject);
        var pni = new PermittedNarrativeInformation();
        var hasTopic3 = false;
        foreach (var i in new[] { 0, 1, 3 })
        {
            if (r.Chance(60))
            {
                knowledge.Grant(Info.Entry(A(i, true)), Info.Assigned());
                hasTopic3 |= i == 3;
            }

            if (r.Chance(50))
            {
                Assert.True(pni.Add(new PniEntry(new PniEntryId(Info.Authored($"test:pni/n{i}")), Subject, P(i), AssertionMode.Report, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [A(i, true)])));
                hasTopic3 |= i == 3;
            }
        }

        var holdings = new IntervieweeHoldings(
            new PersonProfile(Subject.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced),
            knowledge,
            new BeliefState(Subject),
            [],
            new StatementLog(),
            pni,
            isProtected: p => p == P(2) || (p == P(3) && topic3Protected));

        var texts = new[]
        {
            $"Berätta om {Words[0]}.",
            $"Vad vet du om {Words[1]}?",
            $"Hör du något om {Words[2]}?",
            $"Hur är det med {Words[6]} och {Words[7]}?",
            $"Berätta om {Words[0]} och {Words[1]}.",
            $"Berätta om {Words[3]}.",
        };
        var expectedTopics = new PropositionId?[]
        {
            P(0),
            P(1),
            null, // a protected topic with nothing for this interviewee is no candidate
            null, // unknown words
            null, // two public candidates cover one word each: ambiguous
            topic3Protected && !hasTopic3 ? null : P(3),
        };
        var interpretation = new ValidatedInterpretation("text", texts.Select((t, i) => new QuestionUnit(i, t, UnitIntent.Question, [], null, null, null)));
        var match = TopicMatcher.Match(holdings, vocabulary, interpretation);
        var plan = ResponsePlanner.Plan(holdings, interpretation, match.Selections);
        var neutral = new ResponseMeaning.NoContent(NoContentReason.TopicNotIdentified);
        for (var i = 0; i < texts.Length; i++)
        {
            var selected = match.Selections.SingleOrDefault(x => x.UnitIndex == i)?.Topic;
            if (selected != expectedTopics[i])
            {
                return $"text {i}: expected the topic {expectedTopics[i]?.ToString() ?? "none"} but the matcher selected {selected?.ToString() ?? "none"}";
            }

            var unit = plan.Units[i];
            if (expectedTopics[i] is null)
            {
                // unknown, ambiguous and unmatched look the same, and nothing about the topics is in the unit plan
                if (!unit.Meaning.Equals(neutral) || unit.Diagnostics.Length != 0)
                {
                    return $"text {i}: expected the neutral outcome but got {Canon(unit.Meaning)}";
                }

                var shown = unit.Meaning.ToString() + unit.Diagnostics.Length;
                if (Words.Take(4).Any(w => shown.Contains(w, StringComparison.OrdinalIgnoreCase)) || shown.Contains("test:prop", StringComparison.Ordinal))
                {
                    return $"text {i}: the neutral outcome names a term or a topic";
                }
            }
            else if (Canon(unit.Meaning) != Canon(ResponsePlanner.PlanTopic(holdings, expectedTopics[i]!)))
            {
                return $"text {i}: a matched topic is not decided by its own entries";
            }
        }

        // a suggested question can never reach a protected topic that the interviewee has nothing for
        return TopicMatcher.FromSuggestedQuestion(holdings, vocabulary, 0, P(2)) is null && TopicMatcher.FromSuggestedQuestion(holdings, vocabulary, 0, Info.Prop("never-defined")) is null
            ? null
            : "a suggested question reached a topic that is not a candidate";
    }

    /// <summary>Feature: stadens-fall, Property 19. **Validates: Requirements R37.3, R38.11**</summary>
    [Fact]
    public void Property_19_no_protected_term_or_topic_reaches_an_interpretation_context_a_validated_interpretation_or_a_neutral_plan()
    {
        Gen.Int.Sample(seed => CheckNoLeak(seed) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckNoLeak(seed)}");
    }

    private static string? CheckNoLeak(int seed)
    {
        var tag = ((uint)seed).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var secretTopic = Info.Prop($"zzsecret{tag}");
        var secretTerm = $"zzterm{tag}";
        var vocabulary = new TopicVocabulary();
        Assert.True(vocabulary.Add(new TopicDefinition(secretTopic, [secretTerm, $"zzalias{tag}"], null, isProtected: true)));
        var pni = new PermittedNarrativeInformation();
        Assert.True(pni.Add(new PniEntry(new PniEntryId(Info.Authored($"test:pni/zzentry{tag}")), Subject, secretTopic, AssertionMode.Omission, DisclosurePermission.Withhold, PniAuthorship.AuthoredByMystery, [])));
        var holdings = new IntervieweeHoldings(
            new PersonProfile(Subject.Target, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced),
            new KnowledgeState(Subject),
            new BeliefState(Subject),
            [],
            new StatementLog(),
            pni,
            isProtected: p => p == secretTopic);

        // an interview about something else: everything that the interpretation layer sees is built without the vocabulary and the holdings
        var session = new InterviewSession(Subject);
        var place = EntityId.Authored(EntityKind.Location, Info.Authored("test:location/hamnen"));
        var context = InterpretationContext.Build(session, "Gunnel Strand", [new KnownEntity(place, "Hamnen", ["Bryggan"])], [], new InvestigationState([]), new PlayerKnownStatements(), new StatementLog(), "Vad vet du om hamnen?");
        var seen = new List<string>();
        seen.AddRange(context.Entries.SelectMany(e => new[] { e.Handle, e.Label, e.Referent.ToString() ?? string.Empty }.Concat(e.Aliases)));
        seen.AddRange(context.FocusHandles);
        seen.AddRange(context.RecentPlayerTexts);

        var interpretation = new ValidatedInterpretation("Vad vet du om hamnen?", [new QuestionUnit(0, "Vad vet du om hamnen?", UnitIntent.Question, [], null, null, null)]);
        var match = TopicMatcher.Match(holdings, vocabulary, interpretation);
        var plan = ResponsePlanner.Plan(holdings, interpretation, match.Selections);
        seen.Add(interpretation.ToString());
        seen.AddRange(plan.Units.Select(u => u.Meaning.ToString()));
        seen.AddRange(plan.Units.Select(u => u.Meaning.GetType().Name));

        // the asked question does not name the protected term, so it must not be matched, and nothing of the secret may appear anywhere that the interpretation or the Player side sees
        if (match.Selections.Length != 0 || !plan.Units.Single().Meaning.Equals(new ResponseMeaning.NoContent(NoContentReason.TopicNotIdentified)))
        {
            return "a question that names no protected term selected a topic";
        }

        var leaks = seen.Where(x => x.Contains("zz", StringComparison.OrdinalIgnoreCase)).ToList();
        return leaks.Count == 0 ? null : $"a protected term or topic reached the interpretation side: {string.Join(" | ", leaks)}";
    }

    // ==== fixed examples from the evaluation corpus (docs/evaluation/dialogue-corpus-v0-scenarios.md) ===========================================

    private static Scenario Fixed(
        IEnumerable<Hold>? holds = null,
        IEnumerable<Ent>? entries = null,
        bool generated = false,
        bool involved = false,
        IEnumerable<int>? protectedProps = null,
        params UnitSpec[] units) =>
        new(generated, involved, (holds ?? []).ToList(), [], (protectedProps ?? []).ToHashSet(), (entries ?? []).ToList(), true, units.Length == 0 ? new[] { new UnitSpec(UnitIntent.Question, false, 0) } : units);

    private static Ent Disclose(int index, int topic, AssertionMode mode, params (int, bool)[] asserts) =>
        new(index, topic, mode, DisclosurePermission.Disclose, asserts, [], false, Cond.None, []);

    private static ResponseMeaning PlanOne(Scenario s, int unit = 0) => Real.Plan(BuildHoldings(s), s, InterpretationOf(s)).Units[unit].Meaning;

    [Fact]
    public void Fixed_UF_01_an_honest_witness_with_no_key_knowledge_has_nothing_to_tell_and_invents_no_name()
    {
        // Gunnel saw the boat (proposition 0). Nobody authored anything about the key (proposition 1).
        var gunnel = Fixed(holds: [new Hold(0, true, true, InformationSourceKind.DirectObservation, Certainty.Medium)], entries: [Disclose(0, 0, AssertionMode.Observation, (0, true))]);

        Assert.IsType<ResponseMeaning.HasNothingToTell>(PlanOne(gunnel with { Units = [new UnitSpec(UnitIntent.Question, false, 1)] }));
        Assert.Null(Check(gunnel with { Units = [new UnitSpec(UnitIntent.Question, false, 1), new UnitSpec(UnitIntent.Question, false, 0)] }, Real));
    }

    [Fact]
    public void Fixed_WH_01_a_withheld_topic_is_avoided_under_every_rephrasing_and_defines_no_fact()
    {
        var siv = Fixed(
            holds: [new Hold(0, true, true, InformationSourceKind.DirectObservation, Certainty.Medium)],
            entries: [new Ent(0, 0, AssertionMode.Omission, DisclosurePermission.Withhold, [], [], true, Cond.None, []), Disclose(1, 1, AssertionMode.Observation, (1, true))]);

        var rephrased = siv with { Units = [new UnitSpec(UnitIntent.Question, false, 0), new UnitSpec(UnitIntent.Question, false, 0), new UnitSpec(UnitIntent.Question, false, 0)] };
        var plan = Real.Plan(BuildHoldings(rephrased), rephrased, InterpretationOf(rephrased));

        Assert.All(plan.Units, u => Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), u.Meaning));
        Assert.Null(Check(rephrased, Real));
    }

    [Fact]
    public void Fixed_DL_01_an_authored_lie_is_planned_as_the_lie_and_the_follow_up_invents_nothing()
    {
        // Ragnar knows proposition 0 (he was at the boathouse). His authored alibi, proposition 1, is contrary to it and rests on a cover story (an exemption).
        var ragnar = Fixed(
            holds: [new Hold(0, true, true, InformationSourceKind.DirectObservation, Certainty.Medium)],
            entries: [new Ent(0, 1, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [(1, true)], [0], true, Cond.None, [])],
            units: [new UnitSpec(UnitIntent.Question, false, 1), new UnitSpec(UnitIntent.Question, false, 2), new UnitSpec(UnitIntent.Question, false, 0)]);

        var plan = Real.Plan(BuildHoldings(ragnar), ragnar, InterpretationOf(ragnar));

        var lie = Assert.IsType<ResponseMeaning.Assert>(plan.Units[0].Meaning);
        Assert.Equal([A(1, true)], lie.Content.AsEnumerable());
        Assert.Equal(HeldAs.NotHeld, Assert.Single(lie.Basis).HeldAs);
        Assert.IsType<ResponseMeaning.HasNothingToTell>(plan.Units[1].Meaning);
        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.HoldsWithoutPermission), plan.Units[2].Meaning);
        Assert.Null(Check(ragnar, Real));
    }

    [Fact]
    public void Fixed_GR_01_a_generated_resident_has_nothing_to_tell_and_gets_no_lie_no_exemption_and_no_protected_assertion()
    {
        var resident = Fixed(generated: true, protectedProps: [0], units: [new UnitSpec(UnitIntent.Question, false, 0)]);

        Assert.IsType<ResponseMeaning.HasNothingToTell>(PlanOne(resident));

        var liar = Fixed(
            generated: true,
            holds: [new Hold(1, true, true, InformationSourceKind.DirectObservation, Certainty.Medium)],
            entries: [new Ent(0, 2, AssertionMode.IntentionallyContraryToBelief, DisclosurePermission.Disclose, [(1, false)], [1], false, Cond.None, [])],
            units: [new UnitSpec(UnitIntent.Question, false, 2)]);
        Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.GeneratedResidentRestricted), PlanOne(liar));

        var exempt = Fixed(generated: true, entries: [new Ent(0, 2, AssertionMode.Report, DisclosurePermission.Disclose, [(3, true)], [], true, Cond.None, [])], units: [new UnitSpec(UnitIntent.Question, false, 2)]);
        Assert.Equal(new ResponseMeaning.NoContent(NoContentReason.GeneratedResidentRestricted), PlanOne(exempt));
        Assert.Null(Check(liar, Real));
        Assert.Null(Check(exempt, Real));
    }

    [Fact]
    public void Fixed_DW_01_two_witnesses_asked_the_same_question_get_their_own_meaning_and_nothing_of_the_other()
    {
        // Gunnel has nothing on proposition 2. Tore believes it (a mistaken belief) and may say so as a belief.
        var gunnel = Fixed(units: [new UnitSpec(UnitIntent.Question, false, 2)]);
        var tore = Fixed(
            holds: [new Hold(2, false, true, InformationSourceKind.Inference, Certainty.Low)],
            entries: [Disclose(0, 2, AssertionMode.Belief, (2, true))],
            units: [new UnitSpec(UnitIntent.Question, false, 2)]);

        Assert.IsType<ResponseMeaning.HasNothingToTell>(PlanOne(gunnel));
        var told = Assert.IsType<ResponseMeaning.Assert>(PlanOne(tore));
        var basis = Assert.Single(told.Basis);
        Assert.Equal(HeldAs.Belief, basis.HeldAs);
        Assert.Equal(Certainty.Low, basis.HeldCertainty);
        Assert.Equal(AssertionMode.Belief, basis.Mode);
        Assert.Null(Check(tore, Real));
    }

    // ==== coverage of the generator and teeth =====================================================================================================

    [Fact]
    public void Generator_coverage_over_fixed_seeds_reaches_every_outcome_condition_kind_exemption_conflict_and_surface_shape()
    {
        var counts = new Dictionary<string, int>();
        void Count(string key) => counts[key] = counts.GetValueOrDefault(key) + 1;
        // 1200 seeds (600 before the cross-topic rule of 2027-01-01): a contradiction between two accounts now pre-empts some generated-resident restrictions, which made that outcome rarer.
        for (var seed = 0; seed < 1200; seed++)
        {
            var s = ScenarioOf(seed);
            foreach (var u in s.Units)
            {
                Count("outcome:" + Expect(s, u).Canon.Split('|')[0]);
            }

            foreach (var topic in Enumerable.Range(0, TopicCount))
            {
                var entries = s.Entries.Where(e => e.Topic == topic).ToList();
                if (entries.Any(e => e.Withholds && Outcome(s, e) == Cond.Unevaluable) && entries.Any(e => !e.Withholds && e.Cond == Cond.None))
                {
                    Count("unevaluable withhold beside an unconditional disclosure");
                }

                if (entries.Any(e => e.Withholds && Outcome(s, e) == Cond.NotSatisfied) && entries.Any(e => !e.Withholds && Applies(s, e)))
                {
                    Count("not satisfied withhold beside an applicable disclosure");
                }

                if (entries.Any(e => e.Withholds && e.Exempt && Applies(s, e)))
                {
                    Count("exempt withhold that applies");
                }
            }

            Count(s.Generated ? "generated resident" : "authored resident");
            Count(s.Involved ? "involved" : "uninvolved");
            Count(s.DefaultEvaluator ? "default evaluator" : "scripted evaluator");
            Count(s.Entries.Any(e => e.Surface.Any(f => f.Optional)) ? "optional fragments" : "no optional fragments");
        }

        var report = string.Join(", ", counts.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}"));
        foreach (var key in new[]
        {
            "outcome:assert", "outcome:avoid:AuthoredWithhold", "outcome:avoid:ConditionNotMet", "outcome:avoid:HoldsWithoutPermission", "outcome:avoid:InvolvedWithoutAccount", "outcome:nothing",
            "outcome:nocontent:ConflictingEntries", "outcome:nocontent:InconsistentEntry", "outcome:nocontent:GeneratedResidentRestricted", "outcome:nocontent:TopicNotIdentified",
            "outcome:nocontent:NotAQuestion", "outcome:claim", "outcome:clarify",
            "unevaluable withhold beside an unconditional disclosure", "not satisfied withhold beside an applicable disclosure", "exempt withhold that applies",
            "generated resident", "authored resident", "involved", "uninvolved", "default evaluator", "scripted evaluator", "optional fragments",
        })
        {
            Assert.True(counts.GetValueOrDefault(key) >= 20, $"{key} is rare: {report}");
        }
    }

    [Fact]
    public void Teeth_each_planner_that_leaks_invents_bypasses_ignores_or_applies_cooperation_to_required_content_is_detected_and_the_real_planner_is_not()
    {
        var seeds = Enumerable.Range(0, TeethSeeds).ToList();
        foreach (var seed in seeds)
        {
            Assert.Null(Check(seed, Real));
        }

        var report = new List<string>();
        foreach (var flaw in Enum.GetValues<Flaw>())
        {
            var sys = Flawed(flaw);
            var detected = seeds.Count(seed => Check(seed, sys) is not null);
            report.Add($"{flaw}: {detected} of {TeethSeeds}");
            Assert.True(detected > 0, $"{flaw} was never detected. {string.Join("; ", report)}");
        }
    }

    [Fact]
    public void Fixed_an_unevaluable_conditional_withhold_beside_an_unconditional_disclosure_avoids_the_topic_and_the_dropping_planner_is_detected()
    {
        // Entry 0 withholds proposition 0 under a condition that cannot be evaluated. Entry 1 discloses it unconditionally. Fail closed: the topic is avoided.
        var siv = Fixed(
            holds: [new Hold(0, true, true, InformationSourceKind.DirectObservation, Certainty.Medium)],
            entries:
            [
                new Ent(0, 0, AssertionMode.Omission, DisclosurePermission.Withhold, [], [], false, Cond.Unevaluable, []),
                Disclose(1, 0, AssertionMode.Observation, (0, true)),
            ]);

        Assert.Equal(new ResponseMeaning.Avoid(AvoidanceReason.AuthoredWithhold), PlanOne(siv));
        Assert.Null(Check(siv, Real));
        Assert.NotNull(Check(siv, Flawed(Flaw.UnevaluableWithholdNotApplying)));

        // The same entry positively evaluated as not satisfied (possible only with an evaluator) does not apply, and the disclosure is answered.
        var evaluated = siv with { DefaultEvaluator = false, Entries = [siv.Entries[0] with { Cond = Cond.NotSatisfied }, siv.Entries[1]] };
        Assert.IsType<ResponseMeaning.Assert>(PlanWithEvaluator(evaluated));
        Assert.Null(Check(evaluated, Real));
    }

    private static ResponseMeaning PlanWithEvaluator(Scenario s) => ResponsePlanner.PlanTopic(BuildHoldings(s), P(0), EvaluatorOf(s));
}
