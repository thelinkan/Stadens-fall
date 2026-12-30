using System.Reflection;
using System.Text;
using CsCheck;
using StadensFall.Content.Locking;
using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using Xunit;
using static StadensFall.TestSupport.Archive.ArchiveFixture;

namespace StadensFall.Content.Tests;

/// <summary>
/// Task 2.25, Property 9 (archive filtering and availability, requirements R28.1, R28.4, R28.5, R28.6, R28.7, R28.10) and the generated part of the Property 8 retest with real
/// archive search results (R22.2, R28.8, R28.9). Nothing is mocked: the archive set is resolved by the real <see cref="ArchiveSetResolver"/>, the lock is created by the real
/// <see cref="ContentLockFactory"/> (over the same scenario packages as <see cref="ContentLockArchiveIsolationPropertyTests"/>), and every answer comes from the real <see cref="PoliceArchive"/>.
/// <para>
/// <b>Method.</b> A property takes one integer seed and builds a scenario from it: generated authored files (identity, title, text with a fictional date, an availability rule that is
/// none, a date before, at or after the Case start, a permission for this, another or no earlier Case with the spoiler validation passed for any subset of Cases, and a required
/// access), two Cases (the second starts later), several career timeline revisions with played-case records (the same key occurs in several revisions with different texts),
/// generated world times (including the exact boundaries of every rule), the four permission views and generated search texts. The expected answer is computed by an <b>oracle that is
/// written from R28 and design section 7</b> (<see cref="Permitted"/>, <see cref="ExpectedSet"/>), not from <see cref="PoliceArchive"/>. Every search (null, empty and non-empty text) and every
/// opening of every id (files in and out of the archive set, ids of every timeline, unknown ids and ids of the wrong source) is compared exactly with the oracle.
/// </para>
/// <para>
/// <b>Teeth.</b> The same check is run against deliberately wrong archives and locks (an archive that offers every installed file, one that ignores authorisation, the timeline or the
/// time, a resolver that ignores the spoiler validation, the Case start or the explicit rule). Each must be reported on at least one generated scenario, while the real archive passes all of them.
/// </para>
/// <para>
/// Scope: Property 45 (permission and time changes between calls, no caching) is task 2.26. The content-level guarantee that a played-case record holds no protected truth (R28.4)
/// belongs to the transition that creates it (task 4.17). Here R28.4 is checked structurally on what the archive exposes.
/// </para>
/// </summary>
public sealed class ArchiveFilteringPropertyTests
{
    private const int Iterations = 120;

    // The first generated Case is the mystery of the scenario packages, so that its lock is created by the real factory and reopened by the real locked validation (Owner decision 7, 2026-12-30).
    private static readonly AuthoredId CaseA = Case1;
    private static readonly AuthoredId CaseB = Id("test:mystery/gen-b");
    private static readonly AuthoredId CaseC = Id("test:mystery/gen-c");
    private static readonly AuthoredId[] CasePool = [CaseA, CaseB, CaseC];

    private static readonly string[] Words = ["Inbrott", "Brand", "Försvinnande", "Misshandel", "Bilstöld", "Vittnesmål"];
    private static readonly string[] Keys = ["slutrapport", "förhör", "pm"];

    private static readonly AuthoredId[][] Holdings = [[], [RestrictedAccess], [OtherAccess], [RestrictedAccess, OtherAccess]];
    private static readonly PermissionView[] Views = [.. Holdings.Select(h => new PermissionView(h))];

    // ==== the scenario ===========================================================================================================================

    private sealed record CaseRef(AuthoredId Id, WorldInstant Start);

    private sealed record Scenario(IReadOnlyList<AuthoredHistoricalFile> Files, CaseRef First, CaseRef Second, IReadOnlyList<CareerTimeline> Timelines, int Current, int Seed)
    {
        public CareerTimeline Timeline => Timelines[Current];
    }

    private sealed record Ctx(
        IReadOnlyList<AuthoredHistoricalFile> Files,
        CaseRef Case,
        CareerTimeline Timeline,
        IReadOnlyList<ArchiveEntryId> Ids,
        IReadOnlyList<WorldInstant> Nows,
        IReadOnlyList<string?> Queries);

    private static AuthoredId? AccessOf(Random r) => r.Next(3) switch { 0 => RestrictedAccess, 1 => OtherAccess, _ => null };

    private static List<AuthoredId> Subset(Random r) => [.. CasePool.Where(_ => r.Next(2) == 0)];

    /// <summary>
    /// The availability of a generated file. The spoiler validation names, for a random subset of the Cases, either the digest of exactly this content revision or (one in four)
    /// the digest of another revision of the same file, which must never admit it (Owner decision 1, 2026-12-30).
    /// </summary>
    private static ArchiveAvailability GenAvailability(Random r, WorldInstant s1, WorldInstant s2, AuthoredId id, string title, string text, string? context)
    {
        WorldInstant? visible = r.Next(10) < 4
            ? null
            : new WorldInstant(Math.Max(0, (r.Next(2) == 0 ? s1.Milliseconds : s2.Milliseconds) + (r.Next(-3, 4) * 1000)));
        var permitted = Subset(r);
        var current = AuthoredHistoricalFile.ComputeContentDigest(id, title, text, context);
        var stale = AuthoredHistoricalFile.ComputeContentDigest(id, title, text + " (tidigare version)", context);
        var validated = Subset(r).Select(c => new ValidatedRevision(c, r.Next(4) == 0 ? stale : current));
        return new ArchiveAvailability(visible, permitted, new SpoilerValidationRef(validated));
    }

    private static AuthoredHistoricalFile GenFile(Random r, string prefix, int index, WorldInstant s1, WorldInstant s2)
    {
        var year = 1960 + r.Next(60);
        var id = Id($"test:archive/{prefix}-{index}");
        var title = $"{Words[r.Next(Words.Length)]} {year}";
        var text = $"Akt {index}. Daterad {year}-0{1 + r.Next(9)}-1{r.Next(10)}. Löpnummer {r.Next()}.";
        var context = r.Next(2) == 0 ? null : $"Sammanhang {index}";
        var availability = GenAvailability(r, s1, s2, id, title, text, context);
        var access = AccessOf(r);
        return new AuthoredHistoricalFile(id, title, text, availability, access, context);
    }

    private static List<CareerTimeline> GenTimelines(Random r)
    {
        var revisions = Enumerable.Range(1, 3).Where(_ => r.Next(3) > 0).ToList();
        if (revisions.Count == 0)
        {
            revisions.Add(1);
        }

        var timelines = new List<CareerTimeline>();
        foreach (var rev in revisions)
        {
            var revision = new TimelineRevision(rev);
            var used = new HashSet<string>();
            var records = new List<PlayedCaseRecord>();
            var count = r.Next(4);
            for (var i = 0; i < count; i++)
            {
                var played = r.Next(2) == 0 ? CaseA : CaseB;
                var key = Keys[r.Next(Keys.Length)];
                if (used.Add(played.Value + "#" + key))
                {
                    records.Add(new PlayedCaseRecord(key, revision, played, $"Slutrapport {r.Next(3)}", $"Revision {rev}, text {r.Next()}.", new WorldInstant(r.Next(0, 120_000)), AccessOf(r)));
                }
            }

            timelines.Add(new CareerTimeline(revision, records));
        }

        return timelines;
    }

    private static Scenario ScenarioOf(int seed)
    {
        var r = new Random(seed);
        var s1 = new WorldInstant(50_000 + (r.Next(10) * 1000));
        var s2 = new WorldInstant(s1.Milliseconds + ((1 + r.Next(10)) * 1000));
        var files = Enumerable.Range(0, r.Next(9)).Select(i => GenFile(r, "gen", i, s1, s2)).ToList();
        var timelines = GenTimelines(r);
        return new Scenario(files, new CaseRef(CaseA, s1), new CaseRef(CaseB, s2), timelines, r.Next(timelines.Count), seed);
    }

    private static Ctx CtxOf(Scenario s, IReadOnlyList<AuthoredHistoricalFile> files, CaseRef theCase, IEnumerable<AuthoredId> everFileIds)
    {
        var ids = new List<ArchiveEntryId>();
        foreach (var id in everFileIds.Concat(files.Select(f => f.Id)).Distinct())
        {
            ids.Add(ArchiveEntryId.Authored(id));
            ids.Add(new ArchiveEntryId(ArchiveSource.PlayedCaseRecord, id.Value));
        }

        var records = s.Timelines.SelectMany(t => t.Records).ToList();
        ids.AddRange(records.Select(rec => rec.EntryId));
        ids.AddRange(records.Select(rec => new ArchiveEntryId(ArchiveSource.AuthoredHistoricalFile, rec.EntryId.Value)));
        ids.Add(ArchiveEntryId.Authored(Id("test:archive/unknown")));
        ids.Add(new ArchiveEntryId(ArchiveSource.PlayedCaseRecord, "test:archive/unknown#x"));

        var times = new SortedSet<long> { 0, s.First.Start.Milliseconds - 1, s.First.Start.Milliseconds, s.Second.Start.Milliseconds, 200_000 };
        foreach (var visible in files.Select(f => f.Availability.VisibleFrom).Where(v => v is not null))
        {
            times.Add(Math.Max(0, visible!.Value.Milliseconds - 1));
            times.Add(visible.Value.Milliseconds);
        }

        foreach (var rec in records)
        {
            times.Add(Math.Max(0, rec.RecordedAt.Milliseconds - 1));
            times.Add(rec.RecordedAt.Milliseconds);
        }

        var step = (times.Count + 15) / 16;
        var nows = times.Where((_, i) => i % step == 0).Select(t => new WorldInstant(t)).ToList();

        var queries = new List<string?> { null, string.Empty, "zzz", "inbrott", "BRAND" };
        queries.AddRange(files.Select(f => f.Title).Distinct().Take(3));
        queries.AddRange(records.Select(rec => rec.Title).Distinct().Take(1));
        return new Ctx(files, theCase, s.Timeline, ids.Distinct().ToList(), nows, queries);
    }

    // ==== the oracle (written from R28 and design section 7, not from PoliceArchive) =========================================================

    private sealed record Doc(string Title, string Text, string? Context);

    /// <summary>R28.6, R28.7, R28.10: a file is in the archive set of a Case only through an explicit rule. Returns the admission, or <c>null</c> when it is not admitted.</summary>
    private static ArchiveAdmission? Admission(AuthoredHistoricalFile f, CaseRef c)
    {
        var a = f.Availability;
        if (a.VisibleFrom is { } from && c.Start.Milliseconds >= from.Milliseconds)
        {
            return ArchiveAdmission.LaterCaseRule;
        }

        if (a.EarlierCasesPermitted.Contains(c.Id) && a.Validation.Validated.Any(v => v.Case == c.Id && v.ContentDigest == f.ContentDigest))
        {
            return ArchiveAdmission.EarlierCasePermission;
        }

        return null;
    }

    private static List<LockedArchiveEntry> ExpectedSet(IEnumerable<AuthoredHistoricalFile> files, CaseRef c) =>
    [
        .. files.Select(f => (File: f, Admission: Admission(f, c)))
            .Where(x => x.Admission is not null)
            .OrderBy(x => x.File.Id.Value, StringComparer.Ordinal)
            .Select(x => new LockedArchiveEntry(x.File.Id, x.File.Digest, x.Admission!.Value)),
    ];

    /// <summary>R28.1, R28.5, R28.13: everything the Player may see at this moment. Case, date and access, and only records of the current timeline.</summary>
    private static Dictionary<ArchiveEntryId, Doc> Permitted(IEnumerable<AuthoredHistoricalFile> files, CaseRef c, CareerTimeline timeline, WorldInstant now, AuthoredId[] held)
    {
        var result = new Dictionary<ArchiveEntryId, Doc>();
        foreach (var f in files)
        {
            var admission = Admission(f, c);
            var dateOk = admission switch
            {
                ArchiveAdmission.LaterCaseRule => now.Milliseconds >= f.Availability.VisibleFrom!.Value.Milliseconds,
                ArchiveAdmission.EarlierCasePermission => true,
                _ => false,
            };
            if (dateOk && (f.RequiredAccess is null || held.Contains(f.RequiredAccess)))
            {
                result[ArchiveEntryId.Authored(f.Id)] = new Doc(f.Title, f.Text, f.ContextText);
            }
        }

        foreach (var rec in timeline.Records)
        {
            if (rec.RecordedAt.Milliseconds <= now.Milliseconds && (rec.RequiredAccess is null || held.Contains(rec.RequiredAccess)))
            {
                result[rec.EntryId] = new Doc(rec.Title, rec.Text, null);
            }
        }

        return result;
    }

    // ==== comparing an archive with the oracle ===================================================================================================

    /// <summary>
    /// The lock of the Case that <paramref name="set"/> was resolved for: the lock's mystery is the Case identity (Owner decision 7, 2026-12-30), so a set for another Case would be
    /// refused here.
    /// </summary>
    private static ContentLock LockFor(ResolvedArchiveSet set)
    {
        if (set.ForCase != CaseA)
        {
            // another Case than the one that the scenario packages define: the lock names that Case as its mystery, over a single package
            return ContentLock.Create([new LockedPackage(Id("pkg:a"), 1, new string('a', 64))], null, new LockedMystery(set.ForCase, Id("pkg:a"), 1), null, null, null, set, 2, "2026f");
        }

        // the first Case is the mystery of the scenario packages: the real factory creates the lock, and it can be reopened by the real locked validation
        var created = ContentLockFactory.Create(
            FixtureValidation.Validator(),
            [.. ContentLockArchiveIsolationPropertyTests.BasePackages.Value],
            ContentLockArchiveIsolationPropertyTests.Request(),
            archiveEntries: set);
        Assert.True(created.Succeeded, string.Join("\n", created.Diagnostics.Select(d => d.Code + " " + d.Message)));
        return created.Lock!;
    }

    private static IOrderedEnumerable<ArchiveHit> Sorted(IEnumerable<ArchiveHit> hits) => hits.OrderBy(h => h.Id.Source).ThenBy(h => h.Id.Value, StringComparer.Ordinal);

    private static string? Check(IPoliceArchive archive, ContentLock lk, Ctx c)
    {
        if (!lk.ArchiveEntries.SequenceEqual(ExpectedSet(c.Files, c.Case)))
        {
            return "the resolved archive set of the lock differs from the oracle: " + string.Join(", ", lk.ArchiveEntries.Select(e => $"{e.Entry}/{e.Admission}"));
        }

        for (var v = 0; v < Views.Length; v++)
        {
            foreach (var now in c.Nows)
            {
                var expected = Permitted(c.Files, c.Case, c.Timeline, now, Holdings[v]);
                foreach (var q in c.Queries)
                {
                    var got = Sorted(archive.Search(new ArchiveQuery(q), lk, c.Timeline, now, Views[v]).Hits).ToList();
                    var want = Sorted(expected
                        .Where(kv => string.IsNullOrEmpty(q) || kv.Value.Title.Contains(q, StringComparison.OrdinalIgnoreCase))
                        .Select(kv => new ArchiveHit(kv.Key, kv.Value.Title))).ToList();
                    if (got.Select(h => h.Id).Distinct().Count() != got.Count || !got.SequenceEqual(want))
                    {
                        return $"search '{q}' at {now.Milliseconds} with view {v}: got [{string.Join("; ", got.Select(h => h.Id))}] but expected [{string.Join("; ", want.Select(h => h.Id))}]";
                    }
                }

                foreach (var id in c.Ids)
                {
                    var doc = archive.Open(id, lk, c.Timeline, now, Views[v]);
                    var has = expected.TryGetValue(id, out var wanted);
                    if (doc is null != !has
                        || (doc is not null && (!doc.Id.Equals(id) || doc.Title != wanted!.Title || doc.Text != wanted.Text || doc.ContextText != wanted.Context)))
                    {
                        return $"open {id} at {now.Milliseconds} with view {v}: {(doc is null ? "null" : "a document")} but the oracle expects {(has ? "a document" : "null")}";
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Everything that a consumer can observe from the archive under one lock, as one text.</summary>
    private static string Observe(IPoliceArchive archive, ContentLock lk, Ctx c)
    {
        var text = new StringBuilder("set ").AppendJoin(',', lk.ArchiveEntries.Select(e => $"{e.Entry}@{e.Digest}:{e.Admission}"));
        for (var v = 0; v < Views.Length; v++)
        {
            foreach (var now in c.Nows)
            {
                text.Append("\nS ").Append(v).Append(' ').Append(now.Milliseconds).Append(' ');
                text.AppendJoin(';', archive.Search(new ArchiveQuery(), lk, c.Timeline, now, Views[v]).Hits.Select(h => h.Id + "=" + h.Title));
                foreach (var id in c.Ids)
                {
                    var doc = archive.Open(id, lk, c.Timeline, now, Views[v]);
                    text.Append(" {").Append(id.Value).Append(doc is null ? "-" : "=" + doc.Title + "/" + doc.Text + "/" + doc.ContextText).Append('}');
                }
            }
        }

        return text.ToString();
    }

    private static ArchiveContentStore ShuffledStore(IEnumerable<AuthoredHistoricalFile> files, int seed)
    {
        var list = files.ToList();
        var r = new Random(seed);
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = r.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }

        var store = new ArchiveContentStore();
        foreach (var file in list)
        {
            store.Install(file);
        }

        return store;
    }

    // ==== Property 9: filtering and availability =================================================================================================

    private static string? CheckFiltering(Scenario s)
    {
        var store = ShuffledStore(s.Files, s.Seed);
        var lk = LockFor(ArchiveSetResolver.Resolve(store.Current, s.First.Id, s.First.Start));
        var ctx = CtxOf(s, s.Files, s.First, s.Files.Select(f => f.Id));
        var archive = new PoliceArchive(store);
        if (Check(archive, lk, ctx) is { } problem)
        {
            return problem;
        }

        // order carries no meaning: another installation order and another record order give the same lock and exactly the same answers
        var other = ShuffledStore(s.Files, s.Seed + 1);
        var reversed = new CareerTimeline(s.Timeline.Revision, Enumerable.Reverse(s.Timeline.Records));
        var lk2 = LockFor(ArchiveSetResolver.Resolve(other.Current, s.First.Id, s.First.Start));
        if (!lk2.Equals(lk))
        {
            return "the lock depends on the installation order";
        }

        var reorderedCtx = ctx with { Timeline = reversed };
        return Observe(new PoliceArchive(other), lk2, reorderedCtx) != Observe(archive, lk, ctx) ? "the answers depend on the installation order or on the order of the records" : null;
    }

    /// <summary>
    /// Feature: stadens-fall, Property 9: Archive filtering and availability.
    /// **Validates: Requirements R28.1, R28.4, R28.5, R28.6, R28.7, R28.10**
    /// For generated files, availability rules, Case, world date, permission and career timelines, every search and opening returns exactly the entries that the oracle permits.
    /// </summary>
    [Fact]
    public void Property_9_search_and_open_return_exactly_the_entries_that_the_availability_rules_permit()
    {
        Gen.Int.Sample(seed => CheckFiltering(ScenarioOf(seed)) is null, iter: Iterations, print: seed => $"seed {seed} => {CheckFiltering(ScenarioOf(seed))}");
    }

    // ==== Property 8 retest with generated archive content, and R28.10 (a later Case recomputes the set) ===================================

    private static string? CheckIsolationAndLaterCase(Scenario s)
    {
        var r = new Random(s.Seed ^ 0x5A5A);
        var store = ShuffledStore(s.Files, s.Seed);
        var archive = new PoliceArchive(store);
        var lock1 = LockFor(ArchiveSetResolver.Resolve(store.Current, s.First.Id, s.First.Start));
        var ever = s.Files.Select(f => f.Id).ToList();
        var ctx1 = CtxOf(s, s.Files, s.First, ever);
        var before = Observe(archive, lock1, ctx1);

        // generated installations after the lock: corrections (also of locked files, with other rules), new files, removal of unlocked files, a reinstallation
        var locked = lock1.ArchiveEntries.Select(e => e.Entry).ToHashSet();
        var operations = 1 + r.Next(6);
        for (var k = 0; k < operations; k++)
        {
            switch (r.Next(5))
            {
                case 0 when store.Current.Count > 0:
                    var f = store.Current[r.Next(store.Current.Count)];
                    var correctedText = f.Text + $" Rättad {k}.";
                    store.Install(new AuthoredHistoricalFile(f.Id, f.Title, correctedText, GenAvailability(r, s.First.Start, s.Second.Start, f.Id, f.Title, correctedText, f.ContextText), f.RequiredAccess, f.ContextText));
                    break;
                case 1:
                    var added = GenFile(r, "late", k, s.First.Start, s.Second.Start);
                    ever.Add(added.Id);
                    store.Install(added);
                    break;
                case 2:
                    var unlocked = store.Current.Where(x => !locked.Contains(x.Id)).ToList();
                    if (unlocked.Count > 0)
                    {
                        store.Remove(unlocked[r.Next(unlocked.Count)].Id);
                    }

                    break;
                case 3:
                    foreach (var file in store.Current.ToList())
                    {
                        store.Install(file);
                    }

                    break;
                default:
                    var shadowId = Id($"test:archive/skugga-{k}");
                    var shadowTitle = s.Files.Count > 0 ? s.Files[0].Title : "Brand 2003";
                    var shadow = new AuthoredHistoricalFile(shadowId, shadowTitle, "En akt med samma rubrik.", GenAvailability(r, s.First.Start, s.Second.Start, shadowId, shadowTitle, "En akt med samma rubrik.", null));
                    ever.Add(shadow.Id);
                    store.Install(shadow);
                    break;
            }
        }

        if (Observe(archive, lock1, ctx1) != before)
        {
            return "the answers under the first lock changed after the installations";
        }

        var reopened = ContentLockArchiveIsolationPropertyTests.Open(lock1);
        if (!reopened.ArchiveEntries.SequenceEqual(lock1.ArchiveEntries) || archive.MissingEntries(lock1).Count != 0)
        {
            return "the resolved archive set or the availability of the locked revisions changed";
        }

        if (Check(archive, lock1, ctx1) is { } p1)
        {
            return "first lock, after the installations: " + p1;
        }

        // a Case that is locked afterwards resolves its set from the rules of the current revisions (R28.10), and the first lock is still unchanged
        var current = store.Current;
        var lock2 = LockFor(ArchiveSetResolver.Resolve(current, s.Second.Id, s.Second.Start));
        if (Check(archive, lock2, CtxOf(s, current, s.Second, ever)) is { } p2)
        {
            return "later Case: " + p2;
        }

        return Observe(archive, lock1, ctx1) != before ? "the first lock changed when a later Case was locked" : null;
    }

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation (archive part, generated archive content), retest with real search results in task 2.25.
    /// **Validates: Requirements R22.2, R28.8, R28.9, R28.10**
    /// For generated archive content, correcting, adding, removing unlocked content and reinstalling after the lock never changes the resolved archive set or any search result or opened
    /// document under the lock, and a Case that is locked afterwards resolves exactly what the rules admit among the current revisions.
    /// </summary>
    [Fact]
    public void Property_8_generated_archive_content_changes_after_the_lock_never_change_the_answers_and_a_later_case_follows_the_rules()
    {
        Gen.Int.Sample(seed => CheckIsolationAndLaterCase(ScenarioOf(seed)) is null, iter: Iterations, print: seed => $"seed {seed} => {CheckIsolationAndLaterCase(ScenarioOf(seed))}");
    }

    // ==== fixed examples =========================================================================================================================

    private enum VisibleKind
    {
        None,
        Before,
        AtStart,
        After,
    }

    /// <summary>One file for each combination of date rule, earlier-Case permission and passed validation, for the first Case.</summary>
    private static Scenario MatrixScenario(out Dictionary<string, AuthoredHistoricalFile> byName)
    {
        var s1 = new WorldInstant(60_000);
        var s2 = new WorldInstant(70_000);
        byName = [];
        foreach (var kind in Enum.GetValues<VisibleKind>())
        {
            foreach (var permitted in new[] { false, true })
            {
                foreach (var validated in new[] { false, true })
                {
                    WorldInstant? visible = kind switch
                    {
                        VisibleKind.Before => new WorldInstant(s1.Milliseconds - 5_000),
                        VisibleKind.AtStart => s1,
                        VisibleKind.After => new WorldInstant(s1.Milliseconds + 1_000),
                        _ => null,
                    };
                    var name = $"{kind}-{(permitted ? "permitted" : "notpermitted")}-{(validated ? "validated" : "unvalidated")}";
                    var matrixId = Id($"test:archive/matrix-{name.ToLowerInvariant()}");
                    var validation = validated ? ValidatedFor(CaseA, matrixId, $"Akt {name}", "Daterad 1985.") : SpoilerValidationRef.None;
                    byName[name] = new AuthoredHistoricalFile(
                        matrixId,
                        $"Akt {name}",
                        "Daterad 1985.",
                        new ArchiveAvailability(visible, permitted ? [CaseA] : [], validation));
                }
            }
        }

        return new Scenario([.. byName.Values], new CaseRef(CaseA, s1), new CaseRef(CaseB, s2), [EmptyTimeline(), TimelineAfterCase1()], 1, 7);
    }

    [Fact]
    public void Fixed_matrix_admits_a_file_only_through_an_explicit_rule()
    {
        var s = MatrixScenario(out var files);
        var set = ArchiveSetResolver.Resolve(files.Values, CaseA, s.First.Start).Select(e => e.Entry).ToHashSet();

        // a date rule that the Case start meets admits the file whatever its permission (8 files); without a date rule, or with one that starts after the Case,
        // only a permission together with a passed validation admits it (2 files); nothing else is admitted, however old its text says it is
        var expected = files.Where(kv => kv.Key.StartsWith("Before", StringComparison.Ordinal) || kv.Key.StartsWith("AtStart", StringComparison.Ordinal)
            || kv.Key.EndsWith("-permitted-validated", StringComparison.Ordinal)).Select(kv => kv.Value.Id).ToHashSet();
        Assert.Equal(10, expected.Count);
        Assert.True(expected.SetEquals(set), "admitted: " + string.Join(", ", set));
        Assert.DoesNotContain(files["None-notpermitted-unvalidated"].Id, set);
        Assert.DoesNotContain(files["None-permitted-unvalidated"].Id, set);
        Assert.DoesNotContain(files["After-notpermitted-validated"].Id, set);
        Assert.Contains(files["After-permitted-validated"].Id, set);

        Assert.Null(CheckFiltering(s));
        Assert.Null(CheckIsolationAndLaterCase(s));
    }

    [Fact]
    public void Fixed_played_records_come_only_from_the_current_timeline_and_not_before_they_were_recorded()
    {
        var lk = LockFor(SetForCase1());
        var archive = new PoliceArchive(Store());
        var id = Played(Revision2).EntryId;
        var recordedAt = Played(Revision2).RecordedAt;

        Assert.Null(archive.Open(id, lk, EmptyTimeline(), new WorldInstant(5_000_000), PermissionView.None));
        Assert.Null(archive.Open(id, lk, TimelineAfterCase1(), new WorldInstant(recordedAt.Milliseconds - 1), PermissionView.None));
        Assert.NotNull(archive.Open(id, lk, TimelineAfterCase1(), recordedAt, PermissionView.None));
        Assert.DoesNotContain(archive.Search(new ArchiveQuery(), lk, EmptyTimeline(), new WorldInstant(5_000_000), PermissionView.None).Hits, h => h.Id.Source == ArchiveSource.PlayedCaseRecord);

        // the same key in two revisions: each timeline gives only its own text
        var rev1 = new CareerTimeline(Revision1, [Played(Revision1, recordedAt: new WorldInstant(10))]);
        var rev2 = new CareerTimeline(Revision2, [new PlayedCaseRecord("slutrapport", Revision2, Case1, "Slutrapport, ärende 1", "Text av revision 2.", new WorldInstant(10))]);
        Assert.Equal(Played(Revision1).Text, archive.Open(id, lk, rev1, new WorldInstant(10), PermissionView.None)!.Text);
        Assert.Equal("Text av revision 2.", archive.Open(id, lk, rev2, new WorldInstant(10), PermissionView.None)!.Text);
    }

    [Fact]
    public void Archive_results_expose_only_identity_title_text_and_context_and_no_relevance_or_protected_truth()
    {
        static string[] Names(Type t) => [.. t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name).Order(StringComparer.Ordinal)];

        Assert.Equal(["Id", "Title"], Names(typeof(ArchiveHit)));
        Assert.Equal(["Hits"], Names(typeof(ArchiveSearchResult)));
        Assert.Equal(["ContextText", "Id", "Text", "Title"], Names(typeof(ArchiveDocument)));
        Assert.Equal(["Source", "Value"], Names(typeof(ArchiveEntryId)));
        Assert.Equal(["Text"], Names(typeof(ArchiveQuery)));
        Assert.Equal(["EntryId", "Key", "PlayedCase", "RecordedAt", "RequiredAccess", "Text", "Timeline", "Title"], Names(typeof(PlayedCaseRecord)));
    }

    // ==== teeth: the check reports deliberately wrong archives and locks =========================================================================

    private sealed class Tampered(IPoliceArchive inner, Func<CareerTimeline, CareerTimeline>? timeline = null, Func<WorldInstant, WorldInstant>? time = null, Func<PermissionView, PermissionView>? view = null) : IPoliceArchive
    {
        public ArchiveSearchResult Search(ArchiveQuery query, ContentLock contentLock, CareerTimeline t, WorldInstant now, PermissionView permissions) =>
            inner.Search(query, contentLock, timeline?.Invoke(t) ?? t, time?.Invoke(now) ?? now, view?.Invoke(permissions) ?? permissions);

        public ArchiveDocument? Open(ArchiveEntryId id, ContentLock contentLock, CareerTimeline t, WorldInstant now, PermissionView permissions) =>
            inner.Open(id, contentLock, timeline?.Invoke(t) ?? t, time?.Invoke(now) ?? now, view?.Invoke(permissions) ?? permissions);
    }

    /// <summary>An archive that also offers every installed file: availability by installation alone (R28.6).</summary>
    private sealed class OffersInstalled(PoliceArchive inner, ArchiveContentStore store) : IPoliceArchive
    {
        public ArchiveSearchResult Search(ArchiveQuery query, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions)
        {
            var real = inner.Search(query, contentLock, timeline, now, permissions);
            var extra = store.Current.Where(f => !real.Hits.Any(h => h.Id.Equals(f.EntryId)) && (string.IsNullOrEmpty(query.Text) || f.Title.Contains(query.Text, StringComparison.OrdinalIgnoreCase)))
                .Select(f => new ArchiveHit(f.EntryId, f.Title));
            return new ArchiveSearchResult([.. real.Hits, .. extra]);
        }

        public ArchiveDocument? Open(ArchiveEntryId id, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions) =>
            inner.Open(id, contentLock, timeline, now, permissions);
    }

    private enum WrongSet
    {
        InstallationAlone,
        IgnoresValidation,
        IgnoresCaseStart,
    }

    private static ResolvedArchiveSet WrongSetFor(WrongSet kind, IEnumerable<AuthoredHistoricalFile> files, CaseRef c)
    {
        var set = new List<LockedArchiveEntry>();
        foreach (var f in files)
        {
            var right = Admission(f, c);
            ArchiveAdmission? wrong = kind switch
            {
                WrongSet.InstallationAlone => right ?? ArchiveAdmission.EarlierCasePermission,
                WrongSet.IgnoresValidation => right ?? (f.Availability.EarlierCasesPermitted.Contains(c.Id) ? ArchiveAdmission.EarlierCasePermission : null),
                _ => right ?? (f.Availability.VisibleFrom is not null ? ArchiveAdmission.LaterCaseRule : null),
            };
            if (wrong is not null)
            {
                set.Add(new LockedArchiveEntry(f.Id, f.Digest, wrong.Value));
            }
        }

        return new ResolvedArchiveSet(c.Id, set);
    }

    [Fact]
    public void Teeth_the_check_reports_wrong_archives_and_wrong_locks_and_accepts_the_real_one()
    {
        var detected = new Dictionary<string, int>();
        void Detect(string name, bool found) => detected[name] = detected.GetValueOrDefault(name) + (found ? 1 : 0);

        for (var seed = 0; seed < 150; seed++)
        {
            var s = ScenarioOf(seed);
            var store = ShuffledStore(s.Files, seed);
            var real = new PoliceArchive(store);
            var lk = LockFor(ArchiveSetResolver.Resolve(store.Current, s.First.Id, s.First.Start));
            var ctx = CtxOf(s, s.Files, s.First, s.Files.Select(f => f.Id));
            Assert.Null(Check(real, lk, ctx));

            Detect("offers installed files", Check(new OffersInstalled(real, store), lk, ctx) is not null);
            Detect("ignores authorisation", Check(new Tampered(real, view: _ => new PermissionView([RestrictedAccess, OtherAccess])), lk, ctx) is not null);
            Detect("ignores the time", Check(new Tampered(real, time: _ => new WorldInstant(10_000_000)), lk, ctx) is not null);
            var wrongTimeline = s.Timelines.FirstOrDefault(t => t.Revision != s.Timeline.Revision);
            if (wrongTimeline is not null)
            {
                Detect("ignores the timeline", Check(new Tampered(real, timeline: _ => wrongTimeline), lk, ctx) is not null);
            }

            foreach (var kind in Enum.GetValues<WrongSet>())
            {
                Detect("wrong set: " + kind, Check(real, LockFor(WrongSetFor(kind, store.Current, s.First)), ctx) is not null);
            }
        }

        Assert.Equal(7, detected.Count);
        Assert.All(detected, kv => Assert.True(kv.Value > 0, $"the check never reported: {kv.Key}"));
    }
}
