using System.Text.RegularExpressions;
using CsCheck;
using StadensFall.Application.Commands;
using StadensFall.Core.Archive;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;
using static StadensFall.Application.Tests.InvestigationFixture;

namespace StadensFall.Application.Tests;

/// <summary>
/// Task 2.30, Property 38 (contradicting submitted records can only lower the outcome; requirements R31.2, R31.9, R31.11, R31.12, R31.14, R32.2) with the OD-09 decisions 8, 11, 12, 13
/// and 14. Nothing is mocked: the real <see cref="CaseEvaluator"/> evaluates real <see cref="ScenarioRules"/> and real <see cref="AcquiredRecord"/>s, and the unsubmitted-record part runs
/// through the real <see cref="GameSession"/> <see cref="SubmitCase"/> command.
/// <para>
/// <b>Method.</b> A property takes one integer seed and builds, from plain test data (<see cref="Spec"/>, <see cref="SRecord"/>), both the real <see cref="ScenarioRules"/> and the acquired
/// records. The scenario has a correct suspect and two others, evidence items with typed origins, optional capture areas, relations with all three polarities (so mixed items exist: they
/// support some propositions and contradict or qualify others), sufficient and supplementation combinations (some scoped to persons), authored notes, and one to three counter-evidence rules
/// with proposition-pattern, origin-pattern or both triggers (polarity contradicts or qualifies, optional minimum strength), <c>applies_to</c> (any suspect or a set), the targets submission,
/// combinations (sufficient and supplementation) and requirement, and the effects weaken and defeat. The expected answer comes from an <b>independent oracle</b> (<see cref="Oracle"/>) that
/// is written from contracts 3.12 and OD-09 and shares no code with <see cref="CaseEvaluator"/> or <see cref="ScenarioRules"/>.
/// </para>
/// <para>
/// Per seed and for four generated trials (suspect and selection) the checks are: the real outcome (kind, closed category and authored notes) equals the oracle; the outcome is never stronger
/// than the same submission evaluated with <see cref="ScenarioRules.WithoutCounterEvidence"/>, and that disabled outcome equals the oracle without rules (non-positive net effect, R31.14); an
/// applicable and triggered defeat never gives success; weaken affects only what it names (the real evaluator, run on a reduced rule set that has no counter-evidence and in which the named
/// combinations and the lowered strong requirements are made unattainable, gives the same kind); the supporting items of a mixed record keep their effect (with the rules disabled, stripping
/// every contradicting and qualifying relation changes nothing); qualifies alone changes nothing (stripping qualifies relations changes nothing when no rule triggers on qualifies); rules that
/// do not apply to the submitted suspect do nothing; the result is independent of the order of records, rules, items, combinations and requirements; records without authored items, duplicate
/// copies (including copies of the contradicting records) and partial captures of an already selected whole capture change nothing; and the feedback carries only authored notes whose pattern
/// the submitted items meet and never a combination, requirement or rule identifier, strength word or person name. For a fixed selection the correct and an incorrect suspect get identical
/// feedback whenever neither is successful, under the precondition that every supplementation combination and every counter-evidence rule applies to any suspect (applies_to can legitimately
/// differ otherwise).
/// </para>
/// <para>
/// Through the real session, two career states that differ only in acquired records outside the selection (among them contradicting ones) give identical answers to every submission, in
/// either order of submission, and the solution is unlocked exactly when some submission succeeded (R31.9).
/// </para>
/// <para>
/// <b>Teeth.</b> The same checks run against test-only evaluators: one that treats contradiction as support, one that stacks a weaken per copy, one that depends on the order of records, one
/// that reads unselected records, one that lets defeat still succeed and one that applies qualifies as counter-evidence automatically. Each is reported at least once while the real
/// evaluator (and a flawless test evaluator, which validates the harness) passes all seeds.
/// </para>
/// </summary>
public sealed class ContradictingRecordsPropertyTests
{
    private const int Iterations = 150;
    private const int TeethSeeds = 300;

    private static readonly EntityId[] Persons = [Person("anna"), Person("bertil"), Person("cecilia")];

    private static readonly EntityId Station = EntityId.Authored(EntityKind.Building, Authored("test:building/station"));

    private static EntityId Person(string local) => EntityId.Authored(EntityKind.Person, Authored("test:person/" + local));

    private static PropositionId Prop(int n) => new(Authored("test:prop/p" + n));

    // ==== plain test data ========================================================================================================================

    private sealed record SRel(int Prop, RelationKind Polarity, EvidenceStrength Strength);

    private sealed record SItem(string Id, string Origin, int? Area, SRel[] Rels);

    private sealed record SReq(string Id, int Prop, EvidenceStrength Min, string[] IndependentOf);

    private sealed record SCombo(string Id, SReq[] Reqs, int[]? Suspects);

    private sealed record SNote(string Id, int Prop, RelationKind Polarity, EvidenceStrength? Min);

    private sealed record SPropTrig(int Prop, RelationKind Pol, EvidenceStrength? Min);

    private sealed record SOrigTrig(string Origin, RelationKind Pol, int? Prop);

    private enum TargetKind
    {
        Submission,
        Combos,
        Requirement,
    }

    private sealed record SRule(string Id, SPropTrig? P, SOrigTrig? O, int[]? AppliesTo, TargetKind Target, string[] Combos, string? Combo, string? Req, CounterEffect Effect);

    private sealed record Spec(SItem[] Items, SCombo[] Combos, SCombo[] Supp, SNote[] Notes, SRule[] Rules);

    private sealed record SRecord(string Origin, int? Area, AcquisitionMethod Method);

    private static SRel Rel(int prop, RelationKind polarity = RelationKind.Supports, EvidenceStrength strength = EvidenceStrength.Strong) => new(prop, polarity, strength);

    private static SReq Need(string id, int prop, EvidenceStrength min = EvidenceStrength.Indication, params string[] independentOf) => new(id, prop, min, independentOf);

    private static SRecord Whole(string origin, AcquisitionMethod method = AcquisitionMethod.Copy) => new(origin, null, origin[0] == 'a' ? AcquisitionMethod.Copy : method);

    private static SRecord Partial(string origin, int area) => new(origin, area, AcquisitionMethod.Photograph);

    private static string Describe(SRecord r) => r.Origin + (r.Area is { } a ? "/p" + a : string.Empty);

    private static Spec Plain(SItem[] items, SCombo[] combos, SRule[] rules, SCombo[]? supp = null) => new(items, combos, supp ?? [], [], rules);

    private static SRule DefeatOn(string id, SPropTrig? p, SOrigTrig? o = null, int[]? applies = null) =>
        new(id, p, o, applies, TargetKind.Submission, [], null, null, CounterEffect.Defeat);

    private static SRule WeakenCombos(string id, SPropTrig? p, string[] combos, SOrigTrig? o = null, int[]? applies = null) =>
        new(id, p, o, applies, TargetKind.Combos, combos, null, null, CounterEffect.Weaken);

    private static SRule WeakenReq(string id, SPropTrig? p, string combo, string req, SOrigTrig? o = null, int[]? applies = null) =>
        new(id, p, o, applies, TargetKind.Requirement, [], combo, req, CounterEffect.Weaken);

    // ==== realising the data as the real types ===================================================================================================

    private static EntityId Src(string key) => key switch
    {
        "s0" => Letter,
        "s1" => Knife,
        "s2" => Diary,
        _ => EntityId.Authored(EntityKind.Record, Authored("test:record/" + key)),
    };

    private static ArchiveEntryId ArchiveId(string key) => ArchiveEntryId.Authored(Authored("test:archive/" + key));

    private static ItemOrigin OriginOf(string key) => key[0] == 'a' ? new ArchiveEntryOrigin(ArchiveId(key)) : new SourceOrigin(Src(key));

    private static CaptureAreaId AreaOf(int n) => n switch
    {
        1 => Page1,
        2 => Page2,
        3 => Page3,
        _ => throw new ArgumentOutOfRangeException(nameof(n)),
    };

    private static RecordId Rid(long n) => new(EntityIdentity.From(new GeneratedId(CareerId.Parse(CareerHex).Value, n)));

    private static AcquiredRecord MakeRecord(long n, SRecord r) =>
        r.Origin[0] == 'a'
            ? new AcquiredRecord(Rid(n), AcquisitionMethod.Copy, null, Station, new WorldInstant(1_000), Investigator, new RecordPayload("arkivtext"), null, ArchiveId(r.Origin))
            : new AcquiredRecord(Rid(n), r.Method, Src(r.Origin), Station, new WorldInstant(1_000), Investigator, new RecordPayload("text", r.Area is { } a ? AreaOf(a) : null));

    private static List<AcquiredRecord> MakeRecords(IEnumerable<SRecord> specs, long firstId) => [.. specs.Select((s, i) => MakeRecord(firstId + i, s))];

    private static EvidenceCombination Realise(SCombo c, Func<IEnumerable<SReq>, IEnumerable<SReq>> order) =>
        new(c.Id, order(c.Reqs).Select(q => new Requirement(q.Id, Prop(q.Prop), q.Min, q.IndependentOf)), c.Suspects?.Select(x => Persons[x]));

    private static CounterEvidenceRule Realise(SRule k)
    {
        var trigger = new CounterTrigger(
            k.P is { } p ? new PropositionPattern(Prop(p.Prop), p.Pol, p.Min) : null,
            k.O is { } o ? new OriginPattern(OriginOf(o.Origin), o.Pol, o.Prop is { } q ? Prop(q) : null) : null);
        CounterTarget target = k.Target switch
        {
            TargetKind.Submission => new SubmissionTarget(),
            TargetKind.Combos => new CombinationsTarget(k.Combos),
            _ => new RequirementTarget(k.Combo!, k.Req!),
        };
        return new CounterEvidenceRule(k.Id, trigger, k.AppliesTo?.Select(x => Persons[x]), target, k.Effect);
    }

    private static ScenarioRules Build(Spec s, Random? shuffle = null)
    {
        IEnumerable<T> Order<T>(IEnumerable<T> x) => shuffle is null ? x : [.. x.OrderBy(_ => shuffle.Next())];

        var items = Order(s.Items.Select(i => new EvidenceItem(
            new EvidenceItemId(Authored("test:item/" + i.Id)),
            OriginOf(i.Origin),
            i.Area is { } a ? AreaOf(a) : null,
            [],
            Order(i.Rels).Select(x => new EvidenceRelation(Prop(x.Prop), x.Polarity, x.Strength)))));
        var notes = Order(s.Notes.Select(n => new FeedbackNoteRule(n.Id, new PropositionPattern(Prop(n.Prop), n.Polarity, n.Min), new NoteTextRef("Anteckning " + n.Id, null))));
        return new ScenarioRules(
            Persons[0],
            items,
            [],
            Order(s.Combos.Select(c => Realise(c, Order))),
            Order(s.Supp.Select(c => Realise(c, Order))),
            Order(s.Rules.Select(Realise)),
            notes);
    }

    // ==== the independent oracle (contracts 3.12, OD-09 sections 4 to 8 and 13) ==================================================================

    private sealed record Expected(OutcomeKind Kind, FeedbackCategory Category, string[] Notes);

    private static bool Contained(SRecord r, SItem i) => r.Origin == i.Origin && (r.Area is null || i.Area == r.Area);

    private static bool AtLeast(EvidenceStrength have, EvidenceStrength min) => min == EvidenceStrength.Indication || have == EvidenceStrength.Strong;

    private static IReadOnlyList<SItem> Contain(Spec s, IReadOnlyList<SRecord> selected) => [.. s.Items.Where(i => selected.Any(r => Contained(r, i)))];

    private static bool PropMatch(SPropTrig p, SItem i) => i.Rels.Any(x => x.Prop == p.Prop && x.Polarity == p.Pol && (p.Min is not { } m || AtLeast(x.Strength, m)));

    private static bool OrigMatch(SOrigTrig o, SItem i) => i.Origin == o.Origin && i.Rels.Any(x => x.Polarity == o.Pol && (o.Prop is null || x.Prop == o.Prop));

    private static bool Triggered(SRule k, IReadOnlyList<SItem> items)
    {
        var p = k.P;
        var o = k.O;
        // Owner decision 4 of 2026-12-30: when both patterns are named, one and the same item must meet both. Unrelated items never combine to activate a trigger.
        return items.Any(i => (p is null || PropMatch(p, i)) && (o is null || OrigMatch(o, i)));
    }

    private static bool Applies(SRule k, int suspect) => k.AppliesTo is null || k.AppliesTo.Contains(suspect);

    private static List<SRule> Active(Spec s, int suspect, IReadOnlyList<SItem> items) => [.. s.Rules.Where(k => Applies(k, suspect) && Triggered(k, items))];

    private static bool Satisfiable(SCombo c, IReadOnlyList<SItem> items, HashSet<(string, string)> lowered)
    {
        var candidates = c.Reqs.Select(q =>
            lowered.Contains((c.Id, q.Id)) && q.Min == EvidenceStrength.Strong
                ? []
                : items.Where(i => i.Rels.Any(x => x.Polarity == RelationKind.Supports && x.Prop == q.Prop && AtLeast(x.Strength, q.Min))).ToArray()).ToArray();
        if (candidates.Any(x => x.Length == 0))
        {
            return false;
        }

        var index = new int[c.Reqs.Length];
        while (true)
        {
            var chosen = index.Select((n, k) => candidates[k][n]).ToArray();
            var independent = true;
            for (var a = 0; a < c.Reqs.Length && independent; a++)
            {
                foreach (var other in c.Reqs[a].IndependentOf)
                {
                    var b = Array.FindIndex(c.Reqs, q => q.Id == other);
                    independent &= chosen[a].Origin != chosen[b].Origin;
                }
            }

            if (independent)
            {
                return true;
            }

            var position = 0;
            while (position < index.Length)
            {
                index[position]++;
                if (index[position] < candidates[position].Length)
                {
                    break;
                }

                index[position] = 0;
                position++;
            }

            if (position == index.Length)
            {
                return false;
            }
        }
    }

    private static Expected Oracle(Spec s, int suspect, IReadOnlyList<SRecord> selected, bool rules = true)
    {
        var items = Contain(s, selected);
        var active = rules ? Active(s, suspect, items) : [];
        var defeated = active.Any(k => k.Effect == CounterEffect.Defeat);
        var removed = active.Where(k => k.Target == TargetKind.Combos).SelectMany(k => k.Combos).ToHashSet(StringComparer.Ordinal);
        var lowered = active.Where(k => k.Target == TargetKind.Requirement).Select(k => (k.Combo!, k.Req!)).ToHashSet();
        bool Ok(SCombo c) => !removed.Contains(c.Id) && Satisfiable(c, items, lowered);

        var kind = suspect == 0 && !defeated && s.Combos.Any(Ok) ? OutcomeKind.Successful
            : s.Supp.Any(c => (c.Suspects is null || c.Suspects.Contains(suspect)) && Ok(c)) ? OutcomeKind.SupplementationRequested
            : OutcomeKind.Rejected;
        var category = kind switch
        {
            OutcomeKind.Successful => FeedbackCategory.CaseSupported,
            OutcomeKind.SupplementationRequested => FeedbackCategory.SupportIncomplete,
            _ => FeedbackCategory.NoCaseEstablished,
        };
        var notes = s.Notes
            .Where(n => items.Any(i => i.Rels.Any(x => x.Prop == n.Prop && x.Polarity == n.Polarity && (n.Min is not { } m || AtLeast(x.Strength, m)))))
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .Select(n => "Anteckning " + n.Id)
            .ToArray();
        return new Expected(kind, category, notes);
    }

    private static bool Differs(EvaluationOutcome got, Expected want) =>
        got.Kind != want.Kind || got.Feedback.Category != want.Category || !got.Feedback.Notes.Select(n => n.Text.InlineText).SequenceEqual(want.Notes);

    // ==== derived rule sets that express the properties ==========================================================================================

    /// <summary>The same scenario without counter-evidence, in which the combinations that active rules remove and the strong requirements that they lower can no longer be met.</summary>
    private static Spec Reduce(Spec s, IReadOnlyList<SRule> active)
    {
        var removed = active.Where(k => k.Target == TargetKind.Combos).SelectMany(k => k.Combos).ToHashSet(StringComparer.Ordinal);
        var lowered = active.Where(k => k.Target == TargetKind.Requirement).Select(k => (k.Combo!, k.Req!)).ToHashSet();
        SCombo Fix(SCombo c) => removed.Contains(c.Id)
            ? c with { Reqs = [Need("r0", 9)] }
            : c with { Reqs = [.. c.Reqs.Select(q => lowered.Contains((c.Id, q.Id)) && q.Min == EvidenceStrength.Strong ? q with { Prop = 9 } : q)] };
        return s with { Combos = [.. s.Combos.Select(Fix)], Supp = [.. s.Supp.Select(Fix)], Rules = [] };
    }

    private static Spec StripRelations(Spec s, Func<SRel, bool> keep) => s with { Items = [.. s.Items.Select(i => i with { Rels = [.. i.Rels.Where(keep)] })] };

    // ==== generators =============================================================================================================================

    private static string[] KeysOf(bool session) => session ? ["s0", "s1", "s2"] : ["s0", "s1", "s2", "s3", "a0", "a1"];

    private static bool CanBePartial(string origin, bool session) => origin[0] == 's' && (!session || origin == "s2");

    private static EvidenceStrength AnyStrength(Random r) => r.Next(2) == 0 ? EvidenceStrength.Indication : EvidenceStrength.Strong;

    private static SCombo GenCombo(Random r, string id, int maxRequirements, bool scoped)
    {
        var count = 1 + r.Next(maxRequirements);
        var reqs = new SReq[count];
        for (var k = 0; k < count; k++)
        {
            var independentOf = count > 1 && r.Next(5) < 2 ? new[] { "r" + ((k + 1 + r.Next(count - 1)) % count) } : Array.Empty<string>();
            reqs[k] = new SReq("r" + k, r.Next(3), AnyStrength(r), independentOf);
        }

        int[]? suspects = null;
        if (scoped && r.Next(100) < 40)
        {
            suspects = Enumerable.Range(0, 3).Where(_ => r.Next(2) == 0).DefaultIfEmpty(1 + r.Next(2)).ToArray();
        }

        return new SCombo(id, reqs, suspects);
    }

    private static SRule GenRule(Random r, string id, SItem[] items, SCombo[] all, bool session)
    {
        var withCounter = items.Where(i => i.Rels.Any(x => x.Polarity != RelationKind.Supports)).ToArray();
        var anchor = withCounter.Length > 0 && r.Next(100) < 85 ? withCounter[r.Next(withCounter.Length)] : items[r.Next(items.Length)];
        var counterRels = anchor.Rels.Where(x => x.Polarity != RelationKind.Supports).ToArray();
        var anchorRel = counterRels.Length > 0 ? counterRels[r.Next(counterRels.Length)] : null;
        var pol = anchorRel?.Polarity ?? (r.Next(2) == 0 ? RelationKind.Contradicts : RelationKind.Qualifies);
        var prop = anchorRel is not null && r.Next(100) < 85 ? anchorRel.Prop : r.Next(3);

        SPropTrig? p = null;
        SOrigTrig? o = null;
        var shape = r.Next(100);
        if (shape < 35 || shape >= 60)
        {
            p = new SPropTrig(prop, pol, r.Next(100) < 20 ? AnyStrength(r) : null);
        }

        if (shape >= 35)
        {
            var keys = KeysOf(session);
            o = new SOrigTrig(r.Next(100) < 85 ? anchor.Origin : keys[r.Next(keys.Length)], pol, r.Next(2) == 0 ? null : prop);
        }

        if (p is null && o is null)
        {
            p = new SPropTrig(prop, pol, null);
        }

        var appliesTo = r.Next(100) < 60 ? null : Enumerable.Range(0, 3).Where(_ => r.Next(2) == 0).DefaultIfEmpty(r.Next(3)).ToArray();
        var roll = r.Next(100);
        if (roll < 25)
        {
            return DefeatOn(id, p, o, appliesTo);
        }

        if (roll < 65)
        {
            var chosen = all.Select(c => c.Id).Where(_ => r.Next(100) < 40).DefaultIfEmpty(all[r.Next(all.Length)].Id).ToArray();
            return WeakenCombos(id, p, chosen, o, appliesTo);
        }

        var combo = all[r.Next(all.Length)];
        return WeakenReq(id, p, combo.Id, combo.Reqs[r.Next(combo.Reqs.Length)].Id, o, appliesTo);
    }

    private static Spec GenSpec(Random r, bool session)
    {
        var keys = KeysOf(session);
        var items = new List<SItem>();
        var count = 4 + r.Next(4);
        for (var i = 0; i < count; i++)
        {
            var origin = keys[r.Next(keys.Length)];
            int? area = CanBePartial(origin, session) && r.Next(3) == 0 ? 1 + r.Next(2) : null;
            var rels = Enumerable.Range(0, 3).OrderBy(_ => r.Next()).Take(1 + r.Next(3))
                .Select(p => new SRel(p, r.Next(100) switch { < 60 => RelationKind.Supports, < 85 => RelationKind.Contradicts, _ => RelationKind.Qualifies }, AnyStrength(r)))
                .ToArray();
            items.Add(new SItem("i" + i, origin, area, rels));
        }

        var combos = Enumerable.Range(0, 1 + r.Next(3)).Select(n => GenCombo(r, "c" + n, 3, scoped: false)).ToArray();
        var supplementation = Enumerable.Range(0, r.Next(3)).Select(n => GenCombo(r, "x" + n, 2, scoped: true)).ToArray();
        var notes = Enumerable.Range(0, r.Next(3))
            .Select(n => new SNote("n" + n, r.Next(3), r.Next(3) == 0 ? RelationKind.Contradicts : RelationKind.Supports, r.Next(2) == 0 ? null : EvidenceStrength.Strong))
            .ToArray();
        var all = combos.Concat(supplementation).ToArray();
        var rules = Enumerable.Range(0, r.Next(5) == 0 ? 0 : 1 + r.Next(3)).Select(n => GenRule(r, "k" + n, [.. items], all, session)).ToArray();
        return new Spec([.. items], combos, supplementation, notes, rules);
    }

    private static SRecord GenRecord(Random r, Spec s, bool session)
    {
        var keys = KeysOf(session);
        var origin = keys[r.Next(keys.Length)];
        int? area = null;
        if (r.Next(5) > 0)
        {
            var item = s.Items[r.Next(s.Items.Length)];
            origin = item.Origin;
            if (item.Area is { } a && r.Next(2) == 0)
            {
                area = a;
            }
            else if (CanBePartial(origin, session) && r.Next(8) == 0)
            {
                area = 1 + r.Next(2);
            }
        }

        var method = origin[0] == 'a' ? AcquisitionMethod.Copy
            : area is not null || origin == "s1" ? AcquisitionMethod.Photograph
            : session ? (r.Next(2) == 0 ? AcquisitionMethod.Photograph : AcquisitionMethod.Copy)
            : (AcquisitionMethod)r.Next(3);
        return new SRecord(origin, area, method);
    }

    private static List<SRecord> GenPool(Random r, Spec s, bool session, int min, int max)
    {
        var pool = Enumerable.Range(0, min + r.Next(max - min + 1)).Select(_ => GenRecord(r, s, session)).ToList();
        if (r.Next(10) < 3)
        {
            pool.Add(pool[r.Next(pool.Count)]);
        }

        return pool;
    }

    private static (int Suspect, List<int> Picked) NextTrial(Random r, int poolCount)
    {
        var suspect = r.Next(100) < 60 ? 0 : 1 + r.Next(2);
        return (suspect, Enumerable.Range(0, poolCount).Where(_ => r.Next(100) < 65).ToList());
    }

    // ==== evaluation helpers =====================================================================================================================

    private delegate ICaseEvaluator Make(ScenarioRules rules, IReadOnlyList<AcquiredRecord> acquired);

    private static readonly Make Real = (_, _) => new CaseEvaluator();

    private static EvaluationOutcome Eval(ICaseEvaluator evaluator, ScenarioRules rules, int suspect, IReadOnlyList<AcquiredRecord> records) =>
        evaluator.Evaluate(new Submission([Persons[suspect]], [.. records.Select(x => x.Id)]), records, rules);

    private static string Show(EvaluationOutcome o) => $"{o.Kind}/{o.Feedback.Category}/{o.Feedback.Notes.Count} notes";

    private static EvaluationOutcome Run(Spec spec, Make make, int suspect, IReadOnlyList<SRecord> pool, IEnumerable<int> selection)
    {
        var rules = Build(spec);
        var records = MakeRecords(pool, 1);
        return Eval(make(rules, records), rules, suspect, [.. selection.Select(i => records[i])]);
    }

    private static string? Expect(string what, EvaluationOutcome got, OutcomeKind want) => got.Kind == want ? null : $"{what}: {got.Kind} instead of {want}";

    // ==== the general check ======================================================================================================================

    private static string? CheckSeed(int seed, Make make)
    {
        var r = new Random(seed);
        var trials = new Random(seed ^ 0x77);
        var spec = GenSpec(r, session: false);
        var rules = Build(spec);
        var pool = GenPool(r, spec, session: false, 3, 9);
        var records = MakeRecords(pool, 1);
        var evaluator = make(rules, records);
        var plainSpec = spec with { Rules = [] };
        var plainRules = Build(plainSpec);
        var plainEvaluator = make(plainRules, records);
        var anySuspect = spec with { Supp = [.. spec.Supp.Select(c => c with { Suspects = null })], Rules = [.. spec.Rules.Select(k => k with { AppliesTo = null })] };
        var anyRules = Build(anySuspect);
        var anyEvaluator = make(anyRules, records);
        var forbidden = spec.Combos.Concat(spec.Supp).SelectMany(c => c.Reqs.Select(q => q.Id).Append(c.Id))
            .Concat(spec.Rules.Select(k => k.Id)).Concat(["Strong", "Indication", "Weaken", "Defeat", "anna", "bertil", "cecilia"]).Distinct().ToList();

        for (var trial = 0; trial < 4; trial++)
        {
            var (suspect, picked) = NextTrial(trials, pool.Count);
            var selected = picked.Select(i => records[i]).ToList();
            var selectedSpecs = picked.Select(i => pool[i]).ToList();
            string Where(string what) => $"trial {trial}, suspect {suspect}, selection [{string.Join(", ", selectedSpecs.Select(Describe))}]: {what}";

            var got = Eval(evaluator, rules, suspect, selected);
            var want = Oracle(spec, suspect, selectedSpecs);
            if (Differs(got, want))
            {
                return Where($"the real answer {Show(got)} differs from the oracle {want.Kind}/{want.Category}/{want.Notes.Length} notes");
            }

            if (suspect != 0 && got.Kind == OutcomeKind.Successful)
            {
                return Where("an incorrect suspect was successful");
            }

            var items = Contain(spec, selectedSpecs);
            var active = Active(spec, suspect, items);

            // non-positive net effect: counter-evidence never raises the outcome (R31.14)
            var without = Eval(plainEvaluator, plainRules, suspect, selected);
            if (got.Kind > without.Kind)
            {
                return Where($"counter-evidence raised the outcome from {without.Kind} to {got.Kind}");
            }

            if (Differs(without, Oracle(spec, suspect, selectedSpecs, rules: false)))
            {
                return Where($"with the rules disabled the answer {Show(without)} differs from the oracle");
            }

            // an applicable defeat never gives success
            if (active.Any(k => k.Effect == CounterEffect.Defeat) && got.Kind == OutcomeKind.Successful)
            {
                return Where("an applicable defeat rule was triggered and the submission was successful");
            }

            // weaken affects only what it names: the same answer as the reduced rule set without counter-evidence
            var reduced = Reduce(spec, active);
            var reducedRules = Build(reduced);
            var reducedKind = Eval(make(reducedRules, records), reducedRules, suspect, selected).Kind;
            var defeatActive = active.Any(k => k.Effect == CounterEffect.Defeat);
            if ((!defeatActive || reducedKind != OutcomeKind.Successful) && got.Kind != reducedKind)
            {
                return Where($"the answer {got.Kind} differs from {reducedKind}, which the same scenario gives when only what the active rules name is made unattainable");
            }

            // the supporting items of a mixed record keep their supporting effect: contradicting and qualifying relations alone change nothing without rules
            var strippedRules = Build(StripRelations(plainSpec, x => x.Polarity == RelationKind.Supports));
            if (Eval(make(strippedRules, records), strippedRules, suspect, selected).Kind != without.Kind)
            {
                return Where("contradicting or qualifying relations changed the outcome although no rule uses them");
            }

            // qualifies alone changes nothing when no rule triggers on it
            var contradictOnly = spec with { Rules = [.. spec.Rules.Where(k => k.P?.Pol != RelationKind.Qualifies && k.O?.Pol != RelationKind.Qualifies)] };
            var withQ = Build(contradictOnly);
            var noQ = Build(StripRelations(contradictOnly, x => x.Polarity != RelationKind.Qualifies));
            if (!Eval(make(withQ, records), withQ, suspect, selected).Equals(Eval(make(noQ, records), noQ, suspect, selected)))
            {
                return Where("a qualifies relation changed the outcome although no rule triggers on qualifies");
            }

            // rules that do not apply to the submitted suspect do nothing
            var applicable = Build(spec with { Rules = [.. spec.Rules.Where(k => Applies(k, suspect))] });
            if (!Eval(make(applicable, records), applicable, suspect, selected).Equals(got))
            {
                return Where("a rule that does not apply to the submitted suspect changed the outcome");
            }

            // order independence: records, and rules, items, combinations and requirements
            if (!Eval(evaluator, rules, suspect, [.. selected.OrderBy(_ => r.Next())]).Equals(got))
            {
                return Where("the outcome depends on the order of the selected records");
            }

            var reordered = Build(spec, new Random(r.Next()));
            if (!Eval(make(reordered, records), reordered, suspect, selected).Equals(got))
            {
                return Where("the outcome depends on the order of rules, items, combinations or requirements");
            }

            // records without any authored item, duplicate copies (also of the contradicting records) and partial captures of a selected whole capture change nothing
            var noise = MakeRecords(Enumerable.Range(0, 1 + r.Next(8)).Select(_ => Whole(r.Next(2) == 0 ? "s9" : "a9", AcquisitionMethod.Photograph)), 1_000);
            if (!Eval(evaluator, rules, suspect, [.. selected, .. noise]).Equals(got))
            {
                return Where($"{noise.Count} records without any authored item changed the outcome");
            }

            var duplicates = new List<SRecord>();
            foreach (var s in selectedSpecs)
            {
                var other = s.Origin[0] == 'a' || s.Area is not null ? s.Method : (AcquisitionMethod)(((int)s.Method + 1) % 3);
                duplicates.Add(s with { Method = other });
                duplicates.Add(s);
                if (s.Area is null && CanBePartial(s.Origin, session: false))
                {
                    duplicates.AddRange(Enumerable.Range(1, 3).Select(a => Partial(s.Origin, a)));
                }
            }

            if (!Eval(evaluator, rules, suspect, [.. selected, .. MakeRecords(duplicates, 2_000)]).Equals(got))
            {
                return Where("duplicate copies of the selected records changed the outcome");
            }

            // feedback (R31.11, R32.2): only authored notes met by the submitted items, and no internal identifier, strength or person
            var text = string.Join(" ", got.Feedback.Notes.Select(n => n.Text.InlineText));
            var leak = forbidden.FirstOrDefault(token => Regex.IsMatch(text, $@"\b{Regex.Escape(token)}\b", RegexOptions.IgnoreCase));
            if (leak is not null)
            {
                return Where($"the feedback text '{text}' contains the internal term '{leak}'");
            }

            // no correctness oracle: every supplementation combination and rule applies to any suspect, so the feedback is identical unless the correct suspect is successful
            var outcomes = Enumerable.Range(0, 3).Select(s => Eval(anyEvaluator, anyRules, s, selected)).ToArray();
            for (var s = 0; s < 3; s++)
            {
                if (Differs(outcomes[s], Oracle(anySuspect, s, selectedSpecs)))
                {
                    return Where($"with every combination and rule applying to any suspect, suspect {s} gave {Show(outcomes[s])}, which differs from the oracle");
                }
            }

            if (outcomes[1].Kind == OutcomeKind.Successful || outcomes[2].Kind == OutcomeKind.Successful)
            {
                return Where("an incorrect suspect was successful");
            }

            if (!outcomes[1].Equals(outcomes[2]) || (outcomes[0].Kind != OutcomeKind.Successful && !outcomes[0].Equals(outcomes[1])))
            {
                return Where($"the player-facing answer separates the correct and an incorrect suspect ({Show(outcomes[0])} against {Show(outcomes[1])})");
            }
        }

        return null;
    }

    // ==== dedicated scenario: copies never multiply the effect ====================================================================================

    /// <summary>
    /// Two sufficient combinations c0 and c1 and two distinct contradicting items. Any number of copies of one contradicting record leaves the other combination available, and a
    /// second, distinct contradicting item (another origin) may trigger a different authored rule, exactly as authored.
    /// </summary>
    private static string? Stacking(Random r, Make make)
    {
        var spec = Plain(
            [
                new SItem("a", "s0", null, [Rel(0)]),
                new SItem("b", "s1", null, [Rel(1)]),
                new SItem("x", "s2", null, [Rel(2, RelationKind.Contradicts)]),
                new SItem("y", "s3", null, [Rel(3, RelationKind.Contradicts)]),
            ],
            [new SCombo("c0", [Need("r0", 0, EvidenceStrength.Strong)], null), new SCombo("c1", [Need("r0", 1, EvidenceStrength.Strong)], null)],
            [
                WeakenCombos("k0", new SPropTrig(2, RelationKind.Contradicts, null), ["c0"]),
                WeakenCombos("k1", null, ["c1"], new SOrigTrig("s3", RelationKind.Contradicts, null)),
            ]);
        var n = 1 + r.Next(8);
        var m = 1 + r.Next(8);
        var pool = new List<SRecord> { Whole("s0", AcquisitionMethod.Photograph), Whole("s1", AcquisitionMethod.Photograph) };
        pool.AddRange(Enumerable.Range(0, n).Select(_ => Whole("s2", (AcquisitionMethod)r.Next(3))));
        var xs = Enumerable.Range(2, n).ToList();
        pool.AddRange(Enumerable.Range(0, m).Select(_ => Whole("s3", (AcquisitionMethod)r.Next(3))));
        var ys = Enumerable.Range(2 + n, m).ToList();

        return Expect("no contradicting record", Run(spec, make, 0, pool, [0, 1]), OutcomeKind.Successful)
            ?? Expect($"{n} copies of the contradicting record x weaken only c0", Run(spec, make, 0, pool, [0, 1, .. xs]), OutcomeKind.Successful)
            ?? Expect($"{n} copies of x without the support for c1", Run(spec, make, 0, pool, [0, .. xs]), OutcomeKind.Rejected)
            ?? Expect($"{m} copies of the contradicting record y weaken only c1", Run(spec, make, 0, pool, [0, 1, .. ys]), OutcomeKind.Successful)
            ?? Expect($"{n} copies of x and {m} copies of the distinct item y weaken both combinations", Run(spec, make, 0, pool, [0, 1, .. xs, .. ys]), OutcomeKind.Rejected)
            ?? Expect("an unselected contradicting record", Run(spec, make, 0, pool, [0, 1]), OutcomeKind.Successful);
    }

    private static string? CheckDedicated(int seed, Make make) => Stacking(new Random(seed ^ 0x1111), make);

    // ==== unsubmitted records through the real session ===========================================================================================

    private delegate ICaseEvaluator SessionMake(InvestigationFixture fixture);

    private sealed class SessionRig
    {
        private long _command = 10_000;

        public SessionRig(ScenarioRules rules, SessionMake make)
        {
            Fixture = new InvestigationFixture();
            Store = new SolutionStore(new Solution(Authored("test:mystery/m"), "Anna gjorde det."));
            Session = new GameSession(
                Token,
                Fixture.Clock,
                Fixture.State,
                Fixture.Statements,
                new SequentialGeneratedIdSource(CareerId.Parse(CareerHex).Value, 500),
                Fixture.Diagnostics,
                caseEvaluation: new CaseEvaluationAccess(make(Fixture), rules, Store));
        }

        public InvestigationFixture Fixture { get; }

        public SolutionStore Store { get; }

        public GameSession Session { get; }

        public RecordId Acquire(SRecord record)
        {
            var source = Src(record.Origin);
            var result = record.Area is { } a ? Fixture.AcquireArea(source, AreaOf(a)) : Fixture.Acquire(source, record.Method);
            if (!result.IsAccepted)
            {
                throw new InvalidOperationException($"The acquisition of {Describe(record)} was {result.Status}.");
            }

            return Assert.IsType<DomainEvent.RecordAcquired>(Assert.Single(result.Events)).Record;
        }

        public CommandResult Submit(int suspect, IEnumerable<RecordId> records) =>
            Session.Execute(new SubmitCase(new CommandId(++_command), Token, new Submission([Persons[suspect]], [.. records])));
    }

    private static string? CheckSession(int seed, SessionMake make)
    {
        var r = new Random(seed ^ 0x2929);
        var spec = GenSpec(r, session: true);
        var rules = Build(spec);
        var selectedSpecs = GenPool(r, spec, session: true, 2, 6);
        var extras = GenPool(r, spec, session: true, 1, 4);
        foreach (var item in spec.Items.Where(i => i.Rels.Any(x => x.Polarity == RelationKind.Contradicts)))
        {
            if (r.Next(100) < 70)
            {
                extras.Add(new SRecord(item.Origin, item.Area, item.Area is not null || item.Origin == "s1" ? AcquisitionMethod.Photograph : AcquisitionMethod.Copy));
            }
        }

        var a = new SessionRig(rules, make);
        var b = new SessionRig(rules, make);
        var idsA = selectedSpecs.Select(a.Acquire).ToList();
        var idsB = selectedSpecs.Select(b.Acquire).ToList();

        // career B differs from career A only by acquired records (also contradicting ones) that no submission selects
        foreach (var extra in extras)
        {
            b.Acquire(extra);
        }

        var trials = Enumerable.Range(0, 4).Select(_ => NextTrial(r, selectedSpecs.Count)).ToList();
        var resultsA = trials.Select(t => a.Submit(t.Suspect, t.Picked.Select(i => idsA[i]))).ToList();
        var resultsB = new CommandResult[trials.Count];
        for (var i = trials.Count - 1; i >= 0; i--)
        {
            resultsB[i] = b.Submit(trials[i].Suspect, trials[i].Picked.Select(k => idsB[k]));
        }

        var anySuccess = false;
        for (var i = 0; i < trials.Count; i++)
        {
            var (suspect, picked) = trials[i];
            string Where(string what) => $"submission {i}, suspect {suspect}, selection [{string.Join(", ", picked.Select(k => Describe(selectedSpecs[k])))}] with {extras.Count} unselected records: {what}";
            var want = Oracle(spec, suspect, picked.Select(k => selectedSpecs[k]).ToList());
            anySuccess |= want.Kind == OutcomeKind.Successful;
            if (!resultsA[i].IsAccepted || !resultsB[i].IsAccepted)
            {
                return Where("a valid submission was not accepted");
            }

            var meaningA = Assert.IsType<CommandOutput.CaseFeedback>(resultsA[i].Output).Meaning;
            var meaningB = Assert.IsType<CommandOutput.CaseFeedback>(resultsB[i].Output).Meaning;
            if (!meaningA.Equals(meaningB))
            {
                return Where("acquired but unselected records changed the answer");
            }

            if (meaningA.Category != want.Category || !meaningA.Notes.Select(n => n.Text.InlineText).SequenceEqual(want.Notes))
            {
                return Where($"the session answer {meaningA.Category} differs from the oracle {want.Category}");
            }
        }

        if ((a.Session.ViewSolution() is not null) != anySuccess || (b.Session.ViewSolution() is not null) != anySuccess)
        {
            return $"the solution was {(anySuccess ? "not unlocked" : "unlocked")} although {(anySuccess ? "a submission succeeded" : "no submission succeeded")}";
        }

        return null;
    }

    // ==== test-only evaluators (teeth) ===========================================================================================================

    private enum Flaw
    {
        None,
        ContradictsAsSupport,
        StackedWeaken,
        FirstRecordOnly,
        ReadsUnselected,
        DefeatStillSucceeds,
        QualifiesAutomatic,
        SplitTrigger,
    }

    /// <summary>
    /// A test-only evaluator that follows the rules of contracts 3.12 but may have one flaw: <see cref="Flaw.ContradictsAsSupport"/> counts a contradiction as support,
    /// <see cref="Flaw.StackedWeaken"/> lets every further copy of a triggering item weaken more than the rule names, <see cref="Flaw.FirstRecordOnly"/> checks the triggers on the
    /// first submitted record only, <see cref="Flaw.ReadsUnselected"/> evaluates every acquired record, <see cref="Flaw.DefeatStillSucceeds"/> ignores a defeat and
    /// <see cref="Flaw.QualifiesAutomatic"/> lets a qualifies relation remove the sufficient combinations, <see cref="Flaw.SplitTrigger"/> lets two different items activate a trigger
    /// that names both a proposition pattern and an origin pattern (Owner decision 4: one item must meet both). <see cref="Flaw.None"/> has no flaw and validates the harness.
    /// </summary>
    private sealed class FlawedEvaluator(Flaw flaw, Func<IReadOnlyList<AcquiredRecord>> acquired) : ICaseEvaluator
    {
        private static bool MatchProp(PropositionPattern p, EvidenceItem i) =>
            i.Relations.Any(x => x.Proposition.Equals(p.Proposition) && x.Polarity == p.Polarity && (p.MinStrength is not { } m || x.Strength >= m));

        private static bool MatchOrigin(OriginPattern o, EvidenceItem i) =>
            i.Origin.Equals(o.Origin) && i.Relations.Any(x => x.Polarity == o.Polarity && (o.Proposition is null || x.Proposition.Equals(o.Proposition)));

        public EvaluationOutcome Evaluate(Submission submission, IReadOnlyList<AcquiredRecord> submittedRecords, ScenarioRules rules)
        {
            var records = flaw == Flaw.ReadsUnselected ? acquired() : submittedRecords;
            var occurrences = records.SelectMany(rec => rules.Items.Where(i => rules.Contains(rec, i)).Select(i => (Record: rec.Id, Item: i))).ToList();
            var items = occurrences.Select(o => o.Item).DistinctBy(i => i.Id).ToList();
            var triggering = flaw == Flaw.FirstRecordOnly
                ? occurrences.Where(o => records.Count > 0 && o.Record.Equals(records[0].Id)).ToList()
                : occurrences;
            var triggerItems = triggering.Select(o => o.Item).DistinctBy(i => i.Id).ToList();
            var suspect = submission.SuspectIds[0];

            var removed = new HashSet<string>(StringComparer.Ordinal);
            var lowered = new HashSet<(string, string)>();
            var defeated = false;
            foreach (var rule in rules.CounterEvidence)
            {
                var tp = rule.Trigger.Proposition;
                var to = rule.Trigger.Origin;
                if ((rule.AppliesTo is not null && !rule.AppliesTo.Contains(suspect))
                    || !(flaw == Flaw.SplitTrigger
                        ? (tp is null || triggerItems.Any(i => MatchProp(tp, i))) && (to is null || triggerItems.Any(i => MatchOrigin(to, i)))
                        : triggerItems.Any(i => (tp is null || MatchProp(tp, i)) && (to is null || MatchOrigin(to, i)))))
                {
                    continue;
                }

                var copies = triggering.Count(o => (tp is not null && MatchProp(tp, o.Item)) || (to is not null && MatchOrigin(to, o.Item)));
                switch (rule.Target)
                {
                    case SubmissionTarget:
                        defeated |= flaw != Flaw.DefeatStillSucceeds;
                        break;
                    case CombinationsTarget c:
                        removed.UnionWith(c.Combinations);
                        if (flaw == Flaw.StackedWeaken && copies > 1)
                        {
                            removed.UnionWith(rules.Combinations.Select(x => x.Id));
                        }

                        break;
                    case RequirementTarget q:
                        lowered.Add((q.Combination, q.Requirement));
                        break;
                }
            }

            var sufficientRemoved = flaw == Flaw.QualifiesAutomatic && items.Any(i => i.Relations.Any(x => x.Polarity == RelationKind.Qualifies));

            bool SupportsAt(EvidenceItem item, PropositionId proposition, EvidenceStrength min) =>
                item.Relations.Any(x => (x.Polarity == RelationKind.Supports || (flaw == Flaw.ContradictsAsSupport && x.Polarity == RelationKind.Contradicts))
                    && x.Proposition.Equals(proposition) && x.Strength >= min);

            bool Satisfied(EvidenceCombination combination)
            {
                if (removed.Contains(combination.Id))
                {
                    return false;
                }

                var reqs = combination.Requires;
                var candidates = reqs.Select(q =>
                    lowered.Contains((combination.Id, q.Id)) && q.MinStrength == EvidenceStrength.Strong
                        ? []
                        : items.Where(i => SupportsAt(i, q.Proposition, q.MinStrength)).ToList()).ToArray();
                var chosen = new EvidenceItem[reqs.Length];

                bool Search(int k)
                {
                    if (k == reqs.Length)
                    {
                        return true;
                    }

                    foreach (var item in candidates[k])
                    {
                        chosen[k] = item;
                        var consistent = true;
                        for (var a = 0; a <= k && consistent; a++)
                        {
                            foreach (var name in reqs[a].IndependentOf)
                            {
                                var b = reqs.ToList().FindIndex(q => q.Id == name);
                                if ((a == k || b == k) && a <= k && b <= k)
                                {
                                    consistent &= rules.AreIndependent(chosen[a], chosen[b]);
                                }
                            }
                        }

                        if (consistent && Search(k + 1))
                        {
                            return true;
                        }
                    }

                    return false;
                }

                return Search(0);
            }

            var kind = suspect.Equals(rules.Suspect) && !defeated && !sufficientRemoved && rules.Combinations.Any(Satisfied) ? OutcomeKind.Successful
                : rules.Supplementation.Any(c => (c.Suspects is null || c.Suspects.Contains(suspect)) && Satisfied(c)) ? OutcomeKind.SupplementationRequested
                : OutcomeKind.Rejected;
            var category = kind switch
            {
                OutcomeKind.Successful => FeedbackCategory.CaseSupported,
                OutcomeKind.SupplementationRequested => FeedbackCategory.SupportIncomplete,
                _ => FeedbackCategory.NoCaseEstablished,
            };
            var notes = rules.FeedbackNotes
                .Where(n => items.Any(i => MatchProp(n.When, i)))
                .Select(n => new FeedbackNoteText(n.Text))
                .ToList();
            return new EvaluationOutcome(kind, new FeedbackMeaning(category, notes));
        }
    }

    private static Make Flawed(Flaw flaw) => (_, acquired) => new FlawedEvaluator(flaw, () => acquired);

    private static SessionMake FlawedInSession(Flaw flaw) => fixture => new FlawedEvaluator(flaw, () => [.. fixture.State.Records]);

    // ==== the tests ==============================================================================================================================

    /// <summary>Feature: stadens-fall, Property 38. **Validates: Requirements R31.2, R31.9, R31.11, R31.12, R31.14, R32.2**</summary>
    [Fact]
    public void Property_38_the_outcome_equals_the_oracle_is_never_stronger_with_counter_evidence_and_ignores_order_duplicates_and_inapplicable_rules()
    {
        Gen.Int.Sample(seed => CheckSeed(seed, Real) is null, iter: Iterations, print: seed => $"seed {seed} => {CheckSeed(seed, Real)}");
    }

    /// <summary>Feature: stadens-fall, Property 38. **Validates: Requirements R31.11, R31.12, R31.14**</summary>
    [Fact]
    public void Property_38_copies_of_one_contradicting_record_never_multiply_the_effect_and_a_distinct_contradicting_item_triggers_its_own_rule()
    {
        Gen.Int.Sample(seed => CheckDedicated(seed, Real) is null, iter: Iterations, print: seed => $"seed {seed} => {CheckDedicated(seed, Real)}");
    }

    /// <summary>Feature: stadens-fall, Property 38. **Validates: Requirements R31.9, R31.12**</summary>
    [Fact]
    public void Property_38_acquired_but_unsubmitted_contradicting_records_change_nothing_through_the_real_session()
    {
        Gen.Int.Sample(seed => CheckSession(seed, _ => new CaseEvaluator()) is null, iter: Iterations, print: seed => $"seed {seed} => {CheckSession(seed, _ => new CaseEvaluator())}");
    }

    // ==== fixed examples =========================================================================================================================

    private static readonly SPropTrig ContradictsP1 = new(1, RelationKind.Contradicts, null);

    private static SCombo Sufficient(string id, int prop, EvidenceStrength min = EvidenceStrength.Strong) => new(id, [Need("r0", prop, min)], null);

    [Fact]
    public void Fixed_a_defeat_rule_prevents_success_only_when_its_contradicting_record_is_submitted()
    {
        var spec = Plain(
            [new SItem("i0", "s0", null, [Rel(0)]), new SItem("i1", "s1", null, [Rel(1, RelationKind.Contradicts)])],
            [Sufficient("c0", 0)],
            [DefeatOn("k0", ContradictsP1)],
            [new SCombo("x0", [Need("r0", 0)], null)]);
        var pool = new List<SRecord> { Whole("s0", AcquisitionMethod.Photograph), Whole("s1", AcquisitionMethod.Photograph) };

        Assert.Equal(OutcomeKind.Successful, Run(spec, Real, 0, pool, [0]).Kind);
        Assert.Equal(OutcomeKind.SupplementationRequested, Run(spec, Real, 0, pool, [0, 1]).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(spec, Real, 0, pool, [1]).Kind);
        Assert.Equal(OutcomeKind.Successful, Run(spec, Real, 0, pool, [0]).Kind);
    }

    [Fact]
    public void Fixed_a_weaken_rule_removes_only_the_named_combination_and_other_sufficient_alternatives_remain()
    {
        var spec = Plain(
            [new SItem("i0", "s0", null, [Rel(0)]), new SItem("i1", "s1", null, [Rel(1)]), new SItem("i2", "s2", null, [Rel(2, RelationKind.Contradicts)])],
            [Sufficient("c0", 0), Sufficient("c1", 1)],
            [WeakenCombos("k0", new SPropTrig(2, RelationKind.Contradicts, null), ["c0"])]);
        var pool = new List<SRecord> { Whole("s0", AcquisitionMethod.Photograph), Whole("s1", AcquisitionMethod.Photograph), Whole("s2", AcquisitionMethod.Photograph) };

        Assert.Equal(OutcomeKind.Successful, Run(spec, Real, 0, pool, [0, 1, 2]).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(spec, Real, 0, pool, [0, 2]).Kind);
        Assert.Equal(OutcomeKind.Successful, Run(spec, Real, 0, pool, [0]).Kind);
    }

    [Fact]
    public void Fixed_a_mixed_item_supports_one_proposition_and_contradicts_another_and_keeps_its_supporting_effect()
    {
        var mixed = new SItem("i0", "s0", null, [Rel(0), Rel(1, RelationKind.Contradicts)]);
        var pool = new List<SRecord> { Whole("s0", AcquisitionMethod.Photograph) };
        var onIndication = Plain([mixed], [Sufficient("c0", 0, EvidenceStrength.Indication)], [WeakenReq("k0", ContradictsP1, "c0", "r0")]);
        var onStrong = Plain([mixed], [Sufficient("c0", 0)], [WeakenReq("k0", ContradictsP1, "c0", "r0")]);
        var defeat = Plain([mixed], [Sufficient("c0", 0)], [DefeatOn("k0", ContradictsP1)]);
        var untouched = Plain([mixed], [Sufficient("c0", 0)], []);

        Assert.Equal(OutcomeKind.Successful, Run(onIndication, Real, 0, pool, [0]).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(onStrong, Real, 0, pool, [0]).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(defeat, Real, 0, pool, [0]).Kind);
        Assert.Equal(OutcomeKind.Successful, Run(untouched, Real, 0, pool, [0]).Kind);
    }

    [Fact]
    public void Fixed_a_qualifies_relation_changes_nothing_unless_a_rule_explicitly_triggers_on_it()
    {
        var items = new[] { new SItem("i0", "s0", null, [Rel(0)]), new SItem("i1", "s1", null, [Rel(1, RelationKind.Qualifies)]) };
        var pool = new List<SRecord> { Whole("s0", AcquisitionMethod.Photograph), Whole("s1", AcquisitionMethod.Photograph) };
        var onContradiction = Plain(items, [Sufficient("c0", 0)], [DefeatOn("k0", ContradictsP1)]);
        var onQualification = Plain(items, [Sufficient("c0", 0)], [DefeatOn("k0", new SPropTrig(1, RelationKind.Qualifies, null))]);
        var none = Plain(items, [Sufficient("c0", 0)], []);

        Assert.Equal(OutcomeKind.Successful, Run(none, Real, 0, pool, [0, 1]).Kind);
        Assert.Equal(OutcomeKind.Successful, Run(onContradiction, Real, 0, pool, [0, 1]).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(onQualification, Real, 0, pool, [0, 1]).Kind);
    }

    [Fact]
    public void Fixed_a_rule_for_another_suspect_does_nothing_and_a_triggered_rule_for_this_suspect_applies()
    {
        var items = new[] { new SItem("i0", "s0", null, [Rel(0)]), new SItem("i1", "s1", null, [Rel(1, RelationKind.Contradicts)]) };
        var pool = new List<SRecord> { Whole("s0", AcquisitionMethod.Photograph), Whole("s1", AcquisitionMethod.Photograph) };
        var other = Plain(items, [Sufficient("c0", 0)], [DefeatOn("k0", ContradictsP1, null, [1, 2])]);
        var same = Plain(items, [Sufficient("c0", 0)], [DefeatOn("k0", ContradictsP1, null, [0])]);

        Assert.Equal(OutcomeKind.Successful, Run(other, Real, 0, pool, [0, 1]).Kind);
        Assert.Equal(OutcomeKind.Rejected, Run(same, Real, 0, pool, [0, 1]).Kind);
    }

    [Fact]
    public void Fixed_feedback_names_only_authored_notes_that_the_submitted_items_meet_and_no_internal_term()
    {
        var spec = Plain(
            [new SItem("i0", "s0", null, [Rel(0)]), new SItem("i1", "s1", null, [Rel(1, RelationKind.Contradicts)])],
            [Sufficient("c0", 0)],
            [DefeatOn("k0", ContradictsP1)]) with
        {
            Notes = [new SNote("n0", 1, RelationKind.Contradicts, null), new SNote("n1", 2, RelationKind.Supports, null)],
        };
        var pool = new List<SRecord> { Whole("s0", AcquisitionMethod.Photograph), Whole("s1", AcquisitionMethod.Photograph) };

        var withBoth = Run(spec, Real, 0, pool, [0, 1]);
        Assert.Equal(["Anteckning n0"], withBoth.Feedback.Notes.Select(n => n.Text.InlineText));
        Assert.Equal(FeedbackCategory.NoCaseEstablished, withBoth.Feedback.Category);
        Assert.Empty(Run(spec, Real, 0, pool, [0]).Feedback.Notes);
        Assert.Equal(Run(spec, Real, 1, pool, [0, 1]).Feedback, withBoth.Feedback);
    }

    // ==== generator coverage over fixed seeds ====================================================================================================
    // Kept deliberately (Owner decision 8, 2026-12-30): this is a cheap, deterministic gate on the generator itself (it evaluates only the in-test oracle, no session and no
    // real evaluator), and the coverage it asserts is a property of a generator that is fully determined by the seed, so it cannot flake.

    [Fact]
    public void Generator_coverage_over_fixed_seeds_reaches_biting_defeat_weaken_requirement_lowering_mixed_items_qualifies_and_inapplicable_rules()
    {
        int defeatBites = 0, weakenBites = 0, requirementBites = 0, lowered = 0, loweredToSupplementation = 0, mixed = 0, qualifiesFired = 0, inapplicable = 0, unsubmittedContradiction = 0, noEffect = 0, triggerKinds = 0, splitTriggers = 0;
        for (var seed = 0; seed < 300; seed++)
        {
            var r = new Random(seed);
            var trials = new Random(seed ^ 0x77);
            var spec = GenSpec(r, session: false);
            var pool = GenPool(r, spec, session: false, 3, 9);
            triggerKinds += spec.Rules.Any(k => k.P is not null && k.O is not null) && spec.Rules.Any(k => k.P is null) && spec.Rules.Any(k => k.O is null) ? 1 : 0;
            for (var trial = 0; trial < 4; trial++)
            {
                var (suspect, picked) = NextTrial(trials, pool.Count);
                var selected = picked.Select(i => pool[i]).ToList();
                var items = Contain(spec, selected);
                var active = Active(spec, suspect, items);
                var without = Oracle(spec, suspect, selected, rules: false).Kind;
                var with = Oracle(spec, suspect, selected).Kind;
                defeatBites += active.Any(k => k.Effect == CounterEffect.Defeat) && without == OutcomeKind.Successful ? 1 : 0;
                weakenBites += active.All(k => k.Effect == CounterEffect.Weaken) && active.Any(k => k.Target == TargetKind.Combos) && with < without ? 1 : 0;
                requirementBites += active.Count > 0 && active.All(k => k.Target == TargetKind.Requirement) && with < without ? 1 : 0;
                lowered += with < without ? 1 : 0;
                loweredToSupplementation += with == OutcomeKind.SupplementationRequested && without == OutcomeKind.Successful ? 1 : 0;
                noEffect += active.Count > 0 && with == without ? 1 : 0;
                mixed += items.Any(i => i.Rels.Any(x => x.Polarity == RelationKind.Supports) && i.Rels.Any(x => x.Polarity != RelationKind.Supports)) ? 1 : 0;
                qualifiesFired += active.Any(k => k.P?.Pol == RelationKind.Qualifies || k.O?.Pol == RelationKind.Qualifies) ? 1 : 0;
                inapplicable += spec.Rules.Any(k => !Applies(k, suspect) && Triggered(k, items)) ? 1 : 0;
                unsubmittedContradiction += Contain(spec, pool.Where(p => !selected.Contains(p)).ToList()).Except(items).Any(i => i.Rels.Any(x => x.Polarity == RelationKind.Contradicts)) ? 1 : 0;
                splitTriggers += spec.Rules.Any(k => k.P is { } p && k.O is { } o && items.Any(i => PropMatch(p, i)) && items.Any(i => OrigMatch(o, i)) && !Triggered(k, items)) ? 1 : 0;
            }
        }

        var report = $"defeat bites {defeatBites}, weaken combinations bite {weakenBites}, requirement lowering bites {requirementBites}, lowered {lowered}, successful lowered to supplementation {loweredToSupplementation}, "
            + $"mixed {mixed}, qualifies fired {qualifiesFired}, inapplicable but triggered {inapplicable}, unsubmitted contradicting {unsubmittedContradiction}, active without effect {noEffect}, all trigger shapes {triggerKinds}, split triggers (patterns met by different items, not triggered) {splitTriggers}";
        Assert.True(defeatBites >= 30 && weakenBites >= 20 && requirementBites >= 10 && lowered >= 100, report);
        Assert.True(loweredToSupplementation >= 10 && mixed >= 200 && qualifiesFired >= 30 && inapplicable >= 30 && unsubmittedContradiction >= 100 && noEffect >= 30 && triggerKinds >= 20 && splitTriggers >= 5, report);
    }

    // ==== teeth ==================================================================================================================================

    [Fact]
    public void Teeth_the_checks_report_each_flaw_and_accept_the_real_evaluator_and_a_flawless_test_evaluator()
    {
        var seeds = Enumerable.Range(0, TeethSeeds).ToList();
        var report = new List<string>();

        foreach (var seed in seeds)
        {
            Assert.Null(CheckSeed(seed, Real));
            Assert.Null(CheckDedicated(seed, Real));
            Assert.Null(CheckSession(seed, _ => new CaseEvaluator()));
            Assert.Null(CheckSeed(seed, Flawed(Flaw.None)));
            Assert.Null(CheckDedicated(seed, Flawed(Flaw.None)));
        }

        foreach (var flaw in Enum.GetValues<Flaw>().Where(f => f != Flaw.None))
        {
            var general = seeds.Count(s => CheckSeed(s, Flawed(flaw)) is not null);
            var dedicated = seeds.Count(s => CheckDedicated(s, Flawed(flaw)) is not null);
            report.Add($"{flaw}: general {general}, dedicated {dedicated} of {TeethSeeds}");
            Assert.True(general + dedicated > 0, $"No check reported {flaw}. {string.Join("; ", report)}");
        }

        var session = seeds.Count(s => CheckSession(s, FlawedInSession(Flaw.ReadsUnselected)) is not null);
        report.Add($"ReadsUnselected through the session: {session} of {TeethSeeds}");
        Assert.True(session > 0, "The session check never reported an evaluator that reads unselected records. " + string.Join("; ", report));
        Assert.True(seeds.Count(s => CheckDedicated(s, Flawed(Flaw.StackedWeaken)) is not null) > 0, "The dedicated scenario never reported stacking. " + string.Join("; ", report));
    }
}
