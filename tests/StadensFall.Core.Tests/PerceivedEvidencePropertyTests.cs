using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using Xunit;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 3.12, the seed-driven property of the condition evaluation (Owner decision 2027-01-01, contracts 3.13). **Validates: Requirements R39.3, R39.4, R39.7.** A seed generates a condition of the
/// closed language (up to three levels, every form), a sequence of presentations of the acquired records to Ragnar and to somebody else (with repeats), the events that occurred and the
/// earlier statements. The REAL <see cref="TypedConditionEvaluator"/> on a REAL <see cref="InvestigationState"/> is compared with an independent oracle written from the contract (strong three-valued
/// logic over four facts: what was presented to the person, with provenance and captured part; which events occurred; which statements were made; a leaf that cannot be evaluated). Separate
/// invariants state that the result never depends on the NUMBER of presentations or records, on a repeated presentation, on acquired but unpresented records, on a note that links a record, on a
/// presentation to somebody else or on the cooperation of the person, and that presenting more never removes a satisfied condition. Teeth: ten test-only broken evaluators, each detected.
/// </summary>
public sealed class PerceivedEvidencePropertyTests
{
    private const int Iterations = 150;
    private const int TeethSeeds = 400;

    // The acquired records of the world. Index -> (source, method, captured area). Two captures of page 1 exist, and the receipt is named by no leaf.
    private static readonly (EntityId Source, AcquisitionMethod Method, CaptureAreaId? Area)[] Universe =
    [
        (EvidenceWorld.Book, AcquisitionMethod.Copy, null),
        (EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1),
        (EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page2),
        (EvidenceWorld.Knife, AcquisitionMethod.Photograph, null),
        (EvidenceWorld.Letter, AcquisitionMethod.Copy, null),
        (EvidenceWorld.Book, AcquisitionMethod.Photograph, EvidenceWorld.Page1),
        (EvidenceWorld.Receipt, AcquisitionMethod.Copy, null),
    ];

    // The records that the leaf kinds 0 to 4 name (an independent statement of the contract: source AND captured part).
    // Page 1 is preserved by either capture of page 1 and by the whole capture of the book (its text holds the page). Page 2 likewise. Only the whole capture is the whole book.
    private static readonly int[][] LeafRecords = [[0, 1, 5], [0, 2], [0], [3], [4]];

    // Leaf kinds: 0 to 4 presented evidence, 5 and 6 events, 7 and 8 prior statements of n0 and n1, 9 and 10 presented statements of n0 and n1, 11 a condition that cannot be evaluated.
    private const int LeafKinds = 12;

    private abstract record Node;

    private sealed record Leaf(int Kind) : Node;

    private sealed record Op(bool All, IReadOnlyList<Node> Operands) : Node;

    private sealed record Scenario(Node Tree, IReadOnlyList<int> ToRagnar, IReadOnlyList<int> ToSiv, bool[] Events, bool[] Prior, bool[] Shown, int Cooperation);

    [Flags]
    private enum Mod
    {
        None = 0,
        RepeatAll = 1,
        ExtraAcquisitions = 2,
        Notes = 4,
        SivAll = 8,
        PresentMore = 16,
    }

    // ==== the generator and the world ============================================================================================================

    private static Node Generate(Rng r, int depth)
    {
        if (depth >= 3 || r.Chance(40))
        {
            return new Leaf(r.Next(LeafKinds));
        }

        return new Op(r.Chance(50), [.. Enumerable.Range(0, r.Next(2, 4)).Select(_ => Generate(r, depth + 1))]);
    }

    private static Scenario ScenarioOf(int seed)
    {
        var r = new Rng(seed);
        var tree = Generate(r, 1);
        var ragnar = Enumerable.Range(0, r.Next(0, 8)).Select(_ => r.Next(Universe.Length)).ToList();
        var siv = Enumerable.Range(0, r.Next(0, 5)).Select(_ => r.Next(Universe.Length)).ToList();
        return new Scenario(tree, ragnar, siv, [r.Chance(50), r.Chance(50)], [r.Chance(50), r.Chance(50)], [r.Chance(50), r.Chance(50)], r.Next(5));
    }

    private static DisclosureCondition ToCondition(Node node) => node switch
    {
        Leaf { Kind: 0 } => EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page1),
        Leaf { Kind: 1 } => EvidenceWorld.Shown(EvidenceWorld.Book, EvidenceWorld.Page2),
        Leaf { Kind: 2 } => EvidenceWorld.Shown(EvidenceWorld.Book),
        Leaf { Kind: 3 } => EvidenceWorld.Shown(EvidenceWorld.Knife),
        Leaf { Kind: 4 } => EvidenceWorld.Shown(EvidenceWorld.Letter),
        Leaf { Kind: 5 } => new DisclosureCondition.EventOccurred(Info.Event("e1")),
        Leaf { Kind: 6 } => new DisclosureCondition.EventOccurred(Info.Event("e2")),
        Leaf { Kind: 7 } => new DisclosureCondition.PriorStatement(new PniEntryId(Info.Authored("test:pni/n0"))),
        Leaf { Kind: 8 } => new DisclosureCondition.PriorStatement(new PniEntryId(Info.Authored("test:pni/n1"))),
        Leaf { Kind: 9 } => new DisclosureCondition.PresentedStatement(new PniEntryId(Info.Authored("test:pni/n0"))),
        Leaf { Kind: 10 } => new DisclosureCondition.PresentedStatement(new PniEntryId(Info.Authored("test:pni/n1"))),
        Leaf => new DisclosureCondition.Unevaluable("test"),
        Op { All: true } op => new DisclosureCondition.AllOf([.. op.Operands.Select(ToCondition)]),
        Op op => new DisclosureCondition.AnyOf([.. op.Operands.Select(ToCondition)]),
        _ => throw new InvalidOperationException(),
    };

    /// <summary>Everything the evaluators read, built from a scenario and a modification.</summary>
    private sealed record Built(
        IntervieweeHoldings Holdings,
        InvestigationState State,
        PniEntry Entry,
        IReadOnlyList<RecordId> Records,
        int Cooperation,
        IReadOnlyList<(RecordId Record, Reference<PersonKind> To)> Presented,
        IReadOnlyList<(Statement Statement, Reference<PersonKind> To)> StatementsShown);

    private static Built Build(Scenario s, Mod mod, int? cooperation = null)
    {
        var world = new EvidenceWorld();
        var ragnar = new Witness("ragnar").Knows(Info.Yes(Info.Prop("registrerade-sig")));
        var siv = Info.Person("siv");
        var n0 = ragnar.Adds("n0", Info.Prop("t0"), AssertionMode.Observation, [Info.Yes(Info.Prop("registrerade-sig"))]);
        var n1 = ragnar.Adds("n1", Info.Prop("t1"), AssertionMode.Observation, [Info.Yes(Info.Prop("registrerade-sig"))]);
        var said = new List<Statement>();
        var shown = new List<(Statement, Reference<PersonKind>)>();
        if (s.Prior[0])
        {
            said.Add(ragnar.Says(n0, 1));
        }

        if (s.Prior[1])
        {
            said.Add(ragnar.Says(n1, 2));
        }

        // The statements that the scenario presents to Ragnar (a repeat presents them again), to somebody else, and everything that exists when more is presented.
        foreach (var statement in said.Where(st => s.Shown[st.Id.Equals(Info.Stmt(1)) ? 0 : 1]))
        {
            for (var repeat = 0; repeat < (mod.HasFlag(Mod.RepeatAll) ? 3 : 1); repeat++)
            {
                world.State.RecordStatementPresentation(statement.Id, ragnar.Reference, EvidenceWorld.Now);
                shown.Add((statement, ragnar.Reference));
            }
        }

        foreach (var statement in said.Where(_ => mod.HasFlag(Mod.SivAll)))
        {
            world.State.RecordStatementPresentation(statement.Id, siv, EvidenceWorld.Now);
            shown.Add((statement, siv));
        }

        foreach (var statement in said.Where(_ => mod.HasFlag(Mod.PresentMore)))
        {
            world.State.RecordStatementPresentation(statement.Id, ragnar.Reference, EvidenceWorld.Now);
            shown.Add((statement, ragnar.Reference));
        }

        var records = Universe.Select(u => world.Acquire(u.Source, u.Method, u.Area)).ToList();
        if (mod.HasFlag(Mod.ExtraAcquisitions))
        {
            // Acquired, never presented: a second copy of every kind of record.
            foreach (var u in Universe.Where(u => u.Method != AcquisitionMethod.Secure))
            {
                world.Acquire(u.Source, u.Method, u.Area);
            }
        }

        var presented = new List<(RecordId, Reference<PersonKind>)>();
        foreach (var index in s.ToRagnar)
        {
            for (var repeat = 0; repeat < (mod.HasFlag(Mod.RepeatAll) ? 3 : 1); repeat++)
            {
                world.Present(records[index], ragnar.Reference);
                presented.Add((records[index], ragnar.Reference));
            }
        }

        foreach (var index in mod.HasFlag(Mod.SivAll) ? Enumerable.Range(0, Universe.Length) : s.ToSiv)
        {
            world.Present(records[index], siv);
            presented.Add((records[index], siv));
        }

        if (mod.HasFlag(Mod.PresentMore))
        {
            foreach (var index in Enumerable.Range(0, Universe.Length))
            {
                world.Present(records[index], ragnar.Reference);
                presented.Add((records[index], ragnar.Reference));
            }
        }

        if (mod.HasFlag(Mod.Notes))
        {
            Assert.Equal(NoteOutcome.Done, world.State.AddNote(new NoteId(EntityIdentity.From(new GeneratedId(CareerId.Parse("0123456789abcdef0123456789abcdef").Value, 9_000))), "Anteckning om allt", records));
        }

        var occurred = new[] { Info.Event("e1"), Info.Event("e2") }.Where((_, i) => s.Events[i]).ToList();
        var holdings = ragnar.Holdings(occurred);
        var entry = new PniEntry(new PniEntryId(Info.Authored("test:pni/probe")), ragnar.Reference, Info.Prop("t2"), AssertionMode.Observation, DisclosurePermission.Disclose, PniAuthorship.AuthoredByMystery, [Info.Yes(Info.Prop("registrerade-sig"))], ToCondition(s.Tree));
        return new Built(holdings, world.State, entry, records, cooperation ?? s.Cooperation, presented, shown);
    }

    // ==== the independent oracle =================================================================================================================

    private static ConditionOutcome Oracle(Node node, Scenario s)
    {
        var presented = s.ToRagnar.ToHashSet();
        switch (node)
        {
            case Leaf { Kind: <= 4 } leaf:
                return LeafRecords[leaf.Kind].Any(presented.Contains) ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied;
            case Leaf { Kind: 5 or 6 } leaf:
                return s.Events[leaf.Kind - 5] ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied;
            case Leaf { Kind: 7 or 8 } leaf:
                return s.Prior[leaf.Kind - 7] ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied;
            case Leaf { Kind: 9 or 10 } leaf:
                // A statement that was never made cannot be presented, and one that was made counts only when it was presented to Ragnar.
                return s.Prior[leaf.Kind - 9] && s.Shown[leaf.Kind - 9] ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied;
            case Leaf:
                return ConditionOutcome.Unevaluable;
            case Op op:
                var results = op.Operands.Select(o => Oracle(o, s)).ToList();
                var decisive = op.All ? ConditionOutcome.NotSatisfied : ConditionOutcome.Satisfied;
                if (results.Contains(decisive))
                {
                    return decisive;
                }

                return results.Contains(ConditionOutcome.Unevaluable) ? ConditionOutcome.Unevaluable : (op.All ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied);
            default:
                throw new InvalidOperationException();
        }
    }

    // ==== the checks =============================================================================================================================

    private static string? Check(int seed, Func<Built, IDisclosureConditionEvaluator> make)
    {
        var s = ScenarioOf(seed);
        var expected = Oracle(s.Tree, s);
        var plain = Build(s, Mod.None);
        var actual = make(plain).Evaluate(plain.Entry);
        if (actual != expected)
        {
            return $"seed {seed}: the evaluator says {actual}, the oracle says {expected}";
        }

        foreach (var (mod, why) in new[]
        {
            (Mod.RepeatAll, "presenting the same records again changed the result"),
            (Mod.ExtraAcquisitions, "records that were acquired but never presented changed the result"),
            (Mod.Notes, "a note that links the records changed the result"),
            (Mod.SivAll, "presentations to somebody else changed the result"),
        })
        {
            var built = Build(s, mod);
            if (make(built).Evaluate(built.Entry) != expected)
            {
                return $"seed {seed}: {why}";
            }
        }

        foreach (var cooperation in new[] { 0, 2, 4 })
        {
            var built = Build(s, Mod.None, cooperation);
            if (make(built).Evaluate(built.Entry) != expected)
            {
                return $"seed {seed}: the cooperation level {cooperation} changed the result";
            }
        }

        var more = Build(s, Mod.PresentMore);
        var after = make(more).Evaluate(more.Entry);
        if (expected == ConditionOutcome.Satisfied && after != ConditionOutcome.Satisfied)
        {
            return $"seed {seed}: presenting more removed a satisfied condition";
        }

        return null;
    }

    private static Func<Built, IDisclosureConditionEvaluator> Real => b => new TypedConditionEvaluator(b.Holdings, b.State);

    [Fact]
    public void Property_the_typed_evaluator_equals_the_oracle_and_never_depends_on_counts_repeats_unpresented_records_notes_other_people_or_cooperation()
    {
        for (var seed = 0; seed < Iterations; seed++)
        {
            Assert.Null(Check(seed, Real));
        }
    }

    [Fact]
    public void Generator_coverage_reaches_every_outcome_every_form_and_repeated_presentations()
    {
        var outcomes = new HashSet<ConditionOutcome>();
        var leaves = new HashSet<int>();
        var ops = new HashSet<bool>();
        var repeats = 0;
        var depth3 = 0;

        void Walk(Node node, int depth)
        {
            switch (node)
            {
                case Leaf leaf:
                    leaves.Add(leaf.Kind);
                    depth3 += depth == 3 ? 1 : 0;
                    break;
                case Op op:
                    ops.Add(op.All);
                    foreach (var child in op.Operands)
                    {
                        Walk(child, depth + 1);
                    }

                    break;
            }
        }

        for (var seed = 0; seed < Iterations; seed++)
        {
            var s = ScenarioOf(seed);
            outcomes.Add(Oracle(s.Tree, s));
            Walk(s.Tree, 1);
            repeats += s.ToRagnar.Count != s.ToRagnar.Distinct().Count() ? 1 : 0;
        }

        Assert.Equal(3, outcomes.Count);
        Assert.Equal(LeafKinds, leaves.Count);
        Assert.Equal(2, ops.Count);
        Assert.True(repeats > 10);
        Assert.True(depth3 > 0);
    }

    [Fact]
    public void Every_generated_condition_is_within_the_limits_of_the_language()
    {
        for (var seed = 0; seed < Iterations; seed++)
        {
            Assert.Empty(ToCondition(ScenarioOf(seed).Tree).Problems().Where(p => p is ConditionProblem.TooDeep or ConditionProblem.TooFewOperands or ConditionProblem.TooManyOperands));
        }
    }

    // ==== teeth: test-only broken evaluators, each detected =======================================================================================

    /// <summary>The leaves other than presented evidence keep their real meaning in every broken evaluator. The presented-evidence leaf is replaced.</summary>
    private static Func<Built, IDisclosureConditionEvaluator> Broken(Func<Built, DisclosureCondition.PresentedEvidence, bool> presented, Func<Built, DisclosureCondition.PresentedStatement, bool>? statement = null) => built =>
    {
        var real = new TypedConditionEvaluator(built.Holdings, built.State);
        return new KleeneEvaluator((entry, leaf) => leaf switch
        {
            DisclosureCondition.PresentedEvidence evidence => presented(built, evidence) ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied,
            DisclosureCondition.PresentedStatement shown when statement is not null => statement(built, shown) ? ConditionOutcome.Satisfied : ConditionOutcome.NotSatisfied,
            _ => real.Evaluate(new PniEntry(entry.Id, entry.Person, entry.Topic, entry.Mode, entry.Permission, entry.Authorship, entry.Asserts, leaf)),
        });
    };

    private static IEnumerable<Statement> OwnStatements(Built b, PniEntryId entry) => b.Holdings.Statements.Entries.Where(s => entry.Equals(s.PermittedBy));

    private static bool Real_statement(Built b, DisclosureCondition.PresentedStatement shown) =>
        OwnStatements(b, shown.Entry).Any(s => b.StatementsShown.Any(p => p.Statement.Id.Equals(s.Id) && p.To.Equals(b.Holdings.Person)));

    private static IEnumerable<AcquiredRecord> ToRagnar(Built b) =>
        b.Presented.Where(p => p.To.Equals(b.Holdings.Person)).Select(p => b.State.FindRecord(p.Record)!);

    private static bool Matches(Built b, AcquiredRecord record, DisclosureCondition.PresentedEvidence evidence) => TypedConditionEvaluator.Satisfies(record, evidence);

    private static readonly (string Name, Func<Built, IDisclosureConditionEvaluator> Make)[] BrokenEvaluators =
    [
        ("counts presented records (two weak records are enough)", Broken((b, _) => ToRagnar(b).Count() >= 2)),
        ("accepts acquired but unpresented evidence", Broken((b, e) => b.State.Records.Any(r => Matches(b, r, e)))),
        ("accepts any capture of the source (ignores the captured part)", Broken((b, e) => ToRagnar(b).Any(r => e.Origin.IsOriginOf(r)))),
        ("accepts a record that only a note links", Broken((b, e) => b.State.Notes.SelectMany(n => n.Links).Select(id => b.State.FindRecord(id)!).Concat(ToRagnar(b)).Any(r => Matches(b, r, e)))),
        ("uses cooperation", Broken((b, e) => b.Cooperation == 4 || ToRagnar(b).Any(r => Matches(b, r, e)))),
        ("accepts a presentation to somebody else", Broken((b, e) => b.Presented.Any(p => Matches(b, b.State.FindRecord(p.Record)!, e)))),
        ("inherits the prosecutor's significance (strong records satisfy)", Broken((b, _) => ToRagnar(b).Any(r => r.Payload.Area is not null || r.OriginalSource?.Equals(EvidenceWorld.Knife) == true))),
        ("a capture of one page satisfies the whole book", Broken((b, e) => ToRagnar(b).Any(r => e.Origin.IsOriginOf(r) && (Equals(r.Payload.Area, e.Area) || e.Area is null)))),
        ("a capture of another page satisfies a named page", Broken((b, e) => ToRagnar(b).Any(r => e.Origin.IsOriginOf(r) && (r.Payload.Area is not null || Matches(b, r, e))))),
        ("a repeated presentation counts as more (any repeat satisfies)", Broken((b, e) => ToRagnar(b).Any(r => Matches(b, r, e)) || ToRagnar(b).GroupBy(r => r.Id).Any(g => g.Count() > 1))),
        ("a statement that was only made counts as presented", Broken((b, e) => ToRagnar(b).Any(r => Matches(b, r, e)), (b, s) => OwnStatements(b, s.Entry).Any())),
        ("a statement presented to somebody else counts", Broken((b, e) => ToRagnar(b).Any(r => Matches(b, r, e)), (b, s) => OwnStatements(b, s.Entry).Any(st => b.StatementsShown.Any(p => p.Statement.Id.Equals(st.Id))))),
        ("a presented statement of the wrong account counts", Broken((b, e) => ToRagnar(b).Any(r => Matches(b, r, e)), (b, _) => b.StatementsShown.Any(p => p.To.Equals(b.Holdings.Person)))),
    ];

    [Fact]
    public void The_reference_statement_check_used_by_the_broken_evaluators_is_the_contract()
    {
        // Guards the helper: with the real meaning of the statement leaf plugged in, the broken-evaluator scaffolding equals the oracle, so a detected evaluator is detected for its own defect only.
        var scaffolding = Broken((b, e) => ToRagnar(b).Any(r => Matches(b, r, e)), Real_statement);
        for (var seed = 0; seed < Iterations; seed++)
        {
            Assert.Null(Check(seed, scaffolding));
        }
    }

    [Fact]
    public void Teeth_each_broken_evaluator_is_detected_by_the_property()
    {
        foreach (var (name, make) in BrokenEvaluators)
        {
            var detected = Enumerable.Range(0, TeethSeeds).Any(seed => Check(seed, make) is not null);
            Assert.True(detected, $"the broken evaluator '{name}' was not detected");
        }
    }
}
