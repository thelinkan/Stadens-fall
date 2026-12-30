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
/// Task 2.29, Property 11 (evaluation is qualitative, selection-only and not count-based; requirements R31.1, R31.3, R31.4, R31.5, R31.9, R31.10, R39.4) with the OD-09 same-source
/// invariant and decisions 1 to 7 and 14. The property is restricted to selections with no applicable counter-evidence relation (Property 38 is task 2.30), so the generated rules
/// hold no counter-evidence rule. Nothing is mocked: the real <see cref="CaseEvaluator"/> evaluates real <see cref="ScenarioRules"/> and real <see cref="AcquiredRecord"/>s, and the
/// selection-only part runs through the real <see cref="GameSession"/> <see cref="SubmitCase"/> command.
/// <para>
/// <b>Method.</b> A property takes one integer seed and builds, from plain test data (<see cref="Spec"/>, <see cref="SRecord"/>), both the real <see cref="ScenarioRules"/> and the
/// acquired records. The scenario has a correct suspect and two others, evidence items with typed origins (four sources, two archive entries), optional capture areas, derivation
/// (<c>derived_from</c>) and origin dependency chains, strong and indication relations (and a few contradicting or qualifying relations that no rule uses), sufficient combinations
/// with minimum strength and <c>independent_of</c>, supplementation combinations (unscoped or scoped to persons) and authored notes. The records are whole and partial captures of
/// sources, archive copies and duplicates of both. The expected answer comes from an <b>independent oracle</b> (<see cref="Oracle"/>) written from contracts 3.12 and OD-09 sections
/// 4 to 7: a brute-force search over every assignment of the distinct contained items to the requirements, with root origins computed on the plain data, never from
/// <see cref="CaseEvaluator"/> or <see cref="ScenarioRules"/>.
/// </para>
/// <para>
/// Per seed and for four generated trials (suspect and selection) the real answer must equal the oracle (kind, closed category and authored notes), and it must be unchanged by
/// the order of the selected records and of the rules, by any number of records that contain no authored item, by duplicates (another record with the same origin and area, another
/// acquisition method, partial captures of a whole capture that is already selected), and by a resubmission of another selection on the same evaluator. An incorrect suspect is never
/// successful. With every supplementation combination unscoped, the feedback for a correct and an incorrect suspect is identical whenever neither is successful, so the output is no
/// correctness oracle. Dedicated scenarios per seed check the cases that the OD-09 decisions name: many indications never become strong, a partial capture never supplies items
/// outside its area, distinct items of one source complete a combination but never corroborate each other, and a derivation, a dependency or a dependency chain (an archive summary
/// of an interview) is never independent confirmation, while the same pair without a declaration is.
/// </para>
/// <para>
/// Selection-only: through the real session, two career states that differ only in acquired records outside the selection give identical results for every submission, in either
/// order of submission, and the solution is unlocked in both exactly when some submission was successful.
/// </para>
/// <para>
/// <b>Teeth.</b> The same checks run against test-only evaluators that count copies as independent records, let items of one root corroborate, upgrade several indications to strong,
/// or read the acquired records outside the selection. Each is reported at least once by the general check, by the dedicated scenarios, and (for the last) by the session check, while
/// the real evaluator passes all of them. Generator coverage is checked over fixed seeds, so it never depends on a random seed.
/// </para>
/// </summary>
public sealed class QualitativeEvaluationPropertyTests
{
    private const int Iterations = 150;
    private const int TeethSeeds = 300;

    private static readonly EntityId[] Persons = [Person("anna"), Person("bertil"), Person("cecilia")];

    private static readonly EntityId Station = EntityId.Authored(EntityKind.Building, Authored("test:building/station"));

    private static EntityId Person(string local) => EntityId.Authored(EntityKind.Person, Authored("test:person/" + local));

    private static PropositionId Prop(int n) => new(Authored("test:prop/p" + n));

    // ==== plain test data ========================================================================================================================

    private sealed record SRel(int Prop, RelationKind Polarity, EvidenceStrength Strength);

    private sealed record SItem(string Id, string Origin, int? Area, string[] DerivedFrom, SRel[] Rels);

    private sealed record SReq(string Id, int Prop, EvidenceStrength Min, string[] IndependentOf);

    private sealed record SCombo(string Id, SReq[] Reqs, int[]? Suspects);

    private sealed record SNote(string Id, int Prop, RelationKind Polarity, EvidenceStrength? Min);

    private sealed record Spec(SItem[] Items, Dictionary<string, string> Dependencies, SCombo[] Combos, SCombo[] Supplementation, SNote[] Notes);

    private sealed record SRecord(string Origin, int? Area, AcquisitionMethod Method);

    private static SRel Supports(int prop, EvidenceStrength strength = EvidenceStrength.Strong) => new(prop, RelationKind.Supports, strength);

    private static SReq Need(string id, int prop, EvidenceStrength min = EvidenceStrength.Indication, params string[] independentOf) => new(id, prop, min, independentOf);

    private static SRecord Whole(string origin, AcquisitionMethod method = AcquisitionMethod.Copy) => new(origin, null, origin[0] == 'a' ? AcquisitionMethod.Copy : method);

    private static SRecord Partial(string origin, int area) => new(origin, area, AcquisitionMethod.Photograph);

    private static string Describe(SRecord r) => r.Origin + (r.Area is { } a ? "/p" + a : string.Empty);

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

    private static ScenarioRules Build(Spec s, Random? shuffle = null)
    {
        IEnumerable<T> Order<T>(IEnumerable<T> x) => shuffle is null ? x : [.. x.OrderBy(_ => shuffle.Next())];

        var items = Order(s.Items.Select(i => new EvidenceItem(
            new EvidenceItemId(Authored("test:item/" + i.Id)),
            OriginOf(i.Origin),
            i.Area is { } a ? AreaOf(a) : null,
            i.DerivedFrom.Select(d => new EvidenceItemId(Authored("test:item/" + d))),
            i.Rels.Select(x => new EvidenceRelation(Prop(x.Prop), x.Polarity, x.Strength)))));
        var dependencies = Order(s.Dependencies.Select(d => new OriginDependency(OriginOf(d.Key), OriginOf(d.Value))));
        var notes = Order(s.Notes.Select(n => new FeedbackNoteRule(n.Id, new PropositionPattern(Prop(n.Prop), n.Polarity, n.Min), new NoteTextRef("Anteckning " + n.Id, null))));
        return new ScenarioRules(
            Persons[0],
            items,
            dependencies,
            Order(s.Combos.Select(c => Realise(c, Order))),
            Order(s.Supplementation.Select(c => Realise(c, Order))),
            [],
            notes);
    }

    private static Spec Unscoped(Spec s) => s with { Supplementation = [.. s.Supplementation.Select(c => c with { Suspects = null })] };

    // ==== the independent oracle (contracts 3.12, OD-09 sections 4 to 7) =========================================================================

    private sealed record Expected(OutcomeKind Kind, FeedbackCategory Category, string[] Notes);

    /// <summary>What an acquisition captured (decision 7): a whole capture contains every item of its origin, a partial capture only the items of its area, and an item without an area is in a whole capture only.</summary>
    private static bool Contained(SRecord r, SItem i) => r.Origin == i.Origin && (r.Area is null || i.Area == r.Area);

    private static bool AtLeast(EvidenceStrength have, EvidenceStrength min) => min == EvidenceStrength.Indication || have == EvidenceStrength.Strong;

    /// <summary>
    /// Root origins (decision 5, Owner decision 3 of 2026-12-30): the end of the declared dependency chain of the item's own origin, together with the roots of everything the item is
    /// derived from, transitively through both mechanisms. Two items corroborate only when these sets do not overlap.
    /// </summary>
    private static HashSet<string> Roots(Spec s, SItem item)
    {
        var origin = item.Origin;
        while (s.Dependencies.TryGetValue(origin, out var next))
        {
            origin = next;
        }

        var roots = new HashSet<string> { origin };
        foreach (var d in item.DerivedFrom)
        {
            roots.UnionWith(Roots(s, s.Items.Single(x => x.Id == d)));
        }

        return roots;
    }

    private static bool Supports(SItem i, SReq q) => i.Rels.Any(x => x.Polarity == RelationKind.Supports && x.Prop == q.Prop && AtLeast(x.Strength, q.Min));

    /// <summary>True when some assignment of the distinct items to the requirements meets every requirement and every <c>independent_of</c> pair (brute force over the product).</summary>
    private static bool Satisfiable(Spec s, SCombo c, IReadOnlyList<SItem> items)
    {
        var candidates = c.Reqs.Select(q => items.Where(i => Supports(i, q)).ToArray()).ToArray();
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
                    independent &= !Roots(s, chosen[a]).Overlaps(Roots(s, chosen[b]));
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

    private static Expected Oracle(Spec s, int suspect, IReadOnlyList<SRecord> selected)
    {
        var items = s.Items.Where(i => selected.Any(r => Contained(r, i))).ToList();
        var kind = suspect == 0 && s.Combos.Any(c => Satisfiable(s, c, items)) ? OutcomeKind.Successful
            : s.Supplementation.Any(c => (c.Suspects is null || c.Suspects.Contains(suspect)) && Satisfiable(s, c, items)) ? OutcomeKind.SupplementationRequested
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

    // ==== generators =============================================================================================================================

    private static string[] KeysOf(bool session) => session ? ["s0", "s1", "s2"] : ["s0", "s1", "s2", "s3", "a0", "a1"];

    private static bool CanBePartial(string origin, bool session) => origin[0] == 's' && (!session || origin == "s2");

    private static SCombo GenCombo(Random r, string id, int maxRequirements, bool scoped)
    {
        var count = 1 + r.Next(maxRequirements);
        var reqs = new SReq[count];
        for (var k = 0; k < count; k++)
        {
            var independentOf = count > 1 && r.Next(5) < 2 ? new[] { "r" + ((k + 1 + r.Next(count - 1)) % count) } : Array.Empty<string>();
            reqs[k] = new SReq("r" + k, r.Next(3), r.Next(2) == 0 ? EvidenceStrength.Indication : EvidenceStrength.Strong, independentOf);
        }

        int[]? suspects = null;
        if (scoped && r.Next(100) < 40)
        {
            suspects = Enumerable.Range(0, 3).Where(_ => r.Next(2) == 0).DefaultIfEmpty(1 + r.Next(2)).ToArray();
        }

        return new SCombo(id, reqs, suspects);
    }

    private static Spec GenSpec(Random r, bool session)
    {
        var keys = KeysOf(session);
        var order = keys.OrderBy(_ => r.Next()).ToArray();
        var dependencies = new Dictionary<string, string>();
        for (var i = 1; i < order.Length; i++)
        {
            if (r.Next(4) == 0)
            {
                dependencies[order[i]] = order[r.Next(i)];
            }
        }

        var items = new List<SItem>();
        var count = 3 + r.Next(5);
        for (var i = 0; i < count; i++)
        {
            var origin = keys[r.Next(keys.Length)];
            int? area = CanBePartial(origin, session) && r.Next(3) == 0 ? 1 + r.Next(2) : null;
            var derived = new List<string>();
            if (i > 0 && r.Next(5) == 0)
            {
                derived.Add(items[r.Next(i)].Id);
                if (i > 1 && r.Next(4) == 0)
                {
                    derived.Add(items[r.Next(i)].Id);
                }
            }

            var rels = Enumerable.Range(0, 3).OrderBy(_ => r.Next()).Take(1 + r.Next(2))
                .Select(p => new SRel(
                    p,
                    r.Next(100) switch { < 75 => RelationKind.Supports, < 90 => RelationKind.Contradicts, _ => RelationKind.Qualifies },
                    r.Next(2) == 0 ? EvidenceStrength.Indication : EvidenceStrength.Strong))
                .ToArray();
            items.Add(new SItem("i" + i, origin, area, [.. derived.Distinct()], rels));
        }

        var combos = Enumerable.Range(0, 1 + r.Next(3)).Select(n => GenCombo(r, "c" + n, 3, scoped: false)).ToArray();
        var supplementation = Enumerable.Range(0, r.Next(3)).Select(n => GenCombo(r, "x" + n, 2, scoped: true)).ToArray();
        var notes = Enumerable.Range(0, r.Next(3))
            .Select(n => new SNote("n" + n, r.Next(3), r.Next(3) == 0 ? RelationKind.Contradicts : RelationKind.Supports, r.Next(2) == 0 ? null : EvidenceStrength.Strong))
            .ToArray();
        return new Spec([.. items], dependencies, combos, supplementation, notes);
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
        var suspect = r.Next(100) < 55 ? 0 : 1 + r.Next(2);
        return (suspect, Enumerable.Range(0, poolCount).Where(_ => r.Next(100) < 65).ToList());
    }

    // ==== evaluation helpers =====================================================================================================================

    private delegate ICaseEvaluator Make(ScenarioRules rules, IReadOnlyList<AcquiredRecord> acquired);

    private static readonly Make Real = (_, _) => new CaseEvaluator();

    private static EvaluationOutcome Eval(ICaseEvaluator evaluator, ScenarioRules rules, int suspect, IReadOnlyList<AcquiredRecord> records) =>
        evaluator.Evaluate(new Submission([Persons[suspect]], [.. records.Select(x => x.Id)]), records, rules);

    private static string Show(EvaluationOutcome o) => $"{o.Kind}/{o.Feedback.Category}/{o.Feedback.Notes.Count} notes";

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
        var unscoped = Unscoped(spec);
        var unscopedRules = Build(unscoped);
        var unscopedEvaluator = make(unscopedRules, records);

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

            // the order of the selected records and of the rules and requirements does not matter
            var shuffled = Eval(evaluator, rules, suspect, [.. selected.OrderBy(_ => r.Next())]);
            if (!shuffled.Equals(got))
            {
                return Where("the outcome depends on the order of the selected records");
            }

            var reordered = Build(spec, new Random(r.Next()));
            if (!Eval(make(reordered, records), reordered, suspect, selected).Equals(got))
            {
                return Where("the outcome depends on the order of the rules");
            }

            // records that contain no authored item never change anything, however many there are
            var noise = MakeRecords(Enumerable.Range(0, 1 + r.Next(8)).Select(_ => Whole(r.Next(2) == 0 ? "s9" : "a9", AcquisitionMethod.Photograph)), 1_000);
            if (!Eval(evaluator, rules, suspect, [.. selected, .. noise]).Equals(got))
            {
                return Where($"{noise.Count} records without any authored item changed the outcome");
            }

            // duplicates: the same origin and area again (another method), and partial captures of a whole capture that is already selected
            var duplicates = new List<SRecord>();
            foreach (var s in selectedSpecs)
            {
                duplicates.Add(s with { Method = s.Origin[0] == 'a' || s.Area is not null ? s.Method : (AcquisitionMethod)(((int)s.Method + 1) % 3) });
                if (s.Area is null && CanBePartial(s.Origin, session: false))
                {
                    duplicates.AddRange(Enumerable.Range(1, 3).Select(a => Partial(s.Origin, a)));
                }
            }

            if (!Eval(evaluator, rules, suspect, [.. selected, .. MakeRecords(duplicates, 2_000)]).Equals(got))
            {
                return Where("duplicate copies and partial captures that a selected whole capture already contains changed the outcome");
            }

            // each resubmission is evaluated on its own selection (R31.10), including one that adds a record to the earlier selection
            var other = NextTrial(trials, pool.Count).Picked;
            var otherOutcome = Eval(evaluator, rules, suspect, other.Select(i => records[i]).ToList());
            var otherWant = Oracle(spec, suspect, other.Select(i => pool[i]).ToList());
            if (Differs(otherOutcome, otherWant))
            {
                return Where($"a resubmission of [{string.Join(", ", other.Select(i => Describe(pool[i])))}] gave {Show(otherOutcome)} but the oracle says {otherWant.Kind}");
            }

            var extra = r.Next(pool.Count);
            var added = Eval(evaluator, rules, suspect, [.. selected, .. (picked.Contains(extra) ? [] : new[] { records[extra] })]);
            var addedWant = Oracle(spec, suspect, [.. selectedSpecs, .. (picked.Contains(extra) ? [] : new[] { pool[extra] })]);
            if (Differs(added, addedWant) || (got.Kind != OutcomeKind.Successful && added.Kind == OutcomeKind.Successful && addedWant.Kind != OutcomeKind.Successful))
            {
                return Where($"adding {Describe(pool[extra])} gave {Show(added)} but the oracle says {addedWant.Kind}");
            }

            if (!Eval(evaluator, rules, suspect, selected).Equals(got))
            {
                return Where("the first selection gave another answer after other submissions on the same evaluator");
            }

            // no correctness oracle: with every supplementation combination unscoped, the feedback for the correct and for an incorrect suspect is identical unless one is successful
            var outcomes = Enumerable.Range(0, 3).Select(s => Eval(unscopedEvaluator, unscopedRules, s, selected)).ToArray();
            for (var s = 0; s < 3; s++)
            {
                if (Differs(outcomes[s], Oracle(unscoped, s, selectedSpecs)))
                {
                    return Where($"with unscoped supplementation, suspect {s} gave {Show(outcomes[s])}, which differs from the oracle");
                }
            }

            if (outcomes[1].Kind == OutcomeKind.Successful || outcomes[2].Kind == OutcomeKind.Successful)
            {
                return Where("an incorrect suspect was successful with unscoped supplementation");
            }

            if (!outcomes[1].Equals(outcomes[2]) || (outcomes[0].Kind != OutcomeKind.Successful && !outcomes[0].Equals(outcomes[1])))
            {
                return Where($"the player-facing answer separates the correct and an incorrect suspect ({Show(outcomes[0])} against {Show(outcomes[1])})");
            }
        }

        return null;
    }

    // ==== dedicated scenarios (the cases that OD-09 names) =======================================================================================

    private static OutcomeKind Run(Spec spec, Make make, int suspect, IReadOnlyList<SRecord> pool, IEnumerable<int> selection)
    {
        var rules = Build(spec);
        var records = MakeRecords(pool, 1);
        return Eval(make(rules, records), rules, suspect, [.. selection.Select(i => records[i])]).Kind;
    }

    private static Spec Plain(SItem[] items, SCombo[] combos, Dictionary<string, string>? dependencies = null) => new(items, dependencies ?? [], combos, [], []);

    private static string? Expect(string what, OutcomeKind got, OutcomeKind want) => got == want ? null : $"{what}: {got} instead of {want}";

    /// <summary>Several indications never become strong support through their number, with any number of duplicates, and only the selection counts.</summary>
    private static string? Indications(Random r, Make make)
    {
        var n = 2 + r.Next(7);
        var weak = Enumerable.Range(0, n).Select(i => new SItem("w" + i, "s" + i, null, [], [Supports(0, EvidenceStrength.Indication)])).ToArray();
        var strong = new SItem("strong", "s8", null, [], [Supports(0)]);
        var pool = Enumerable.Range(0, n).Select(i => Whole("s" + i, AcquisitionMethod.Photograph)).ToList();
        pool.AddRange(Enumerable.Range(0, r.Next(6)).Select(_ => pool[r.Next(n)]));
        var weakSelection = Enumerable.Range(0, pool.Count).ToList();
        pool.Add(Whole("s8", AcquisitionMethod.Photograph));
        var strongRule = Plain([.. weak, strong], [new SCombo("c0", [Need("r0", 0, EvidenceStrength.Strong)], null)]);
        var indicationRule = Plain([.. weak, strong], [new SCombo("c0", [Need("r0", 0)], null)]);

        return Expect($"{n} indications and {pool.Count - n - 1} duplicates against a strong requirement", Run(strongRule, make, 0, pool, weakSelection), OutcomeKind.Rejected)
            ?? Expect("the strong record in the selection", Run(strongRule, make, 0, pool, Enumerable.Range(0, pool.Count)), OutcomeKind.Successful)
            ?? Expect("the strong record acquired and not selected", Run(strongRule, make, 0, pool, weakSelection), OutcomeKind.Rejected)
            ?? Expect("an incorrect suspect with a strong record", Run(strongRule, make, 1, pool, Enumerable.Range(0, pool.Count)), OutcomeKind.Rejected)
            ?? Expect("one indication against an indication requirement", Run(indicationRule, make, 0, pool, [0]), OutcomeKind.Successful)
            ?? Expect("all indications against an indication requirement", Run(indicationRule, make, 0, pool, weakSelection), OutcomeKind.Successful);
    }

    /// <summary>A partial capture never supplies items outside its area (decision 7).</summary>
    private static string? PartialCapture(Random r, Make make)
    {
        var areas = 2 + r.Next(2);
        var target = 1 + r.Next(areas);
        var items = Enumerable.Range(1, areas).Select(j => new SItem("p" + j, "s0", j, [], [Supports(j - 1)])).ToArray();
        var spec = Plain(items, [new SCombo("c0", [Need("r0", target - 1, EvidenceStrength.Strong)], null)]);
        var pool = Enumerable.Range(1, areas).Select(j => Partial("s0", j)).Append(Whole("s0")).ToList();
        for (var j = 1; j <= areas; j++)
        {
            var failure = Expect($"a partial capture of area {j} for a requirement of area {target}", Run(spec, make, 0, pool, [j - 1]), j == target ? OutcomeKind.Successful : OutcomeKind.Rejected);
            if (failure is not null)
            {
                return failure;
            }
        }

        return Expect("every partial capture except the right one", Run(spec, make, 0, pool, Enumerable.Range(1, areas).Where(j => j != target).Select(j => j - 1)), OutcomeKind.Rejected)
            ?? Expect("a whole capture", Run(spec, make, 0, pool, [areas]), OutcomeKind.Successful);
    }

    /// <summary>Distinct items of one source complete a combination but never corroborate each other, and copies never corroborate (decisions 4, 5 and 14).</summary>
    private static string? SameSource(Random r, Make make)
    {
        var m = 1 + r.Next(3);
        SItem[] own = m == 1
            ? [new SItem("x0", "s0", null, [], [Supports(0, EvidenceStrength.Indication)])]
            : [.. Enumerable.Range(1, m).Select(j => new SItem("x" + j, "s0", j, [], [Supports(0, EvidenceStrength.Indication)]))];
        var other = new SItem("y", "s5", null, [], [Supports(0, EvidenceStrength.Indication)]);
        SReq[] corroborated = r.Next(2) == 0
            ? [Need("r0", 0), Need("r1", 0, EvidenceStrength.Indication, "r0")]
            : [Need("r0", 0, EvidenceStrength.Indication, "r1"), Need("r1", 0)];
        var spec = Plain([.. own, other], [new SCombo("c0", corroborated, null)]);

        var pool = new List<SRecord> { Whole("s0") };
        pool.AddRange(Enumerable.Range(0, 1 + r.Next(5)).Select(_ => Whole("s0", (AcquisitionMethod)r.Next(3))));
        if (m > 1)
        {
            pool.AddRange(Enumerable.Range(1, m).Select(j => Partial("s0", j)));
        }

        var ownSelection = Enumerable.Range(0, pool.Count).ToList();
        pool.Add(Whole("s5"));
        var withOther = Enumerable.Range(0, pool.Count).ToList();

        // distinct items of one source complete a combination that asks for different propositions without corroboration
        var distinct = Plain(
            [new SItem("d0", "s0", 1, [], [Supports(0)]), new SItem("d1", "s0", 2, [], [Supports(1)])],
            [new SCombo("c0", [Need("r0", 0, EvidenceStrength.Strong), Need("r1", 1, EvidenceStrength.Strong)], null)]);

        return Expect($"{ownSelection.Count} records of one source ({m} distinct items) against independent_of", Run(spec, make, 0, pool, ownSelection), OutcomeKind.Rejected)
            ?? Expect("the same source and an independent source", Run(spec, make, 0, pool, withOther), OutcomeKind.Successful)
            ?? Expect("two distinct items of one source for two propositions", Run(distinct, make, 0, [Whole("s0")], [0]), OutcomeKind.Successful)
            ?? Expect("only one of the two areas of one source", Run(distinct, make, 0, [Partial("s0", 1), Partial("s0", 2)], [0]), OutcomeKind.Rejected)
            ?? Expect("both areas as partial captures", Run(distinct, make, 0, [Partial("s0", 1), Partial("s0", 2)], [0, 1]), OutcomeKind.Successful);
    }

    /// <summary>Derivation, dependency (an archive summary of an interview) and dependency chains are never independent confirmation. The same pair without a declaration is.</summary>
    private static string? Dependence(Random r, Make make)
    {
        var variant = r.Next(4);
        var depth = 2 + r.Next(3);
        var yOrigin = variant switch
        {
            1 => r.Next(2) == 0 ? "a0" : "s1",
            2 => "s" + (depth + 1),
            _ => r.Next(2) == 0 ? "a0" : "s1",
        };
        var x = new SItem("x", "s0", null, [], [Supports(0, EvidenceStrength.Indication)]);
        var y = new SItem("y", yOrigin, null, variant == 0 ? ["x"] : [], [Supports(0, EvidenceStrength.Indication)]);
        var dependencies = new Dictionary<string, string>();
        if (variant == 1)
        {
            dependencies[yOrigin] = "s0";
        }
        else if (variant == 2)
        {
            dependencies["s" + (depth + 1)] = "s" + depth;
            for (var k = depth; k >= 2; k--)
            {
                dependencies["s" + k] = "s" + (k - 1);
            }

            dependencies["s1"] = "s0";
        }

        var spec = Plain([x, y], [new SCombo("c0", [Need("r0", 0), Need("r1", 0, EvidenceStrength.Indication, "r0")], null)], dependencies);
        var pool = new List<SRecord> { Whole("s0", AcquisitionMethod.Photograph), Whole(yOrigin, AcquisitionMethod.Photograph) };
        pool.AddRange(Enumerable.Range(0, r.Next(4)).Select(_ => pool[r.Next(2)]));
        return Expect($"variant {variant} (0 derived, 1 dependency, 2 chain of {depth}, 3 undeclared)", Run(spec, make, 0, pool, Enumerable.Range(0, pool.Count)), variant == 3 ? OutcomeKind.Successful : OutcomeKind.Rejected);
    }

    private static string? CheckDedicated(int seed, Make make)
    {
        var r = new Random(seed ^ 0x1111);
        return Indications(r, make) ?? PartialCapture(r, make) ?? SameSource(r, make) ?? Dependence(r, make);
    }

    // ==== selection-only through the real session ================================================================================================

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
        var extras = GenPool(r, spec, session: true, 1, 5);
        var a = new SessionRig(rules, make);
        var b = new SessionRig(rules, make);
        var idsA = selectedSpecs.Select(a.Acquire).ToList();
        var idsB = selectedSpecs.Select(b.Acquire).ToList();

        // career B differs from career A only by acquired records that no submission selects
        foreach (var extra in extras)
        {
            b.Acquire(extra);
        }

        var trials = Enumerable.Range(0, 4).Select(_ => NextTrial(r, selectedSpecs.Count)).ToList();
        var resultsA = trials.Select(t => a.Submit(t.Suspect, t.Picked.Select(i => idsA[i]))).ToList();

        // career B submits in the opposite order: each submission is evaluated on its own selection
        var resultsB = new CommandResult[trials.Count];
        for (var i = trials.Count - 1; i >= 0; i--)
        {
            resultsB[i] = b.Submit(trials[i].Suspect, trials[i].Picked.Select(k => idsB[k]));
        }

        var anySuccess = false;
        for (var i = 0; i < trials.Count; i++)
        {
            var (suspect, picked) = trials[i];
            string Where(string what) => $"submission {i}, suspect {suspect}, selection [{string.Join(", ", picked.Select(k => Describe(selectedSpecs[k])))}] with {extras.Count} extra records: {what}";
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
                return Where("acquired records outside the selection changed the answer");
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

    // ==== test-only broken evaluators (teeth) ====================================================================================================

    private enum Flaw
    {
        CountsRecords,
        SameRootCorroborates,
        IndicationsUpgrade,
        ReadsUnselected,
    }

    /// <summary>
    /// A deliberately wrong evaluator: it follows the sufficiency rules but has one flaw. <see cref="Flaw.CountsRecords"/> treats every record that contains an item as another
    /// independent source, <see cref="Flaw.SameRootCorroborates"/> lets different items of one root origin corroborate, <see cref="Flaw.IndicationsUpgrade"/> accepts two
    /// indications for a strong requirement, <see cref="Flaw.ReadsUnselected"/> evaluates every acquired record instead of the selection.
    /// </summary>
    private sealed class FlawedEvaluator(Flaw flaw, Func<IReadOnlyList<AcquiredRecord>> acquired) : ICaseEvaluator
    {
        private readonly record struct Occurrence(RecordId Record, EvidenceItem Item);

        public EvaluationOutcome Evaluate(Submission submission, IReadOnlyList<AcquiredRecord> submittedRecords, ScenarioRules rules)
        {
            var records = flaw == Flaw.ReadsUnselected ? acquired() : submittedRecords;
            var occurrences = records.SelectMany(rec => rules.Items.Where(i => rules.Contains(rec, i)).Select(i => new Occurrence(rec.Id, i))).ToList();
            if (flaw != Flaw.CountsRecords)
            {
                occurrences = [.. occurrences.DistinctBy(o => o.Item.Id)];
            }

            bool SupportsAt(EvidenceItem item, PropositionId proposition, EvidenceStrength min) =>
                item.Relations.Any(x => x.Polarity == RelationKind.Supports && x.Proposition.Equals(proposition) && x.Strength >= min);

            List<Occurrence> Candidates(Requirement q)
            {
                var any = occurrences.Where(o => SupportsAt(o.Item, q.Proposition, EvidenceStrength.Indication)).ToList();
                if (flaw == Flaw.IndicationsUpgrade && q.MinStrength == EvidenceStrength.Strong && any.Select(o => o.Item.Id).Distinct().Count() >= 2)
                {
                    return any;
                }

                return [.. occurrences.Where(o => SupportsAt(o.Item, q.Proposition, q.MinStrength))];
            }

            bool Independent(Occurrence a, Occurrence b) => flaw switch
            {
                Flaw.CountsRecords => !a.Record.Equals(b.Record),
                Flaw.SameRootCorroborates => !a.Item.Id.Equals(b.Item.Id),
                _ => rules.AreIndependent(a.Item, b.Item),
            };

            bool Satisfied(EvidenceCombination combination)
            {
                var reqs = combination.Requires;
                var candidates = reqs.Select(Candidates).ToArray();
                var chosen = new Occurrence[reqs.Length];

                bool Search(int k)
                {
                    if (k == reqs.Length)
                    {
                        return true;
                    }

                    foreach (var o in candidates[k])
                    {
                        chosen[k] = o;
                        var consistent = true;
                        for (var a = 0; a <= k && consistent; a++)
                        {
                            foreach (var name in reqs[a].IndependentOf)
                            {
                                var b = reqs.ToList().FindIndex(q => q.Id == name);
                                if ((a == k || b == k) && a <= k && b <= k)
                                {
                                    consistent &= Independent(chosen[a], chosen[b]);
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

            var suspect = submission.SuspectIds[0];
            var kind = suspect.Equals(rules.Suspect) && rules.Combinations.Any(Satisfied) ? OutcomeKind.Successful
                : rules.Supplementation.Any(c => (c.Suspects is null || c.Suspects.Contains(suspect)) && Satisfied(c)) ? OutcomeKind.SupplementationRequested
                : OutcomeKind.Rejected;
            var category = kind switch
            {
                OutcomeKind.Successful => FeedbackCategory.CaseSupported,
                OutcomeKind.SupplementationRequested => FeedbackCategory.SupportIncomplete,
                _ => FeedbackCategory.NoCaseEstablished,
            };
            var notes = rules.FeedbackNotes
                .Where(n => occurrences.Any(o => o.Item.Relations.Any(x => x.Proposition.Equals(n.When.Proposition) && x.Polarity == n.When.Polarity && (n.When.MinStrength is not { } m || x.Strength >= m))))
                .Select(n => new FeedbackNoteText(n.Text))
                .ToList();
            return new EvaluationOutcome(kind, new FeedbackMeaning(category, notes));
        }
    }

    private static Make Flawed(Flaw flaw) => (_, acquired) => new FlawedEvaluator(flaw, () => acquired);

    private static SessionMake FlawedInSession(Flaw flaw) => fixture => new FlawedEvaluator(flaw, () => [.. fixture.State.Records]);

    // ==== the tests ==============================================================================================================================

    /// <summary>Feature: stadens-fall, Property 11. **Validates: Requirements R31.1, R31.3, R31.4, R31.5, R31.9, R31.10, R39.4**</summary>
    [Fact]
    public void Property_11_the_outcome_equals_the_independent_oracle_and_ignores_order_duplicates_noise_and_the_number_of_records()
    {
        Gen.Int.Sample(seed => CheckSeed(seed, Real) is null, iter: Iterations, print: seed => $"seed {seed} => {CheckSeed(seed, Real)}");
    }

    /// <summary>Feature: stadens-fall, Property 11. **Validates: Requirements R31.3, R31.4, R31.5, R31.9, R31.10**</summary>
    [Fact]
    public void Property_11_indications_never_become_strong_partial_captures_stay_partial_and_same_root_items_never_corroborate()
    {
        Gen.Int.Sample(seed => CheckDedicated(seed, Real) is null, iter: Iterations, print: seed => $"seed {seed} => {CheckDedicated(seed, Real)}");
    }

    /// <summary>Feature: stadens-fall, Property 11. **Validates: Requirements R31.1, R31.3, R31.9, R31.10, R32.3**</summary>
    [Fact]
    public void Property_11_acquired_records_outside_the_selection_never_change_a_submission_through_the_real_session()
    {
        Gen.Int.Sample(seed => CheckSession(seed, _ => new CaseEvaluator()) is null, iter: Iterations, print: seed => $"seed {seed} => {CheckSession(seed, _ => new CaseEvaluator())}");
    }

    // ==== fixed examples =========================================================================================================================

    [Fact]
    public void Fixed_eight_indications_with_six_duplicate_copies_never_satisfy_a_strong_requirement_and_one_strong_record_does()
    {
        var weak = Enumerable.Range(0, 8).Select(i => new SItem("w" + i, "s" + i, null, [], [Supports(0, EvidenceStrength.Indication)])).ToArray();
        var strong = new SItem("strong", "s8", null, [], [Supports(0)]);
        var spec = Plain([.. weak, strong], [new SCombo("c0", [Need("r0", 0, EvidenceStrength.Strong)], null)]);
        var pool = Enumerable.Range(0, 8).Select(i => Whole("s" + i)).Concat(Enumerable.Range(0, 6).Select(i => Whole("s" + i, AcquisitionMethod.Photograph))).Append(Whole("s8")).ToList();

        Assert.Equal(OutcomeKind.Rejected, Run(spec, Real, 0, pool, Enumerable.Range(0, 14)));
        Assert.Equal(OutcomeKind.Successful, Run(spec, Real, 0, pool, [14]));
        Assert.Equal(OutcomeKind.Rejected, Run(spec, Real, 1, pool, [14]));
    }

    [Fact]
    public void Fixed_an_archive_summary_that_depends_on_an_interview_never_corroborates_it_however_often_it_was_copied()
    {
        var interview = new SItem("interview", "s0", null, [], [Supports(0, EvidenceStrength.Indication)]);
        var summary = new SItem("summary", "a0", null, [], [Supports(0, EvidenceStrength.Indication)]);
        var combo = new SCombo("c0", [Need("r0", 0), Need("r1", 0, EvidenceStrength.Indication, "r0")], null);
        var pool = new List<SRecord> { Whole("s0"), Whole("a0"), Whole("a0"), Whole("a0") };

        Assert.Equal(OutcomeKind.Rejected, Run(Plain([interview, summary], [combo], new Dictionary<string, string> { ["a0"] = "s0" }), Real, 0, pool, [0, 1, 2, 3]));
        Assert.Equal(OutcomeKind.Successful, Run(Plain([interview, summary], [combo]), Real, 0, pool, [0, 1, 2, 3]));
    }

    [Fact]
    public void Fixed_a_session_answer_does_not_change_when_unselected_records_are_acquired_before_or_after_it()
    {
        var spec = Plain([new SItem("i0", "s0", null, [], [Supports(0)])], [new SCombo("c0", [Need("r0", 0, EvidenceStrength.Strong)], null)]);
        var rules = Build(spec);
        var rig = new SessionRig(rules, _ => new CaseEvaluator());
        var letter = rig.Acquire(Whole("s0", AcquisitionMethod.Photograph));
        var knife = rig.Acquire(Whole("s1", AcquisitionMethod.Photograph));

        Assert.Equal(FeedbackCategory.NoCaseEstablished, Assert.IsType<CommandOutput.CaseFeedback>(rig.Submit(0, [knife]).Output).Meaning.Category);
        rig.Acquire(Whole("s2", AcquisitionMethod.Photograph));
        Assert.Equal(FeedbackCategory.NoCaseEstablished, Assert.IsType<CommandOutput.CaseFeedback>(rig.Submit(0, [knife]).Output).Meaning.Category);
        Assert.Null(rig.Session.ViewSolution());
        Assert.Equal(FeedbackCategory.CaseSupported, Assert.IsType<CommandOutput.CaseFeedback>(rig.Submit(0, [letter]).Output).Meaning.Category);
        Assert.NotNull(rig.Session.ViewSolution());
    }

    // ==== generator coverage over fixed seeds ====================================================================================================
    // Kept deliberately (Owner decision 8, 2026-12-30): this is a cheap, deterministic gate on the generator itself (it evaluates only the in-test oracle, no session and no
    // real evaluator), and the coverage it asserts is a property of a generator that is fully determined by the seed, so it cannot flake.

    [Fact]
    public void Generator_coverage_over_fixed_seeds_reaches_every_outcome_corroboration_derivation_dependency_and_partial_captures()
    {
        var kinds = new Dictionary<OutcomeKind, int>();
        int independent = 0, derived = 0, dependent = 0, partial = 0, archive = 0, scoped = 0, supplementationForIncorrect = 0, multiRecordSuccess = 0, sameSourceTwice = 0;
        for (var seed = 0; seed < 200; seed++)
        {
            var r = new Random(seed);
            var trials = new Random(seed ^ 0x77);
            var spec = GenSpec(r, session: false);
            var pool = GenPool(r, spec, session: false, 3, 9);
            independent += spec.Combos.Any(c => c.Reqs.Any(q => q.IndependentOf.Length > 0)) ? 1 : 0;
            derived += spec.Items.Any(i => i.DerivedFrom.Length > 0) ? 1 : 0;
            dependent += spec.Dependencies.Count > 0 ? 1 : 0;
            partial += pool.Any(p => p.Area is not null) ? 1 : 0;
            archive += pool.Any(p => p.Origin[0] == 'a') ? 1 : 0;
            scoped += spec.Supplementation.Any(c => c.Suspects is not null) ? 1 : 0;
            for (var trial = 0; trial < 4; trial++)
            {
                var (suspect, picked) = NextTrial(trials, pool.Count);
                var selected = picked.Select(i => pool[i]).ToList();
                var want = Oracle(spec, suspect, selected);
                kinds[want.Kind] = kinds.GetValueOrDefault(want.Kind) + 1;
                multiRecordSuccess += want.Kind == OutcomeKind.Successful && selected.Count >= 2 ? 1 : 0;
                supplementationForIncorrect += want.Kind == OutcomeKind.SupplementationRequested && suspect != 0 ? 1 : 0;
                sameSourceTwice += selected.GroupBy(s => s.Origin).Any(g => g.Count() >= 2) ? 1 : 0;
            }
        }

        var report = $"kinds {string.Join(", ", kinds.Select(k => k.Key + "=" + k.Value))}; independent {independent}, derived {derived}, dependent {dependent}, partial {partial}, archive {archive}, scoped {scoped}, supplementation for incorrect {supplementationForIncorrect}, multi-record success {multiRecordSuccess}, same source twice {sameSourceTwice}";
        Assert.True(kinds.GetValueOrDefault(OutcomeKind.Successful) >= 40, report);
        Assert.True(kinds.GetValueOrDefault(OutcomeKind.SupplementationRequested) >= 40, report);
        Assert.True(kinds.GetValueOrDefault(OutcomeKind.Rejected) >= 100, report);
        Assert.True(independent >= 40 && derived >= 40 && dependent >= 40 && partial >= 100 && archive >= 100 && scoped >= 20, report);
        Assert.True(supplementationForIncorrect >= 20 && multiRecordSuccess >= 30 && sameSourceTwice >= 100, report);
    }

    // ==== teeth ==================================================================================================================================

    [Fact]
    public void Teeth_the_checks_report_counting_same_root_corroboration_indication_upgrades_and_reading_unselected_records_and_accept_the_real_evaluator()
    {
        var seeds = Enumerable.Range(0, TeethSeeds).ToList();
        var report = new List<string>();

        foreach (var seed in seeds)
        {
            Assert.Null(CheckSeed(seed, Real));
            Assert.Null(CheckDedicated(seed, Real));
            Assert.Null(CheckSession(seed, _ => new CaseEvaluator()));
        }

        foreach (var flaw in Enum.GetValues<Flaw>())
        {
            var general = seeds.Count(s => CheckSeed(s, Flawed(flaw)) is not null);
            var dedicated = seeds.Count(s => CheckDedicated(s, Flawed(flaw)) is not null);
            var session = seeds.Count(s => CheckSession(s, FlawedInSession(flaw)) is not null);
            report.Add($"{flaw}: general {general}, dedicated {dedicated}, session {session} of {TeethSeeds}");
            Assert.True(general > 0, $"The general check never reported {flaw}. {string.Join("; ", report)}");
            Assert.True(dedicated > 0, $"The dedicated scenarios never reported {flaw}. {string.Join("; ", report)}");
        }

        Assert.True(seeds.Any(s => CheckSession(s, FlawedInSession(Flaw.ReadsUnselected)) is not null), "The session check never reported an evaluator that reads unselected records. " + string.Join("; ", report));    }
}
