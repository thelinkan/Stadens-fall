using System.Collections.Concurrent;
using System.Text;
using CsCheck;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;
using StadensFall.Content.Validation;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// Feature: stadens-fall, Property 7: Case chronology validation (task 2.14, requirements R20.1 to R20.5, content contracts 7.7 and section 8).
/// <para>
/// For generated campaign sequences of mystery packages with several installed and several supported revisions, the real <see cref="ContentValidator"/> accepts a chronology exactly when
/// every window has <c>Start &lt; Deadline</c> and, for every pair of consecutive entries and <b>every supported predecessor revision and every supported successor revision</b>, the successor
/// starts strictly after the predecessor deadline. Any positive margin is enough (one millisecond included, R20.4), equal boundaries are rejected (R20.5), the order is the position in the
/// sequence (OD-21a), and the sequence revisions only append and never shrink the supported revisions (contracts 8.5). The expected result comes from an independent oracle
/// (<see cref="Oracle"/>) that re-implements the rules of the contract over the generated model and never calls the code under test. The window instants are spelled in the canonical form,
/// with <c>Z</c> and with the Stockholm offset (<see cref="StockholmOracle"/>) and, as canonical files, through the real <see cref="PackageCanonicaliser"/>: the result must not depend on
/// the spelling, on the order of the sources, or on the canonical rewrite. The lock-dependent checks (<c>SFC-HIST-007</c>, <c>SFC-HIST-009</c>) belong to task 2.18.
/// </para>
/// </summary>
public sealed class CaseChronologyPropertyTests
{
    private const long Day = 86_400_000L;

    // ---- the model ----------------------------------------------------------------------------------------------------------------------------------------

    private sealed record Window(long? Start, long? Deadline);

    private sealed class CaseModel(int index)
    {
        public int Index { get; } = index;

        public string Package => $"test:pkg/case-{Index:000}";

        public string Mystery => $"test:mystery/case-{Index:000}";

        /// <summary>Installed revisions, revision number to window. A member that is null is not written.</summary>
        public SortedDictionary<int, Window> Revisions { get; } = [];

        /// <summary>The revisions that some sequence supports. Only their windows are constrained by the chronology.</summary>
        public List<int> Constrained { get; } = [];
    }

    private sealed class EntryModel(int caseIndex, List<int> supported)
    {
        public int Case { get; } = caseIndex;

        /// <summary>The list as authored (it may hold a repeated or unordered revision in a mutated model).</summary>
        public List<int> Supported { get; } = supported;
    }

    private sealed class SequenceModel(int revision, int compatibleSince, List<EntryModel> entries)
    {
        public int Revision { get; } = revision;

        public int CompatibleSince { get; } = compatibleSince;

        public List<EntryModel> Entries { get; } = entries;
    }

    private sealed class Model
    {
        public List<CaseModel> Cases { get; } = [];

        public List<SequenceModel> Sequences { get; } = [];

        public List<long> Margins { get; } = [];

        public bool NearTransition { get; set; }
    }

    private static string Describe(Model model)
    {
        var text = new StringBuilder();
        foreach (var c in model.Cases)
        {
            foreach (var (revision, window) in c.Revisions)
            {
                string Show(long? ms) => ms is { } v ? $"{v} ({StockholmOracle.Canonical(v)})" : "(missing)";
                text.Append($"case {c.Index} rev {revision}{(c.Constrained.Contains(revision) ? "*" : string.Empty)}: start {Show(window.Start)}, deadline {Show(window.Deadline)}\n");
            }
        }

        foreach (var s in model.Sequences)
        {
            text.Append($"sequence rev {s.Revision} (compatible since {s.CompatibleSince}): {string.Join(", ", s.Entries.Select(e => $"{e.Case}[{string.Join(",", e.Supported)}]"))}\n");
        }

        text.Append("margins (ms): ").Append(string.Join(", ", model.Margins));
        return text.ToString();
    }

    // ---- generation ----------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>A valid model: blocks of time in sequence order, every constrained revision inside its block, the next block starting <c>margin</c> after the latest deadline of the previous one.</summary>
    private static Model BuildValid(Random r)
    {
        var model = new Model();
        var n = r.Next(2, 6);
        long cursor;
        if (r.Next(4) == 0)
        {
            model.NearTransition = true;
            cursor = StockholmOracle.SummerWindow(r.Next(1990, 2100)).End + r.Next(-7_200_000, 7_200_000);
        }
        else
        {
            cursor = StockholmOracle.ToMs(new DateTime(1990, 1, 1)) + (long)(r.NextDouble() * 110 * 365 * Day);
        }

        for (var i = 0; i < n; i++)
        {
            var c = new CaseModel(i);
            var revisions = r.Next(1, 4);
            var mask = 0;
            while (mask == 0)
            {
                mask = r.Next(1, 1 << revisions);
            }

            for (var rev = 1; rev <= revisions; rev++)
            {
                if ((mask & (1 << (rev - 1))) != 0)
                {
                    c.Constrained.Add(rev);
                }
            }

            var length = r.Next(3) == 0 ? r.Next(2, 60) * 1000L : (r.Next(1, 60) * Day) + r.NextInt64(Day);
            var blockStart = cursor;
            var blockEnd = cursor + length;
            foreach (var rev in Enumerable.Range(1, revisions))
            {
                if (c.Constrained.Contains(rev))
                {
                    var start = r.Next(3) == 0 ? 0 : r.NextInt64(0, length);
                    var deadline = r.Next(6) == 0 ? start + 1 : r.Next(3) == 0 ? length : r.NextInt64(start + 1, length + 1); // a window of one millisecond is valid
                    c.Revisions[rev] = new Window(blockStart + start, blockStart + Math.Max(deadline, start + 1));
                }
                else
                {
                    // Installed but supported by no sequence: unconstrained, valid in itself, may overlap anything.
                    var start = blockStart - (r.Next(0, 40) * Day);
                    c.Revisions[rev] = new Window(start, start + (r.Next(1, 90) * Day));
                }
            }

            // The earliest constrained start is the start of the block and the latest constrained deadline is its end, so the margin to the next block is exact.
            var first = c.Constrained[0];
            var last = c.Constrained[^1];
            c.Revisions[first] = c.Revisions[first] with { Start = blockStart };
            c.Revisions[last] = c.Revisions[last] with { Deadline = blockEnd };
            model.Cases.Add(c);

            var margin = r.Next(4) switch { 0 => 1L, 1 => r.Next(2, 1000), 2 => r.Next(1, 3600) * 1000L, _ => r.Next(1, 100) * Day };
            model.Margins.Add(margin);
            cursor = blockEnd + margin;
        }

        EntryModel Entry(CaseModel c, bool subset)
        {
            var list = c.Constrained.ToList();
            if (subset && list.Count > 1)
            {
                var keep = list.Where(_ => r.Next(2) == 0).ToList();
                list = keep.Count == 0 ? [list[r.Next(list.Count)]] : keep;
            }

            return new EntryModel(c.Index, list);
        }

        var full = model.Cases.Select(c => Entry(c, subset: false)).ToList();
        if (r.Next(2) == 0)
        {
            var prefix = r.Next(2, n + 1);
            model.Sequences.Add(new SequenceModel(1, 1, model.Cases.Take(prefix).Select(c => Entry(c, subset: true)).ToList()));
            model.Sequences.Add(new SequenceModel(2, 1, full));
        }
        else
        {
            model.Sequences.Add(new SequenceModel(1, 1, full));
        }

        return model;
    }

    private enum Mutation
    {
        None,
        EqualBoundary,
        Overlap,
        DeadlineNotAfterStart,
        MissingStart,
        MissingDeadline,
        DuplicateEntry,
        DuplicateRevision,
        UnsortedRevisions,
        UnavailableRevision,
        NotAppendOnly,
        ShrunkSupported,
    }

    private static readonly Mutation[] Mutations = Enum.GetValues<Mutation>();

    private static T Pick<T>(Random r, IReadOnlyList<T> items) => items[r.Next(items.Count)];

    /// <summary>Applies one mutation to the final sequence or to a window. Returns the code that the mutation is meant to provoke, or null when it does not apply to this model.</summary>
    private static string? Apply(Model model, Mutation mutation, Random r)
    {
        var last = model.Sequences[^1];
        switch (mutation)
        {
            case Mutation.None:
                return null;
            case Mutation.EqualBoundary:
            case Mutation.Overlap:
            {
                var i = r.Next(last.Entries.Count - 1);
                var predecessor = model.Cases[last.Entries[i].Case];
                var successor = model.Cases[last.Entries[i + 1].Case];
                var p = Pick(r, last.Entries[i].Supported);
                var s = Pick(r, last.Entries[i + 1].Supported);
                var deadline = predecessor.Revisions[p].Deadline!.Value;
                var start = mutation == Mutation.EqualBoundary ? deadline : deadline - r.NextInt64(1, 100 * Day);
                var window = successor.Revisions[s];
                successor.Revisions[s] = new Window(start, window.Deadline <= start ? start + (r.Next(1, 1000) * 1000L) : window.Deadline);
                return DiagnosticCodes.HistSuccessorNotAfterPredecessor;
            }

            case Mutation.DeadlineNotAfterStart:
            {
                var c = Pick(r, model.Cases);
                var rev = Pick(r, c.Revisions.Keys.ToList());
                var start = c.Revisions[rev].Start!.Value;
                // Equal to the start, one millisecond before it, or well before it.
                c.Revisions[rev] = new Window(start, start - r.Next(3) switch { 0 => 0L, 1 => 1L, _ => r.NextInt64(2, 5 * Day) });
                return DiagnosticCodes.HistDeadlineNotAfterStart;
            }

            case Mutation.MissingStart:
            case Mutation.MissingDeadline:
            {
                var c = Pick(r, model.Cases);
                var rev = Pick(r, c.Revisions.Keys.ToList());
                c.Revisions[rev] = mutation == Mutation.MissingStart ? c.Revisions[rev] with { Start = null } : c.Revisions[rev] with { Deadline = null };
                return DiagnosticCodes.HistMissingWindow;
            }

            case Mutation.DuplicateEntry:
            {
                var source = Pick(r, last.Entries);
                last.Entries.Insert(r.Next(last.Entries.Count + 1), new EntryModel(source.Case, [.. source.Supported]));
                return DiagnosticCodes.HistDuplicateOrUnlistedEntry;
            }

            case Mutation.DuplicateRevision:
            {
                var entry = Pick(r, last.Entries);
                entry.Supported.Insert(r.Next(entry.Supported.Count + 1), Pick(r, entry.Supported));
                return DiagnosticCodes.HistDuplicateOrUnlistedEntry;
            }

            case Mutation.UnsortedRevisions:
            {
                var candidates = last.Entries.Where(e => e.Supported.Count >= 2).ToList();
                if (candidates.Count == 0)
                {
                    return null;
                }

                Pick(r, candidates).Supported.Reverse();
                return DiagnosticCodes.HistInvalidSequence;
            }

            case Mutation.UnavailableRevision:
            {
                var entry = Pick(r, last.Entries);
                entry.Supported.Add(model.Cases[entry.Case].Revisions.Keys.Max() + 1);
                return DiagnosticCodes.DepRevisionUnavailable;
            }

            case Mutation.NotAppendOnly:
            {
                if (model.Sequences.Count < 2)
                {
                    return null;
                }

                (last.Entries[0], last.Entries[1]) = (last.Entries[1], last.Entries[0]);
                return DiagnosticCodes.HistSequenceNotAppendOnly;
            }

            case Mutation.ShrunkSupported:
            {
                if (model.Sequences.Count < 2)
                {
                    return null;
                }

                var earlier = model.Sequences[0];
                var positions = Enumerable.Range(0, earlier.Entries.Count).Where(i => earlier.Entries[i].Supported.Count >= 2).ToList();
                if (positions.Count == 0)
                {
                    return null;
                }

                var j = Pick(r, positions);
                last.Entries[j].Supported.Remove(Pick(r, earlier.Entries[j].Supported));
                return DiagnosticCodes.HistSupportedRevisionsShrank;
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(mutation));
        }
    }

    // ---- the independent oracle ----------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The error codes that the contract demands for a model, sorted. Written from requirements R20.1 to R20.5 and contracts 7.7, 8.4 and 8.5 over the model data only:
    /// a window needs both instants (HIST-001) and <c>Start &lt; Deadline</c> (HIST-002); a case or revision list may not repeat (HIST-004) or be unordered (HIST-005); a supported
    /// revision must be installed (DEP-008); a successor revision must start strictly after every supported predecessor revision (HIST-003, no margin required);
    /// a later sequence revision keeps every earlier position (HIST-006) and every supported revision (HIST-008).
    /// </summary>
    private static List<string> Oracle(Model model)
    {
        var codes = new List<string>();
        var valid = new Dictionary<(int Case, int Revision), (long Start, long Deadline)>();
        foreach (var c in model.Cases)
        {
            foreach (var (revision, window) in c.Revisions)
            {
                if (window.Start is null)
                {
                    codes.Add(DiagnosticCodes.HistMissingWindow);
                }

                if (window.Deadline is null)
                {
                    codes.Add(DiagnosticCodes.HistMissingWindow);
                }

                if (window.Start is { } start && window.Deadline is { } deadline)
                {
                    if (start >= deadline)
                    {
                        codes.Add(DiagnosticCodes.HistDeadlineNotAfterStart);
                    }
                    else
                    {
                        valid[(c.Index, revision)] = (start, deadline);
                    }
                }
            }
        }

        foreach (var sequence in model.Sequences)
        {
            var seen = new HashSet<int>();
            foreach (var entry in sequence.Entries)
            {
                if (!seen.Add(entry.Case))
                {
                    // The mystery and the package of a repeated entry are each reported.
                    codes.Add(DiagnosticCodes.HistDuplicateOrUnlistedEntry);
                    codes.Add(DiagnosticCodes.HistDuplicateOrUnlistedEntry);
                }

                if (entry.Supported.Count != entry.Supported.Distinct().Count())
                {
                    codes.Add(DiagnosticCodes.HistDuplicateOrUnlistedEntry);
                }
                else if (entry.Supported.Zip(entry.Supported.Skip(1)).Any(pair => pair.First >= pair.Second))
                {
                    codes.Add(DiagnosticCodes.HistInvalidSequence);
                }

                foreach (var revision in entry.Supported.Distinct())
                {
                    if (!model.Cases[entry.Case].Revisions.ContainsKey(revision))
                    {
                        codes.Add(DiagnosticCodes.DepRevisionUnavailable);
                    }
                }
            }

            for (var i = 0; i + 1 < sequence.Entries.Count; i++)
            {
                foreach (var p in sequence.Entries[i].Supported.Distinct())
                {
                    foreach (var s in sequence.Entries[i + 1].Supported.Distinct())
                    {
                        if (valid.TryGetValue((sequence.Entries[i].Case, p), out var predecessor)
                            && valid.TryGetValue((sequence.Entries[i + 1].Case, s), out var successor)
                            && successor.Start <= predecessor.Deadline)
                        {
                            codes.Add(DiagnosticCodes.HistSuccessorNotAfterPredecessor);
                        }
                    }
                }
            }
        }

        foreach (var later in model.Sequences)
        {
            foreach (var earlier in model.Sequences.Where(e => e.Revision < later.Revision && later.CompatibleSince <= e.Revision))
            {
                for (var i = 0; i < earlier.Entries.Count; i++)
                {
                    if (i >= later.Entries.Count || later.Entries[i].Case != earlier.Entries[i].Case)
                    {
                        codes.Add(DiagnosticCodes.HistSequenceNotAppendOnly);
                    }
                    else if (earlier.Entries[i].Supported.Except(later.Entries[i].Supported).Any())
                    {
                        codes.Add(DiagnosticCodes.HistSupportedRevisionsShrank);
                    }
                }
            }
        }

        return [.. codes.Order(StringComparer.Ordinal)];
    }

    // ---- packages ----------------------------------------------------------------------------------------------------------------------------------------------

    private static List<InMemoryPackageSource> Sources(Model model, int spelling, int seed)
    {
        var random = new Random(seed);
        string Spell(long ms) => StockholmOracle.Spell(ms, spelling, random);
        var sources = new List<InMemoryPackageSource>();
        foreach (var c in model.Cases)
        {
            foreach (var (revision, window) in c.Revisions)
            {
                var members = new List<string>();
                if (window.Deadline is { } deadline)
                {
                    members.Add($"\"deadline\":\"{Spell(deadline)}\"");
                }

                members.Add($"\"id\":\"{c.Mystery}\"");
                members.Add("\"kind\":\"mystery\"");
                if (window.Start is { } start)
                {
                    members.Add($"\"start\":\"{Spell(start)}\"");
                }

                sources.Add(new TestPackage(c.Package, PackageType.Mystery, revision)
                    .WithRawDefinitions("{\"definitions\":[{" + string.Join(",", members) + "}]}").Build().Source);
            }
        }

        foreach (var sequence in model.Sequences)
        {
            var entries = string.Join(",", sequence.Entries.Select(e =>
                $"{{\"mystery\":\"{model.Cases[e.Case].Mystery}\",\"package\":\"{model.Cases[e.Case].Package}\",\"supported_revisions\":[{string.Join(",", e.Supported)}]}}"));
            sources.Add(new TestPackage("test:pkg/campaign", PackageType.Campaign, sequence.Revision, sequence.CompatibleSince)
                .WithRawDefinitions("{\"definitions\":[{\"entries\":[" + entries + "],\"id\":\"test:campaign/official\",\"kind\":\"campaign_sequence\"}]}").Build().Source);
        }

        return sources;
    }

    private static List<T> Shuffled<T>(IEnumerable<T> items, Random random)
    {
        var list = items.ToList();
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }

        return list;
    }

    private sealed class Tools
    {
        private readonly SchemaCatalogue _catalogue = SchemaCatalogue.FromEmbedded(1);

        public ContentValidator Validator { get; }

        public PackageCanonicaliser Canonicaliser { get; }

        public Tools()
        {
            Validator = new ContentValidator(TestSupport.Engine(), new CorvusSchemaValidator(_catalogue), NodaTimeCivilTimeRules.Instance, ValidationProfile.Development, _catalogue);
            Canonicaliser = new PackageCanonicaliser(new CorvusSchemaValidator(_catalogue), NodaTimeCivilTimeRules.Instance, _catalogue);
        }
    }

    private static readonly ThreadLocal<Tools> Shared = new(() => new Tools());

    private static Tools Tool => Shared.Value!;

    private static ContentValidationResult Validate(IEnumerable<InMemoryPackageSource> sources) => Tool.Validator.Validate(sources);

    private static List<string> ErrorCodes(ContentValidationResult result) =>
        [.. result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Code).Order(StringComparer.Ordinal)];

    /// <summary>Everything that identifies a finding but not the spelling of the authored text (messages quote it).</summary>
    private static List<(string Code, DiagnosticSeverity Severity, DiagnosticLocation Subject)> Signature(ContentValidationResult result) =>
        [.. result.Diagnostics.Where(d => d.Code != DiagnosticCodes.FileNotCanonical).Select(d => (d.Code, d.Severity, d.Subject))];

    private static List<InMemoryPackageSource> Canonical(IEnumerable<InMemoryPackageSource> sources, out List<IReadOnlyDictionary<string, byte[]>> files)
    {
        var packed = new List<InMemoryPackageSource>();
        files = [];
        foreach (var source in sources)
        {
            var result = Tool.Canonicaliser.Canonicalise(source);
            Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Message)));
            var copy = new InMemoryPackageSource();
            foreach (var (path, bytes) in result.Files)
            {
                copy.Add(path, bytes);
            }

            packed.Add(copy);
            files.Add(result.Files);
        }

        return packed;
    }

    private static readonly ConcurrentDictionary<string, int> Seen = new();

    private static void Count(string key) => Seen.AddOrUpdate(key, 1, (_, n) => n + 1);

    // ---- the properties ------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// **Validates: Requirements R20.1, R20.2, R20.3, R20.4, R20.5**
    /// A chronology in which every window is valid and every successor revision starts strictly after every supported predecessor revision is accepted, with any positive margin
    /// (one millisecond included) and with other installed revisions that overlap anything. The result is the same for every spelling of the instants, in the canonical files
    /// that the canonicaliser writes, and for every order of the sources.
    /// </summary>
    [Fact]
    public void Property_7_valid_chronologies_are_accepted_whatever_the_order_the_spelling_and_the_canonical_rewrite()
    {
        // Feature: stadens-fall, Property 7: Case chronology validation
        Gen.Select(Gen.Int, Gen.Int, Gen.Int, (seed, spellSeed, orderSeed) => (seed, spellSeed, orderSeed)).Sample(
            t =>
            {
                var model = BuildValid(new Random(t.seed));
                Assert.Empty(Oracle(model));

                var baseline = Validate(Sources(model, 0, t.spellSeed));
                Assert.Empty(ErrorCodes(baseline));
                var expected = Signature(baseline);

                foreach (var spelling in new[] { 1, 2 })
                {
                    var spelled = Validate(Sources(model, spelling, t.spellSeed));
                    Assert.Empty(ErrorCodes(spelled));
                    Assert.Equal(expected, Signature(spelled));
                }

                var random = new Random(t.orderSeed);
                var shuffled = Validate(Shuffled(Sources(model, 2, t.spellSeed), random));
                Assert.Equal(expected, Signature(shuffled));
                Assert.Equal(expected, Signature(Validate(Sources(model, 1, t.spellSeed).AsEnumerable().Reverse())));

                // Case windows in the canonical form that the canonicaliser writes: same bytes for every spelling, same result, and no format finding left.
                var zulu = Canonical(Sources(model, 1, t.spellSeed), out var zuluFiles);
                Canonical(Sources(model, 2, t.orderSeed), out var offsetFiles);
                for (var i = 0; i < zuluFiles.Count; i++)
                {
                    Assert.True(zuluFiles[i].Keys.SequenceEqual(offsetFiles[i].Keys));
                    Assert.All(zuluFiles[i], f => Assert.True(f.Value.AsSpan().SequenceEqual(offsetFiles[i][f.Key]), f.Key + " depends on the spelling"));
                }

                var canonical = Validate(Shuffled(zulu, random));
                Assert.Empty(ErrorCodes(canonical));
                Assert.DoesNotContain(canonical.Diagnostics, d => d.Code == DiagnosticCodes.FileNotCanonical);
                Assert.Equal(expected, Signature(canonical));

                Count("valid");
                if (model.Margins.Take(model.Cases.Count - 1).Contains(1))
                {
                    Count("margin-1-ms");
                }

                if (model.Cases.Any(c => c.Constrained.Count > 1))
                {
                    Count("several-supported-revisions");
                }

                if (model.Cases.Any(c => c.Revisions.Count > c.Constrained.Count))
                {
                    Count("unsupported-installed-revision");
                }

                if (model.Sequences.Count == 2)
                {
                    Count("appended-sequence");
                }

                if (model.NearTransition)
                {
                    Count("near-transition");
                }
            },
            iter: 200,
            print: t => $"seed={t.seed} spellSeed={t.spellSeed} orderSeed={t.orderSeed}\n" + Describe(BuildValid(new Random(t.seed))));

        foreach (var key in new[] { "margin-1-ms", "several-supported-revisions", "unsupported-installed-revision", "appended-sequence", "near-transition" })
        {
            Assert.True(Seen.ContainsKey(key), $"no generated chronology of the kind '{key}'");
        }
    }

    /// <summary>
    /// **Validates: Requirements R20.1, R20.2, R20.3, R20.5**
    /// One deliberate mistake in a valid chronology (an equal boundary, an overlap with any supported predecessor revision, a deadline that is not after the start, a missing window instant,
    /// a repeated entry or revision, an unordered, unavailable or shrunk list of supported revisions, a sequence revision that is not append-only) is reported with exactly the codes
    /// that the oracle derives, for every spelling and every order of the sources, and in the canonical rewrite of the same packages.
    /// </summary>
    [Fact]
    public void Property_7_a_broken_chronology_is_rejected_with_the_codes_of_the_contract_whatever_the_order_and_the_spelling()
    {
        // Feature: stadens-fall, Property 7: Case chronology validation
        Gen.Select(Gen.Int, Gen.Int[0, Mutations.Length - 1], Gen.Int, Gen.Int, (seed, mutation, mutationSeed, spellSeed) => (seed, mutation, mutationSeed, spellSeed)).Sample(
            t => { _ = CheckMutated(t.seed, t.mutation, t.mutationSeed, t.spellSeed); }, // an action: a mutation that does not apply is not a failure
            iter: 500,
            print: t => $"seed={t.seed} mutation={Mutations[t.mutation]} mutationSeed={t.mutationSeed} spellSeed={t.spellSeed}\n{DescribeMutated(t.seed, t.mutation, t.mutationSeed)}");

        // Fixed scenarios that always run beside the random ones: every mutation is exercised on at least three models to which it applies,
        // whatever the random seed of the sample was (the coverage never depends on chance).
        foreach (var mutation in Enumerable.Range(1, Mutations.Length - 1))
        {
            var applied = 0;
            for (var seed = 0; applied < 3 && seed < 5000; seed++)
            {
                applied += CheckMutated(seed, mutation, seed * 7, seed * 13) ? 1 : 0;
            }

            Assert.True(applied >= 3, $"the mutation {Mutations[mutation]} applied to only {applied} of the first 5000 models");
        }
    }

    /// <summary>One generated model with one mutation: the validator must report exactly what the oracle derives. Returns whether the mutation applied to the model.</summary>
    private static bool CheckMutated(int seed, int mutationIndex, int mutationSeed, int spellSeed)
    {
        var model = BuildValid(new Random(seed));
        var mutation = Mutations[mutationIndex];
        var intended = Apply(model, mutation, new Random(mutationSeed));
        var expected = Oracle(model);
        if (intended is not null)
        {
            Assert.Contains(intended, expected);
        }
        else if (mutation == Mutation.None)
        {
            Assert.Empty(expected);
        }

        foreach (var spelling in new[] { 0, 1, 2 })
        {
            var result = Validate(Sources(model, spelling, spellSeed));
            Assert.Equal(expected, ErrorCodes(result));
        }

        var random = new Random(mutationSeed);
        var forward = Validate(Sources(model, 2, spellSeed));
        var shuffled = Validate(Shuffled(Sources(model, 1, spellSeed), random));
        Assert.Equal(Signature(forward), Signature(shuffled));
        Assert.Equal(expected, ErrorCodes(shuffled));

        var canonical = Validate(Canonical(Sources(model, 1, spellSeed), out _));
        Assert.Equal(expected, ErrorCodes(canonical));
        Assert.Equal(Signature(forward), Signature(canonical));
        return intended is not null;
    }

    private static string DescribeMutated(int seed, int mutation, int mutationSeed)
    {
        var model = BuildValid(new Random(seed));
        var intended = Apply(model, Mutations[mutation], new Random(mutationSeed));
        return $"intended {intended ?? "(not applicable)"}, oracle {string.Join(",", Oracle(model))}\n{Describe(model)}";
    }

    /// <summary>
    /// **Validates: Requirements R20.3, R20.4, R20.5**
    /// The boundary itself: for a successor that starts exactly at, one millisecond before, and one millisecond after the deadline of one supported predecessor revision, the validator
    /// rejects the first two and accepts the third, with the exact-time spelling of the instants irrelevant.
    /// </summary>
    [Fact]
    public void Property_7_a_successor_must_start_strictly_after_the_deadline_of_every_supported_predecessor_revision_to_the_millisecond()
    {
        // Feature: stadens-fall, Property 7: Case chronology validation
        Gen.Select(StockholmOracle.InstantGen.Where(ms => ms > StockholmOracle.PlayableStart + (400 * Day) && ms < StockholmOracle.PlayableEnd - (400 * Day)), Gen.Int[-1, 1], Gen.Int[1, 3], Gen.Int[1, 3], Gen.Int, Gen.Int[0, 2],
            (deadline, offset, predecessorRevisions, successorRevisions, which, spelling) => (deadline, offset, predecessorRevisions, successorRevisions, which, spelling)).Sample(
            t =>
            {
                var model = new Model();
                var first = new CaseModel(0);
                var second = new CaseModel(1);
                var r = new Random(t.which);
                var pick = r.Next(1, t.predecessorRevisions + 1);
                var successorPick = r.Next(1, t.successorRevisions + 1);
                for (var rev = 1; rev <= t.predecessorRevisions; rev++)
                {
                    // The picked predecessor revision ends at the generated instant, the others strictly earlier.
                    first.Revisions[rev] = new Window(t.deadline - (30 * Day), rev == pick ? t.deadline : t.deadline - (r.Next(1, 20) * Day));
                }

                for (var rev = 1; rev <= t.successorRevisions; rev++)
                {
                    // The picked successor revision starts at deadline + offset milliseconds, the others well after.
                    second.Revisions[rev] = new Window(rev == successorPick ? t.deadline + t.offset : t.deadline + (r.Next(1, 20) * Day), t.deadline + (40 * Day));
                }

                model.Cases.Add(first);
                model.Cases.Add(second);
                model.Sequences.Add(new SequenceModel(1, 1,
                [
                    new EntryModel(0, Enumerable.Range(1, t.predecessorRevisions).ToList()),
                    new EntryModel(1, Enumerable.Range(1, t.successorRevisions).ToList()),
                ]));

                var result = Validate(Sources(model, t.spelling, t.which));
                var errors = ErrorCodes(result);
                if (t.offset > 0)
                {
                    Assert.Empty(errors);
                }
                else
                {
                    Assert.Equal([DiagnosticCodes.HistSuccessorNotAfterPredecessor], errors);
                }

                Count(t.offset switch { < 0 => "boundary.before", 0 => "boundary.equal", _ => "boundary.after-1ms" });
            },
            iter: 300,
            print: t => $"deadline={t.deadline} ({StockholmOracle.Canonical(t.deadline)}) offsetMs={t.offset} predecessorRevisions={t.predecessorRevisions} successorRevisions={t.successorRevisions} which={t.which} spelling={t.spelling}");

        foreach (var key in new[] { "boundary.before", "boundary.equal", "boundary.after-1ms" })
        {
            Assert.True(Seen.ContainsKey(key), key);
        }
    }
}
