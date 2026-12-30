using CsCheck;
using StadensFall.Application.Commands;
using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using Xunit;
using static StadensFall.TestSupport.Archive.ArchiveFixture;

namespace StadensFall.Application.Tests;

/// <summary>
/// Task 2.26, Property 45 (archive access is evaluated at the time of access; requirements R28.1, R28.13, R28.14, R28.15, R28.16), at contract level with the archive fixture of
/// task 2.23 extended with generated files and played-case records. Nothing is mocked: every answer comes from the real <see cref="PoliceArchive"/> under a real
/// <see cref="ContentLock"/>, and acquisitions go through the real <see cref="GameSession"/> command boundary and <see cref="InvestigationState"/>.
/// <para>
/// <b>Method.</b> A property takes one integer seed and builds a scenario from it: the fixture files plus generated files (a date rule at, before or after the Case start, an
/// earlier-Case permission with or without passed validation, a required access) and a career timeline with generated played-case records (several recording times and accesses).
/// A generated sequence of 30 interleaved steps then runs within the one lock: searches with several texts, openings (permitted, not admitted, unauthorised, unknown and wrong-source
/// ids), advances of the world time across every date and recording boundary, gain and loss of permissions (a new <see cref="PermissionView"/> for every call), and explicit
/// acquisitions through <see cref="AcquireArchiveRecord"/>. After every step the whole observable answer of the archive (every search text, every id) is compared exactly with an
/// <b>oracle written from R28 and design section 7</b> (<see cref="Expected"/>), never from <see cref="PoliceArchive"/>. This is what makes a stale or cached result visible: a search
/// after a permission loss must lack the entry, and after the permission returns must show it again. Earlier result objects are re-read and must be unchanged values (a change affects
/// only later calls), and every acquired record must stay equal to the snapshot taken when it was made, with its original archive identity and context (R28.14, R28.16).
/// </para>
/// <para>
/// The no-trace property compares the whole observable answer of an archive that holds an unauthorised entry with the answer of an archive in which that entry does not exist.
/// They must be equal: no hit, no title, no count and no placeholder (R28.15).
/// </para>
/// <para>
/// <b>Teeth.</b> The same checks run against test-only archives that cache results between calls, leak a placeholder for unauthorised entries, or evaluate permissions or time once
/// (at the first call, as at lock time) instead of at each call. Each is reported on at least one generated scenario, while the real archive passes every one.
/// </para>
/// <para>
/// Scope: played-case records created by the Case transition, and the integration with the career timeline, are task 4.21. Here played records are only those that the scenario supplies.
/// </para>
/// </summary>
public sealed class ArchiveAccessTimePropertyTests
{
    private const int Iterations = 120;
    private const int Steps = 30;

    private static readonly EntityId Station = EntityId.Authored(EntityKind.Building, Id("test:building/polisstationen"));

    private static readonly string[] Words = ["Inbrott", "Brand", "Försvinnande", "Misshandel", "Vittnesmål"];

    private static readonly AuthoredId[][] Holdings = [[], [RestrictedAccess], [OtherAccess], [RestrictedAccess, OtherAccess]];

    // ==== the scenario ===========================================================================================================================

    private sealed record Scenario(
        IReadOnlyList<AuthoredHistoricalFile> Files,
        CareerTimeline Timeline,
        IReadOnlyList<long> Times,
        IReadOnlyList<ArchiveEntryId> Ids,
        IReadOnlyList<string?> Queries,
        int Seed);

    private static AuthoredId? AccessOf(Random r) => r.Next(3) switch { 0 => RestrictedAccess, 1 => OtherAccess, _ => null };

    private static Scenario ScenarioOf(int seed)
    {
        var r = new Random(seed);
        var files = AllFiles().ToList();
        var extra = r.Next(5);
        long[] visibles = [0, 600_000, 1_000_000, 1_000_001, 2_000_000];
        for (var i = 0; i < extra; i++)
        {
            long? visible = r.Next(4) == 0 ? null : visibles[r.Next(visibles.Length)];
            var earlier = r.Next(2) == 0 ? new[] { Case1 } : [];
            var fileId = Id($"test:archive/p45-{i}");
            var title = $"{Words[r.Next(Words.Length)]} {1960 + r.Next(60)}";
            var text = $"Akt {i}. Löpnummer {r.Next()}.";
            var context = r.Next(2) == 0 ? null : $"Sammanhang {i}";

            // no validation, a validation of exactly this content revision, or a validation of another (earlier) revision of the same file
            var validation = r.Next(3) switch
            {
                0 => SpoilerValidationRef.None,
                1 => ValidatedFor(Case1, fileId, title, text, context),
                _ => ValidatedFor(Case1, fileId, title, "En tidigare version av akten.", context),
            };
            files.Add(new AuthoredHistoricalFile(
                fileId,
                title,
                text,
                new ArchiveAvailability(visible is null ? null : new WorldInstant(visible.Value), earlier, validation),
                AccessOf(r),
                context));
        }

        long[] recorded = [0, 1_200_000, 1_500_000, 3_000_000];
        var records = new List<PlayedCaseRecord>();
        for (var i = 0; i < r.Next(4); i++)
        {
            records.Add(new PlayedCaseRecord($"p45-{i}", Revision2, Case1, $"Slutrapport {r.Next(3)}", $"Text {r.Next()}.", new WorldInstant(recorded[r.Next(recorded.Length)]), AccessOf(r)));
        }

        if (r.Next(2) == 0)
        {
            records.Add(Played(Revision2, access: AccessOf(r)));
        }

        var timeline = new CareerTimeline(Revision2, records);

        var times = new SortedSet<long> { 0, Case1Start.Milliseconds - 1, Case1Start.Milliseconds, 6_000_000 };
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

        var ids = files.Select(f => f.EntryId).ToList();
        ids.AddRange(records.Select(rec => rec.EntryId));
        ids.Add(ArchiveEntryId.Authored(Id("test:archive/unknown")));
        ids.Add(new ArchiveEntryId(ArchiveSource.PlayedCaseRecord, "test:archive/unknown#x"));
        ids.Add(new ArchiveEntryId(ArchiveSource.PlayedCaseRecord, files[0].Id.Value));
        ids.AddRange(records.Select(rec => new ArchiveEntryId(ArchiveSource.AuthoredHistoricalFile, rec.EntryId.Value)));

        var queries = new List<string?> { null, string.Empty, "zzz", "inbrott", "AKT", "brand" };
        queries.AddRange(files.Select(f => f.Title).Distinct().Take(3));
        queries.AddRange(records.Select(rec => rec.Title).Distinct().Take(1));
        return new Scenario(files, timeline, [.. times], ids.Distinct().ToList(), queries, seed);
    }

    // ==== the oracle (written from R28 and design section 7, not from PoliceArchive) =========================================================

    private sealed record Doc(string Title, string Text, string? Context);

    /// <summary>
    /// Everything that the Player may see at this moment (R28.1, R28.13): a file is admitted to the first Case by a date rule that the Case start meets (and is then visible from
    /// that date on) or by an explicit earlier-Case permission with passed validation (R28.6, R28.7). Access is required where the entry demands it. Played records are visible from
    /// their recording time.
    /// </summary>
    private static Dictionary<ArchiveEntryId, Doc> Expected(IEnumerable<AuthoredHistoricalFile> files, CareerTimeline timeline, long now, AuthoredId[] held)
    {
        var result = new Dictionary<ArchiveEntryId, Doc>();
        foreach (var f in files)
        {
            var a = f.Availability;
            bool visible;
            if (a.VisibleFrom is { } from && Case1Start.Milliseconds >= from.Milliseconds)
            {
                visible = now >= from.Milliseconds;
            }
            else
            {
                visible = a.EarlierCasesPermitted.Contains(Case1) && a.Validation.Validated.Any(v => v.Case == Case1 && v.ContentDigest == f.ContentDigest);
            }

            if (visible && (f.RequiredAccess is null || held.Contains(f.RequiredAccess)))
            {
                result[f.EntryId] = new Doc(f.Title, f.Text, f.ContextText);
            }
        }

        foreach (var rec in timeline.Records)
        {
            if (rec.RecordedAt.Milliseconds <= now && (rec.RequiredAccess is null || held.Contains(rec.RequiredAccess)))
            {
                result[rec.EntryId] = new Doc(rec.Title, rec.Text, null);
            }
        }

        return result;
    }

    // ==== the rig: the real session over the real archive, with the lock of the fixture Case ======================================================

    private sealed class Rig
    {
        private long _command;

        public Rig(IReadOnlyList<AuthoredHistoricalFile> files, CareerTimeline timeline, long start, Func<PoliceArchive, ArchiveContentStore, IPoliceArchive>? make = null)
        {
            Store = new ArchiveContentStore();
            foreach (var file in files)
            {
                Store.Install(file);
            }

            Lock = ContentLock.Create(
                [new LockedPackage(Id("pkg:a"), 1, new string('a', 64))], null, new LockedMystery(Case1, Id("pkg:a"), 1), null, null, null, SetForCase1(Store.Current), 2, "2026f");
            var real = new PoliceArchive(Store);
            Archive = make is null ? real : make(real, Store);
            Timeline = timeline;
            F.Clock.Now = new WorldInstant(start);
            Session = new GameSession(
                InvestigationFixture.Token,
                F.Clock,
                F.State,
                F.Statements,
                new SequentialGeneratedIdSource(CareerId.Parse(InvestigationFixture.CareerHex).Value),
                archive: new ArchiveAccess(Archive, Lock, () => Timeline, () => new PermissionView(Held)));
        }

        public InvestigationFixture F { get; } = new();

        public ArchiveContentStore Store { get; }

        public ContentLock Lock { get; }

        public IPoliceArchive Archive { get; }

        public GameSession Session { get; }

        public CareerTimeline Timeline { get; }

        public AuthoredId[] Held { get; set; } = [];

        public WorldInstant Now
        {
            get => F.Clock.Now;
            set => F.Clock.Now = value;
        }

        public InvestigationState State => F.State;

        /// <summary>A search with a permission view that is new for this call.</summary>
        public ArchiveSearchResult Search(string? text) => Archive.Search(new ArchiveQuery(text), Lock, Timeline, Now, new PermissionView(Held));

        public ArchiveDocument? Open(ArchiveEntryId id) => Archive.Open(id, Lock, Timeline, Now, new PermissionView(Held));

        public CommandResult AcquireArchive(ArchiveEntryId entry) =>
            Session.Execute(new AcquireArchiveRecord(new CommandId(++_command), InvestigationFixture.Token, entry, Station, InvestigationFixture.Investigator));
    }

    private static string Snap(ArchiveSearchResult r) => string.Join(";", r.Hits.Select(h => h.Id + "=" + h.Title));

    private static IEnumerable<ArchiveHit> Sorted(IEnumerable<ArchiveHit> hits) => hits.OrderBy(h => h.Id.Source).ThenBy(h => h.Id.Value, StringComparer.Ordinal);

    private sealed record AcquiredSnapshot(RecordId Id, string Text, string? Context, ArchiveEntryId Entry, WorldInstant At);

    /// <summary>Compares every search text and every id with the oracle at the present time and permissions. Returns the first difference.</summary>
    private static string? CompareWithOracle(Rig rig, Scenario s, List<(ArchiveSearchResult Result, string Snapshot)> history, string step)
    {
        var expected = Expected(s.Files, s.Timeline, rig.Now.Milliseconds, rig.Held);
        foreach (var q in s.Queries)
        {
            var result = rig.Search(q);
            var got = Sorted(result.Hits).ToList();
            var want = Sorted(expected
                .Where(kv => string.IsNullOrEmpty(q) || kv.Value.Title.Contains(q, StringComparison.OrdinalIgnoreCase))
                .Select(kv => new ArchiveHit(kv.Key, kv.Value.Title))).ToList();
            if (!got.SequenceEqual(want))
            {
                return $"after {step}: search '{q}' at {rig.Now.Milliseconds} holding [{string.Join(",", rig.Held.Select(h => h.Value))}] gave [{string.Join("; ", got.Select(h => h.Id))}] but expected [{string.Join("; ", want.Select(h => h.Id))}]";
            }

            if (q is null)
            {
                history.Add((result, Snap(result)));
            }
        }

        foreach (var id in s.Ids)
        {
            var doc = rig.Open(id);
            var has = expected.TryGetValue(id, out var wanted);
            if (doc is null == has || (doc is not null && (!doc.Id.Equals(id) || doc.Title != wanted!.Title || doc.Text != wanted.Text || doc.ContextText != wanted.Context)))
            {
                return $"after {step}: open {id} at {rig.Now.Milliseconds} holding [{string.Join(",", rig.Held.Select(h => h.Value))}] gave {(doc is null ? "null" : "a document")} but expected {(has ? "a document" : "null")}";
            }
        }

        return null;
    }

    private static string? Drive(Scenario s, Func<PoliceArchive, ArchiveContentStore, IPoliceArchive>? make = null)
    {
        var r = new Random(s.Seed ^ 0x2626);
        var rig = new Rig(s.Files, s.Timeline, s.Times[0], make);
        var history = new List<(ArchiveSearchResult Result, string Snapshot)>();
        var acquired = new List<AcquiredSnapshot>();
        var timeIndex = 0;

        for (var step = 0; step < Steps; step++)
        {
            string name;
            switch (r.Next(6))
            {
                case 0:
                    timeIndex = Math.Min(timeIndex + 1 + r.Next(3), s.Times.Count - 1);
                    rig.Now = new WorldInstant(s.Times[timeIndex]);
                    name = "advance";
                    break;
                case 1:
                case 2:
                    rig.Held = Holdings[r.Next(Holdings.Length)];
                    name = "permission change";
                    break;
                case 3:
                    var id = s.Ids[r.Next(s.Ids.Count)];
                    var expected = Expected(s.Files, s.Timeline, rig.Now.Milliseconds, rig.Held);
                    var has = expected.TryGetValue(id, out var wanted);
                    var count = rig.State.Records.Count;
                    var result = rig.AcquireArchive(id);
                    name = "acquire " + id;
                    if (result.IsAccepted != has)
                    {
                        return $"{name}: the command was {result.Status} but the oracle expects {(has ? "accepted" : "rejected")}";
                    }

                    if (!has)
                    {
                        if (result.Reason != RejectionReason.NotAvailable || rig.State.Records.Count != count)
                        {
                            return $"{name}: a refusal must give NotAvailable and change nothing";
                        }
                    }
                    else
                    {
                        if (rig.State.Records.Count != count + 1)
                        {
                            return $"{name}: one record expected";
                        }

                        var rec = rig.State.Records[^1];
                        if (rec.Payload.CapturedText != wanted!.Text || rec.ContextText != wanted.Context || !Equals(rec.ArchiveEntry, id) || rec.AcquiredAt != rig.Now || rec.LocatedAt != Station)
                        {
                            return $"{name}: the acquired record does not hold the opened document, its context and the original archive identity";
                        }

                        acquired.Add(new AcquiredSnapshot(rec.Id, rec.Payload.CapturedText, rec.ContextText, id, rig.Now));
                    }

                    break;
                default:
                    name = "reading";
                    break;
            }

            if (CompareWithOracle(rig, s, history, name) is { } problem)
            {
                return problem;
            }

            // a change affects only later calls: results that were returned earlier are unchanged values
            if (history.Any(h => Snap(h.Result) != h.Snapshot))
            {
                return $"after {name}: an earlier result object changed";
            }

            // R28.14 and R28.16: acquired records stay as they were made, whatever happened to permissions and time afterwards
            if (rig.State.Records.Count != acquired.Count)
            {
                return $"after {name}: the set of acquired records changed";
            }

            for (var i = 0; i < acquired.Count; i++)
            {
                var rec = rig.State.Records[i];
                var snap = acquired[i];
                if (rec.Id != snap.Id || rec.Payload.CapturedText != snap.Text || rec.ContextText != snap.Context || !Equals(rec.ArchiveEntry, snap.Entry) || rec.AcquiredAt != snap.At || rec.OriginalSource is not null)
                {
                    return $"after {name}: acquired record {snap.Id} changed";
                }
            }
        }

        return null;
    }

    /// <summary>Feature: stadens-fall, Property 45. **Validates: Requirements R28.1, R28.13, R28.14, R28.15, R28.16**</summary>
    [Fact]
    public void Property_45_every_search_and_opening_follows_the_time_and_permissions_of_that_call()
    {
        Gen.Int.Sample(seed => Drive(ScenarioOf(seed)) is null, iter: Iterations, print: seed => $"seed {seed} => {Drive(ScenarioOf(seed))}");
    }

    // ==== no trace of an unauthorised entry ======================================================================================================

    private static string Observe(IPoliceArchive archive, ContentLock lk, CareerTimeline timeline, long now, AuthoredId[] held, Scenario s)
    {
        var text = new System.Text.StringBuilder();
        var view = new PermissionView(held);
        foreach (var q in s.Queries)
        {
            var hits = archive.Search(new ArchiveQuery(q), lk, timeline, new WorldInstant(now), view).Hits;
            text.Append("S[").Append(q).Append("] ").Append(hits.Count).Append(' ').AppendJoin(';', Sorted(hits).Select(h => h.Id + "=" + h.Title)).Append('\n');
        }

        foreach (var id in s.Ids)
        {
            var doc = archive.Open(id, lk, timeline, new WorldInstant(now), view);
            text.Append("O ").Append(id).Append(doc is null ? " -" : " =" + doc.Title + "/" + doc.Text + "/" + doc.ContextText).Append('\n');
        }

        return text.ToString();
    }

    private static string? CheckNoTrace(Scenario s, Func<PoliceArchive, ArchiveContentStore, IPoliceArchive>? make = null)
    {
        var r = new Random(s.Seed ^ 0x4545);
        var now = s.Times[r.Next(s.Times.Count)];
        var held = Holdings[r.Next(Holdings.Length)];

        var full = new Rig(s.Files, s.Timeline, 0, make);
        var withEntries = Observe(full.Archive, full.Lock, s.Timeline, now, held, s);

        foreach (var file in s.Files.Where(f => f.RequiredAccess is not null && !held.Contains(f.RequiredAccess)))
        {
            var without = new Rig([.. s.Files.Where(f => f.Id != file.Id)], s.Timeline, 0, make);
            if (Observe(without.Archive, without.Lock, s.Timeline, now, held, s) != withEntries)
            {
                return $"the unauthorised file {file.Id} leaves a trace at {now} holding [{string.Join(",", held.Select(h => h.Value))}]";
            }
        }

        foreach (var rec in s.Timeline.Records.Where(x => x.RequiredAccess is not null && !held.Contains(x.RequiredAccess)))
        {
            var timeline = new CareerTimeline(s.Timeline.Revision, s.Timeline.Records.Where(x => x != rec));
            if (Observe(full.Archive, full.Lock, timeline, now, held, s) != withEntries)
            {
                return $"the unauthorised played record {rec.EntryId} leaves a trace at {now}";
            }
        }

        return null;
    }

    /// <summary>Feature: stadens-fall, Property 45. **Validates: Requirements R28.1, R28.15**</summary>
    [Fact]
    public void Property_45_an_unauthorised_entry_leaves_no_trace_compared_with_an_archive_without_it()
    {
        Gen.Int.Sample(seed => CheckNoTrace(ScenarioOf(seed)) is null, iter: Iterations, print: seed => $"seed {seed} => {CheckNoTrace(ScenarioOf(seed))}");
    }

    // ==== fixed examples =========================================================================================================================

    [Fact]
    public void Fixed_losing_and_regaining_a_permission_removes_and_restores_the_entry_and_keeps_acquired_records()
    {
        var rig = new Rig(AllFiles(), TimelineAfterCase1(), 1_500_000);
        var restricted = Restricted().EntryId;

        rig.Held = [RestrictedAccess];
        var permitted = rig.Search(null);
        var permittedSnapshot = Snap(permitted);
        Assert.Contains(permitted.Hits, h => h.Id.Equals(restricted));
        Assert.NotNull(rig.Open(restricted));
        Assert.True(rig.AcquireArchive(restricted).IsAccepted);
        var record = rig.State.Records[0];

        rig.Held = [];
        Assert.DoesNotContain(rig.Search(null).Hits, h => h.Id.Equals(restricted));
        Assert.Null(rig.Open(restricted));
        Assert.False(rig.AcquireArchive(restricted).IsAccepted);
        Assert.Equal(permittedSnapshot, Snap(permitted));
        Assert.Same(record, Assert.Single(rig.State.Records));
        Assert.Equal(restricted, record.ArchiveEntry);
        Assert.Equal(Restricted().Text, record.Payload.CapturedText);

        rig.Held = [RestrictedAccess];
        Assert.Contains(rig.Search(null).Hits, h => h.Id.Equals(restricted));
        Assert.NotNull(rig.Open(restricted));
    }

    [Fact]
    public void Fixed_an_unauthorised_opening_equals_the_opening_of_an_unknown_entry_and_a_search_shows_no_count_difference()
    {
        var rig = new Rig(AllFiles(), EmptyTimeline(), 1_500_000);
        var unknown = ArchiveEntryId.Authored(Id("test:archive/finns-inte"));

        var withoutPermission = rig.Search(null).Hits.Count;
        Assert.Equal(rig.Open(unknown), rig.Open(Restricted().EntryId));
        rig.Held = [RestrictedAccess];
        Assert.Equal(withoutPermission + 1, rig.Search(null).Hits.Count);

        var withoutFile = new Rig([.. AllFiles().Where(f => f.Id != RestrictedFile)], EmptyTimeline(), 1_500_000);
        Assert.Equal(withoutFile.Search(null).Hits, new Rig(AllFiles(), EmptyTimeline(), 1_500_000).Search(null).Hits);
    }

    [Fact]
    public void Fixed_a_played_record_appears_exactly_at_its_recording_time_and_a_permission_is_checked_at_each_call()
    {
        var recordedAt = Played(Revision2).RecordedAt;
        var restrictedRecord = new PlayedCaseRecord("hemlig", Revision2, Case1, "Hemlig rapport", "Text.", recordedAt, RestrictedAccess);
        var rig = new Rig(AllFiles(), new CareerTimeline(Revision2, [Played(Revision2), restrictedRecord]), recordedAt.Milliseconds - 1);

        Assert.Null(rig.Open(Played(Revision2).EntryId));
        rig.Now = recordedAt;
        Assert.NotNull(rig.Open(Played(Revision2).EntryId));
        Assert.Null(rig.Open(restrictedRecord.EntryId));
        rig.Held = [RestrictedAccess];
        Assert.NotNull(rig.Open(restrictedRecord.EntryId));
        rig.Held = [];
        Assert.Null(rig.Open(restrictedRecord.EntryId));
    }

    // ==== teeth: test-only archives that break the property ======================================================================================

    /// <summary>Test-only: reuses the first answer to every search text and every id, whatever time and permissions the later call has.</summary>
    private sealed class CachingArchive(IPoliceArchive inner) : IPoliceArchive
    {
        private readonly Dictionary<string, ArchiveSearchResult> _searches = [];
        private readonly Dictionary<ArchiveEntryId, ArchiveDocument?> _opens = [];

        public ArchiveSearchResult Search(ArchiveQuery query, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions)
        {
            var key = query.Text ?? "\0";
            if (!_searches.TryGetValue(key, out var result))
            {
                _searches[key] = result = inner.Search(query, contentLock, timeline, now, permissions);
            }

            return result;
        }

        public ArchiveDocument? Open(ArchiveEntryId id, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions)
        {
            if (!_opens.TryGetValue(id, out var document))
            {
                _opens[id] = document = inner.Open(id, contentLock, timeline, now, permissions);
            }

            return document;
        }
    }

    /// <summary>Test-only: adds a placeholder hit for every entry that the Player may not see, so that its existence is revealed.</summary>
    private sealed class LeakingArchive(IPoliceArchive inner) : IPoliceArchive
    {
        private static readonly PermissionView Everything = new([RestrictedAccess, OtherAccess]);

        public ArchiveSearchResult Search(ArchiveQuery query, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions)
        {
            var real = inner.Search(query, contentLock, timeline, now, permissions);
            var all = inner.Search(query, contentLock, timeline, now, Everything);
            var placeholders = all.Hits.Where(h => !real.Hits.Any(x => x.Id.Equals(h.Id))).Select(h => new ArchiveHit(h.Id, "Begränsad post"));
            return new ArchiveSearchResult([.. real.Hits, .. placeholders]);
        }

        public ArchiveDocument? Open(ArchiveEntryId id, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions) =>
            inner.Open(id, contentLock, timeline, now, permissions);
    }

    /// <summary>Test-only: evaluates permissions (or time) once, at the first call, instead of at each call.</summary>
    private sealed class FrozenArchive(IPoliceArchive inner, bool freezePermissions, bool freezeTime) : IPoliceArchive
    {
        private PermissionView? _permissions;
        private WorldInstant? _now;

        public ArchiveSearchResult Search(ArchiveQuery query, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions) =>
            inner.Search(query, contentLock, timeline, Time(now), Permissions(permissions));

        public ArchiveDocument? Open(ArchiveEntryId id, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions) =>
            inner.Open(id, contentLock, timeline, Time(now), Permissions(permissions));

        private PermissionView Permissions(PermissionView current) => freezePermissions ? _permissions ??= current : current;

        private WorldInstant Time(WorldInstant current) => freezeTime ? _now ??= current : current;
    }

    [Fact]
    public void Teeth_the_checks_report_caching_leaking_and_evaluation_at_lock_time_and_accept_the_real_archive()
    {
        var doubles = new Dictionary<string, Func<PoliceArchive, ArchiveContentStore, IPoliceArchive>>
        {
            ["caches results"] = (a, _) => new CachingArchive(a),
            ["leaks a placeholder"] = (a, _) => new LeakingArchive(a),
            ["permissions at the first call"] = (a, _) => new FrozenArchive(a, true, false),
            ["time at the first call"] = (a, _) => new FrozenArchive(a, false, true),
        };
        var detected = doubles.Keys.ToDictionary(k => k, _ => 0);
        var noTrace = 0;

        for (var seed = 0; seed < 150; seed++)
        {
            var s = ScenarioOf(seed);
            Assert.Null(Drive(s));
            Assert.Null(CheckNoTrace(s));
            foreach (var (name, make) in doubles)
            {
                if (Drive(s, make) is not null)
                {
                    detected[name]++;
                }
            }

            if (CheckNoTrace(s, doubles["leaks a placeholder"]) is not null)
            {
                noTrace++;
            }
        }

        Assert.All(detected, kv => Assert.True(kv.Value > 0, $"the check never reported: {kv.Key}"));
        Assert.True(noTrace > 0, "the no-trace check never reported a leaking archive");
    }
}
