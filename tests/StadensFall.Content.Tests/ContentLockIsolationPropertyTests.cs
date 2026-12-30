using System.Collections.Concurrent;
using System.Text;
using CsCheck;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Locking;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// Task 2.19, content part: Property 8 (content lock isolation, contract level) and the content-level part of the Property 6 retest (requirements R22.1, R22.2, R22.4, R28.8).
/// The packages are those of <c>tests/fixtures/content/scenario-valid</c> (a catalogue, a town and a mystery package) with a campaign package, and in-memory test packages.
/// Every property goes through the real <see cref="ContentLockFactory"/>, the real loader and the real <see cref="ContentValidator.ValidateLocked"/>; nothing is mocked.
/// <para>
/// <b>Method.</b> A property takes one integer seed and builds a scenario from it (so the seed and the scenario are printed on a failure; CsCheck prints its own seed as
/// well). Each property also has fixed scenarios, so coverage never depends on the seed. Every comparison is exact: a <i>snapshot</i> of everything that a consumer can
/// observe under the lock (success, every diagnostic with every member, the locked packages in resolver order with revision and digest, every resolved definition with its
/// body and its contributions, the world view and the archive set) is compared before and after the change, and against the answer of the clean installation of the
/// locked content. The oracles are written independently of the code under test: which package revisions, deadlines and edges are expected comes from the generated
/// scenario, not from the validator.
/// </para>
/// <para>
/// <b>The archive.</b> This file covers the packages of the lock and, with the empty archive set (<c>ContentLock.ArchiveEntries</c> and <c>IContentResolver.ArchiveEntries</c> are part of
/// every snapshot), the archive set of a lock that resolves no archive file. The retest with real archive search results and opened documents (task 2.23, Owner, session of task 2.19)
/// is in <c>ContentLockArchiveIsolationPropertyTests.cs</c>, which uses the real Police_Archive over the archive fixture. Further retests are scheduled at tasks 2.24 (acquisition) and
/// 2.25 (search results of Property 9) and at 4.3 and 4.20.
/// </para>
/// </summary>
public sealed class ContentLockIsolationPropertyTests
{
    private const string Case = "test:pkg/case-fixture";
    private const string Town = "test:pkg/town";
    private const string Appearance = "test:pkg/appearance";
    private const string CampaignPackage = "test:pkg/campaign";
    private const string MysteryId = "test:mystery/scenario-fixture";
    private const string MysteryFile = "case/definitions/mystery.json";
    private const string LockedDeadline = "2031-02-15T08:00:00+01:00";
    private const int Iterations = 120;

    private static AuthoredId Id(string text) => TestSupport.Id(text);

    // ==== building blocks (every source is immutable once built, so the scenarios share them across threads) ============================================

    private static readonly ConcurrentDictionary<string, IPackageSource> Cache = new(StringComparer.Ordinal);

    private static IPackageSource Cached(string key, Func<IPackageSource> make) => Cache.GetOrAdd(key, _ => make());

    private static Dictionary<string, IPackageSource> PackagesOf(FixtureSet set) =>
        PackageDiscovery.Discover(set.Build()).Packages.ToDictionary(p => p.Directory.Trim('/'), p => p.Source);

    private static readonly Lazy<Dictionary<string, IPackageSource>> Fixture = new(() => PackagesOf(FixtureSet.Load("scenario-valid")));

    private sealed record Entry(string Mystery, string Package, params int[] Revisions);

    private static InMemoryPackageSource Campaign(int revision, int compatibleSince, params Entry[] entries)
    {
        var list = string.Join(",", entries.Select(e => $"{{\"mystery\":\"{e.Mystery}\",\"package\":\"{e.Package}\",\"supported_revisions\":[{string.Join(",", e.Revisions)}]}}"));
        return new TestPackage(CampaignPackage, PackageType.Campaign, revision, compatibleSince)
            .WithRawDefinitions($"{{\"definitions\":[{{\"entries\":[{list}],\"id\":\"test:campaign/official\",\"kind\":\"campaign_sequence\"}}]}}")
            .Build().Source;
    }

    private static InMemoryPackageSource Mystery(string package, string mystery, int revision, string start, string deadline, Action<TestPackage>? configure = null)
    {
        var source = new TestPackage(package, PackageType.Mystery, revision)
            .WithRawDefinitions($"{{\"definitions\":[{{\"deadline\":\"{deadline}\",\"id\":\"{mystery}\",\"kind\":\"mystery\",\"start\":\"{start}\"}}]}}");
        configure?.Invoke(source);
        return source.Build().Source;
    }

    private static Entry E1(params int[] revisions) => new(MysteryId, Case, revisions);

    private static Entry E2(params int[] revisions) => new("test:mystery/case-002", "test:pkg/case-002", revisions);

    private static Entry E3(params int[] revisions) => new("test:mystery/case-003", "test:pkg/case-003", revisions);

    private static IPackageSource BaseCampaign() => Cached("campaign-1", () => Campaign(1, 1, E1(1)));

    /// <summary>The clean installation of the locked content: the catalogue, the town, the mystery package and the campaign.</summary>
    private static List<IPackageSource> Base() => [Fixture.Value["appearance"], Fixture.Value["town"], Fixture.Value["case"], BaseCampaign()];

    private static ContentLockRequest Request() => new(Id(MysteryId), Id(Case), Id(CampaignPackage));

    private static LockedMystery Active() => new(Id(MysteryId), Id(Case), 1);

    private static IPackageSource Variant(string directory, int revision, int compatibleSince, string? deadline = null, string? tag = null, Action<FixtureSet>? edit = null) =>
        Cached($"variant|{directory}|{revision}|{compatibleSince}|{deadline}|{tag}", () =>
        {
            var set = FixtureSet.Load("scenario-valid").EditManifest(directory, m => m with { Revision = revision, BackwardCompatibleSince = compatibleSince });
            if (deadline is not null)
            {
                set.EditDefinition(MysteryFile, MysteryId, d => d["deadline"] = deadline);
            }

            edit?.Invoke(set);
            return PackagesOf(set)[directory];
        });

    /// <summary>The same package with one byte appended to a definition file: it does not load (integrity mismatch).</summary>
    private static InMemoryPackageSource Corrupt(IPackageSource source)
    {
        var result = new InMemoryPackageSource();
        var done = false;
        foreach (var file in source.ListFiles())
        {
            var bytes = source.ReadFile(file.Path, long.MaxValue);
            if (!done && file.Path.StartsWith("definitions/", StringComparison.Ordinal))
            {
                bytes = [.. bytes, (byte)' '];
                done = true;
            }

            result.Add(file.Path, bytes);
        }

        Assert.True(done, "no definition file to corrupt");
        return result;
    }

    private static IPackageSource CorruptCached(string key, Func<IPackageSource> source) => Cached("corrupt|" + key, () => Corrupt(source()));

    private static ContentLock Clean() => CleanLock.Value;

    private static readonly Lazy<ContentLock> CleanLock = new(() =>
    {
        var created = ContentLockFactory.Create(FixtureValidation.Validator(), Base(), Request());
        Assert.True(created.Succeeded, Lines(created.Diagnostics));
        return created.Lock!;
    });

    private static ContentLock LockOf(IEnumerable<IPackageSource> sources, LockedMystery active, IEnumerable<AppliedDependency>? edges = null, int policy = 2, string tzdb = "2026f")
    {
        var manifests = FixtureValidation.Validator().Validate(sources).Candidates.Select(p => p.Manifest).ToList();
        return ContentLock.Create(manifests.Select(m => new LockedPackage(m.PackageId, m.Revision, m.Integrity.PackageDigest)), null, active, edges, null, null, null, policy, tzdb);
    }

    // ==== snapshots =============================================================================================================================

    private static string Diag(Diagnostic d) =>
        string.Join("|", d.Code, d.Severity, d.Message, d.Subject, string.Join(";", d.Related.Select(r => r.Role + "=" + r.Location)));

    private static string Lines(IEnumerable<Diagnostic> diagnostics) => string.Join("\n", diagnostics.Select(Diag));

    private static string Text(ContentJsonValue value) => value switch
    {
        ContentJsonObject o => "{" + string.Join(",", o.Members.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => m.Key + ":" + Text(m.Value))) + "}",
        ContentJsonArray a => "[" + string.Join(",", a.Items.Select(Text)) + "]",
        ContentJsonString s => "\"" + s.Value + "\"",
        ContentJsonBoolean b => b.Value ? "true" : "false",
        ContentJsonNumber n => n.Token,
        _ => "?",
    };

    /// <summary>Everything that a consumer can observe under the lock, except the correction notices (they report installed content and are compared with their own oracle).</summary>
    private static string Snapshot(LockedContentResult result)
    {
        var text = new StringBuilder().Append("ok=").Append(result.Succeeded);
        foreach (var d in result.Diagnostics)
        {
            text.Append("\nD ").Append(Diag(d));
        }

        if (result.Resolver is { } resolver)
        {
            foreach (var p in resolver.Packages)
            {
                text.Append("\nP ").Append(p.Manifest.PackageId).Append('@').Append(p.Manifest.Revision).Append(' ').Append(p.Manifest.Integrity.PackageDigest);
            }

            foreach (var id in resolver.Packages.SelectMany(p => p.Definitions.Select(d => d.Id.Value)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            {
                var definition = resolver.Definition(Id(id))!;
                text.Append("\nF ").Append(id).Append(' ').Append(definition.Kind).Append(' ').Append(Text(definition.Body)).Append(' ')
                    .Append(string.Join(";", definition.Sources.Select(s => $"{s.PackageId}@{s.Revision}:{s.File}{s.Pointer}")));
            }

            text.Append("\nW ").Append(string.Join(",", resolver.World.Entities)).Append(" avail=").Append(resolver.World.AvailableAt(new WorldInstant(0)).Count);
            text.Append("\nA ").Append(string.Join(",", resolver.ArchiveEntries));
        }

        return text.ToString();
    }

    private static string Join(IEnumerable<string> items) => string.Join(", ", items);

    private static List<Diagnostic> Errors(IEnumerable<Diagnostic> diagnostics) => diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    private static void Shuffle<T>(List<T> list, Random r)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = r.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // ==== the noise: content that is installed next to the case content =========================================================================

    /// <summary>Installed content that never belongs to the closure of the case. Every flag may be present when the lock is taken, so none changes the lock that is created.</summary>
    [Flags]
    private enum Noise
    {
        None = 0,
        UnrelatedValid = 1,
        UnrelatedDependsOnLocked = 2,
        BrokenUnrelated = 4,
        Garbage = 8,
        DuplicateUnrelated = 16,
        Oscillating = 32,
        UnsupportedCaseRevision = 64,
        FutureMystery = 128,
    }

    /// <summary>Content that is installed after the lock was taken: newer, corrected, corrupt and conflicting revisions of the locked packages.</summary>
    [Flags]
    private enum Later
    {
        None = 0,
        NewerTown = 1,
        NewerAppearance = 2,
        CaseCorrection = 4,
        CaseSameDeadline = 8,
        CaseIncompatible = 16,
        CampaignAppend = 32,
        CampaignCorrupt = 64,
        TownRevisionCorrupt = 128,
        TownDigestConflict = 256,
    }

    private static List<IPackageSource> Sources(Noise noise, string tag)
    {
        var list = new List<IPackageSource>();
        if (noise.HasFlag(Noise.UnrelatedValid))
        {
            list.Add(Cached($"noise|valid|{tag}", () => new TestPackage($"test:pkg/noise-{tag}", PackageType.TownExtension).Build().Source));
        }

        if (noise.HasFlag(Noise.UnrelatedDependsOnLocked))
        {
            list.Add(Cached($"noise|dependent|{tag}", () => new TestPackage($"test:pkg/ext-{tag}", PackageType.TownExtension).DependsOn(Town, 1).Build().Source));
        }

        if (noise.HasFlag(Noise.BrokenUnrelated))
        {
            list.Add(Cached($"noise|broken|{tag}", () => new TestPackage($"test:pkg/broken-{tag}", PackageType.TownExtension).DependsOn($"test:pkg/ghost-{tag}", 1).Build().Source));
        }

        if (noise.HasFlag(Noise.Garbage))
        {
            list.Add(Cached($"noise|garbage|{tag}", () => new InMemoryPackageSource().Add("manifest.json", "{ not json " + tag)));
        }

        if (noise.HasFlag(Noise.DuplicateUnrelated))
        {
            list.Add(Cached($"noise|twiceA|{tag}", () => new TestPackage($"test:pkg/twice-{tag}", PackageType.TownExtension).Resource("resources/a.txt", "a").Build().Source));
            list.Add(Cached($"noise|twiceB|{tag}", () => new TestPackage($"test:pkg/twice-{tag}", PackageType.TownExtension).Resource("resources/a.txt", "b").Build().Source));
        }

        if (noise.HasFlag(Noise.Oscillating))
        {
            // the non-stabilising set of the 2.18 tests: two packages whose newer revisions each exclude the other's newer revision
            list.Add(Cached($"noise|osc-p1|{tag}", () => new TestPackage($"acme:pkg/p-{tag}", revision: 1, compatibleSince: 1).Build().Source));
            list.Add(Cached($"noise|osc-p2|{tag}", () => new TestPackage($"acme:pkg/p-{tag}", revision: 2, compatibleSince: 1).DependsOn($"acme:pkg/q-{tag}", 1, max: 1).Build().Source));
            list.Add(Cached($"noise|osc-q1|{tag}", () => new TestPackage($"acme:pkg/q-{tag}", revision: 1, compatibleSince: 1).Build().Source));
            list.Add(Cached($"noise|osc-q2|{tag}", () => new TestPackage($"acme:pkg/q-{tag}", revision: 2, compatibleSince: 1).DependsOn($"acme:pkg/p-{tag}", 1, max: 1).Build().Source));
        }

        if (noise.HasFlag(Noise.UnsupportedCaseRevision))
        {
            list.Add(Variant("case", 2, 1, "2031-02-20T08:00:00+01:00"));
        }

        if (noise.HasFlag(Noise.FutureMystery))
        {
            list.Add(Cached("noise|future-mystery", () => Mystery("test:pkg/case-002", "test:mystery/case-002", 1, "2031-03-15T08:00:00+01:00", "2031-04-15T08:00:00+02:00")));
        }

        return list;
    }

    private static List<IPackageSource> Sources(Later later)
    {
        var list = new List<IPackageSource>();
        if (later.HasFlag(Later.NewerTown))
        {
            list.Add(Variant("town", 2, 1));
        }

        if (later.HasFlag(Later.NewerAppearance))
        {
            list.Add(Variant("appearance", 2, 1));
        }

        if (later.HasFlag(Later.CaseCorrection))
        {
            list.Add(Variant("case", 3, 1, "2031-03-01T08:00:00+01:00"));
        }

        if (later.HasFlag(Later.CaseSameDeadline))
        {
            list.Add(Variant("case", 5, 1, "2031-02-15T07:00:00+00:00"));
        }

        if (later.HasFlag(Later.CaseIncompatible))
        {
            list.Add(Variant("case", 4, 4, "2031-03-02T08:00:00+01:00"));
        }

        if (later.HasFlag(Later.CampaignAppend))
        {
            list.Add(Cached("campaign-2", () => Campaign(2, 1, E1(1), E2(1))));
        }

        if (later.HasFlag(Later.CampaignCorrupt))
        {
            list.Add(CorruptCached("campaign-3", () => Campaign(3, 1, E1(1), E2(1), E3(1))));
        }

        if (later.HasFlag(Later.TownRevisionCorrupt))
        {
            list.Add(CorruptCached("town-6", () => Variant("town", 6, 1)));
        }

        if (later.HasFlag(Later.TownDigestConflict))
        {
            list.Add(Variant("town", 7, 1));
            list.Add(Variant("town", 7, 1, tag: "B", edit: s => s.Replace("town/definitions/people.json", "Anna Prov", "Anna Prov (B)")));
        }

        return list;
    }

    // ==== Property 8, part 1: installing, correcting, adding, removing and reordering never changes resolution under the lock =======================

    private sealed record Spec(Noise AtCreation, Noise Removed, Noise AddedLater, Later Later, int ShuffleSeed);

    private static Spec SpecOf(int seed)
    {
        var r = new Random(seed);
        var created = (Noise)r.Next(256);
        return new Spec(created, created & (Noise)r.Next(256), (Noise)r.Next(256), (Later)r.Next(512), r.Next());
    }

    private static string Describe(Spec s) => $"at creation [{s.AtCreation}] removed [{s.Removed}] added later [{s.AddedLater}] later [{s.Later}] shuffle {s.ShuffleSeed}";

    // The correction notices of SFC-HIST-007 that the installed content has to produce, from the generated flags: a newer mystery revision that declares itself compatible
    // with the locked one (backward_compatible_since 1) and has another deadline. Revision 2 is the unsupported revision, 3 the correction. The same instant in another
    // spelling (5) and a revision that does not declare compatibility (4) are no correction.
    private static List<int> ExpectedNotices(Noise first, Noise second, Later later)
    {
        // one notice per installed copy of a correcting revision: the unsupported revision 2 is installed once for each of the two sets that contain it
        var list = new List<int>();
        foreach (var present in new[] { first, second })
        {
            if (present.HasFlag(Noise.UnsupportedCaseRevision))
            {
                list.Add(2);
            }
        }

        if (later.HasFlag(Later.CaseCorrection))
        {
            list.Add(3);
        }

        return list;
    }

    /// <summary>The oracle for the locked content itself: the original revisions, the original deadline, the original digests.</summary>
    private static string? CheckLockedAnswers(LockedContentResult result, ContentLock contentLock, List<int> expectedNotices, string when)
    {
        if (!result.Succeeded || Errors(result.Diagnostics).Count > 0)
        {
            return $"{when}: the lock is not usable: {Lines(result.Diagnostics)}";
        }

        var resolver = result.Resolver!;
        if (!resolver.Lock.Equals(contentLock)
            || resolver.Packages.Count != 4
            || resolver.Packages.Any(p => p.Manifest.Revision != 1 || contentLock.Find(p.Manifest.PackageId)?.Digest != p.Manifest.Integrity.PackageDigest)
            || resolver.Definition(Id(MysteryId))?.Body.GetString("deadline") != LockedDeadline
            || resolver.Definition(Id(MysteryId))!.Sources.Single().Revision != 1
            || resolver.ArchiveEntries.Count != 0
            || resolver.World.Entities.Count != 0)
        {
            return $"{when}: resolution differs from the locked content";
        }

        var notices = result.CorrectionNotices.Select(n => n.Subject.Revision ?? -1).Order().ToList();
        if (!notices.SequenceEqual(expectedNotices) || result.CorrectionNotices.Any(n => n.Code != DiagnosticCodes.HistLockedDeadlineChanged))
        {
            return $"{when}: correction notices [{Join(notices.Select(n => n.ToString()))}] but expected [{Join(expectedNotices.Select(n => n.ToString()))}]";
        }

        return null;
    }

    private static string? CheckInstallation(Spec s)
    {
        var validator = FixtureValidation.Validator();
        List<IPackageSource> atCreation = [.. Base(), .. Sources(s.AtCreation, "a")];
        var created = ContentLockFactory.Create(validator, atCreation, Request());
        if (!created.Succeeded)
        {
            return "creation refused: " + Lines(created.Diagnostics);
        }

        var contentLock = created.Lock!;
        if (!contentLock.Equals(Clean()))
        {
            return "the lock created next to unrelated content differs from the lock of the clean installation";
        }

        var baseline = validator.ValidateLocked(contentLock, Base());
        var failure = CheckLockedAnswers(baseline, contentLock, [], "clean installation");
        if (failure is not null)
        {
            return failure;
        }

        var before = validator.ValidateLocked(contentLock, atCreation);
        failure = CheckLockedAnswers(before, contentLock, ExpectedNotices(s.AtCreation, Noise.None, Later.None), "at creation");
        if (failure is not null)
        {
            return failure;
        }

        var kept = s.AtCreation & ~s.Removed;
        List<IPackageSource> after = [.. Base(), .. Sources(kept, "a"), .. Sources(s.AddedLater, "b"), .. Sources(s.Later)];
        Shuffle(after, new Random(s.ShuffleSeed));
        var changed = validator.ValidateLocked(contentLock, after);
        failure = CheckLockedAnswers(changed, contentLock, ExpectedNotices(kept, s.AddedLater, s.Later), "after the installations");
        if (failure is not null)
        {
            return failure;
        }

        var expected = Snapshot(baseline);
        return Snapshot(before) != expected ? "the answers under the lock at creation differ from the clean installation"
            : Snapshot(changed) != expected ? "the answers under the lock changed after the installations:\n" + Snapshot(changed) + "\n--- expected ---\n" + expected
            : null;
    }

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation.
    /// **Validates: Requirements R22.2, R28.8**
    /// For generated installations (newer, corrected and incompatible revisions of the locked packages, unrelated valid and invalid packages, removals of unlocked content and
    /// a new installation order) every lookup under the lock (packages, definitions with their contributions, merge order, the world view, the archive set and the
    /// diagnostics of <c>ValidateLocked</c>) equals the answer of the clean installation and the locked content. A correction that changes a locked deadline is the
    /// SFC-HIST-007 notice only: it never changes the answer.
    /// </summary>
    [Fact]
    public void Property_8_installing_correcting_adding_removing_and_reordering_packages_never_changes_resolution_under_the_lock()
    {
        Gen.Int.Sample(
            seed => CheckInstallation(SpecOf(seed)) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {Describe(SpecOf(seed))} => {CheckInstallation(SpecOf(seed))}");
    }

    [Fact]
    public void Property_8_fixed_scenarios_cover_every_kind_of_change_alone_and_all_together()
    {
        var specs = new List<Spec> { new(Noise.None, Noise.None, Noise.None, Later.None, 1) };
        foreach (var flag in Enum.GetValues<Noise>().Where(f => f != Noise.None))
        {
            specs.Add(new Spec(flag, Noise.None, Noise.None, Later.None, 2));
            specs.Add(new Spec(flag, flag, Noise.None, Later.None, 3));
            specs.Add(new Spec(Noise.None, Noise.None, flag, Later.None, 4));
        }

        foreach (var flag in Enum.GetValues<Later>().Where(f => f != Later.None))
        {
            specs.Add(new Spec(Noise.None, Noise.None, Noise.None, flag, 5));
        }

        const Noise AllNoise = (Noise)255;
        const Later AllLater = (Later)511;
        specs.Add(new Spec(AllNoise, Noise.None, AllNoise, AllLater, 6));
        specs.Add(new Spec(AllNoise, AllNoise, AllNoise, AllLater, 7));
        foreach (var spec in specs)
        {
            Assert.True(CheckInstallation(spec) is null, $"{Describe(spec)} => {CheckInstallation(spec)}");
        }
    }

    // ==== Property 8, part 2: invalid content outside the closure never matters, invalid content inside it always does ================================

    private static List<IPackageSource> Without(List<IPackageSource> sources, string directory) => [.. sources.Where(s => s != Fixture.Value[directory])];

    private static (List<IPackageSource> Installed, string Code, string? Package) CreationDefect(int kind)
    {
        List<IPackageSource> Of(FixtureSet set) => [.. PackagesOf(set).Values, BaseCampaign()];
        switch (kind)
        {
            case 0:
                return (Of(FixtureSet.Load("scenario-valid").EditManifest("town", m => m with { Dependencies = [.. m.Dependencies, new PackageDependency(Id("test:pkg/ghost"), 1, null, false)] })), DiagnosticCodes.DepMissing, null);
            case 1:
                return (Of(FixtureSet.Load("scenario-valid").EditDefinition(MysteryFile, MysteryId, d => d["deadline"] = "2031-01-01T08:00:00+01:00")), DiagnosticCodes.HistDeadlineNotAfterStart, null);
            case 2:
                return ([.. Without(Base(), "town"), CorruptCached("town-1", () => Fixture.Value["town"])], DiagnosticCodes.FileIntegrityMismatch, Town);
            case 3:
                return ([.. Base(), Fixture.Value["town"]], DiagnosticCodes.RefDuplicateDefinition, null);
            case 4:
                return (Without(Base(), "case"), DiagnosticCodes.DepMissing, null);
            case 5:
                return ([Fixture.Value["appearance"], Fixture.Value["town"], Fixture.Value["case"]], DiagnosticCodes.DepMissing, null);
            default:
                return ([Fixture.Value["appearance"], Fixture.Value["town"], Fixture.Value["case"], Cached("campaign-elsewhere", () => Campaign(1, 1, E2(1)))], DiagnosticCodes.HistActiveMysteryNotInSequence, null);
        }
    }

    private static (List<IPackageSource> Installed, string[] Codes, string Package) UseDefect(int kind)
    {
        switch (kind)
        {
            case 0:
                // the locked town is installed with other content: another digest
                return ([.. Without(Base(), "town"), Variant("town", 1, 1, tag: "changed", edit: s => s.Replace("town/definitions/people.json", "Anna Prov", "Anna Prov (ändrad)"))], [DiagnosticCodes.DepDigestMismatch], Town);
            case 1:
                // the locked revision is gone and a newer one is installed: never substituted
                return ([.. Without(Base(), "town"), Variant("town", 2, 1)], [DiagnosticCodes.DepRevisionUnavailable], Town);
            case 2:
                // the locked revision is installed but does not load: its own errors, and no DEP-008
                return ([.. Without(Base(), "town"), CorruptCached("town-1", () => Fixture.Value["town"])], [DiagnosticCodes.FileIntegrityMismatch], Town);
            case 3:
                return (Without(Base(), "case"), [DiagnosticCodes.DepRevisionUnavailable], Case);
            default:
                // the locked revision is installed twice with different digests
                return ([.. Base(), Variant("town", 1, 1, tag: "changed", edit: s => s.Replace("town/definitions/people.json", "Anna Prov", "Anna Prov (ändrad)"))], [DiagnosticCodes.DepDigestMismatch], Town);
        }
    }

    private static string? CheckInvalidContent(int seed)
    {
        var r = new Random(seed);
        var validator = FixtureValidation.Validator();
        var noise = (Noise)r.Next(256);
        var later = (Later)r.Next(512);

        // inside the closure: creation is refused, whatever else is installed, with the same findings
        var (defective, code, package) = CreationDefect(r.Next(7));
        var alone = ContentLockFactory.Create(validator, defective, Request());
        // (newer revisions of the locked packages are not unrelated at creation: the closure would take them, so only the noise is installed next to a defect)
        List<IPackageSource> noisy = [.. defective, .. Sources(noise, "n")];
        Shuffle(noisy, r);
        var withNoise = ContentLockFactory.Create(validator, noisy, Request());
        if (alone.Succeeded || alone.Lock is not null || !alone.Diagnostics.Any(d => d.Code == code && d.Severity == DiagnosticSeverity.Error && (package is null || d.Subject.PackageId == package)))
        {
            return $"defect {code}: creation was not refused with the expected finding: {Lines(alone.Diagnostics)}";
        }

        if (withNoise.Succeeded || withNoise.Lock is not null)
        {
            return $"defect {code}: creation succeeded with unrelated content installed";
        }

        // Unrelated content may only add findings about itself that the closure-scoped creation never reports: the findings must be equal.
        if (Lines(alone.Diagnostics) != Lines(withNoise.Diagnostics))
        {
            return $"defect {code}: the findings changed with unrelated content installed:\n{Lines(withNoise.Diagnostics)}\n--- alone ---\n{Lines(alone.Diagnostics)}";
        }

        // inside the locked closure, at use: the lock is not usable, with exactly the expected findings, with and without unrelated content
        var contentLock = Clean();
        var (installedDefect, codes, lockedPackage) = UseDefect(r.Next(5));
        var plain = validator.ValidateLocked(contentLock, installedDefect);
        List<IPackageSource> noisyUse = [.. installedDefect, .. Sources(noise, "n"), .. Sources(later)];
        Shuffle(noisyUse, r);
        var noisyResult = validator.ValidateLocked(contentLock, noisyUse);
        var plainCodes = Errors(plain.Diagnostics).Select(d => d.Code).Distinct().Order(StringComparer.Ordinal).ToList();
        if (plain.Succeeded || plain.Resolver is not null || noisyResult.Succeeded || noisyResult.Resolver is not null)
        {
            return $"use defect {Join(codes)}: the lock was usable";
        }

        if (!plainCodes.SequenceEqual(codes.Order(StringComparer.Ordinal)) || !Errors(plain.Diagnostics).All(d => d.Subject.PackageId == lockedPackage))
        {
            return $"use defect {Join(codes)}: findings were [{Join(plainCodes)}]: {Lines(plain.Diagnostics)}";
        }

        return Lines(plain.Diagnostics) != Lines(noisyResult.Diagnostics) ? $"use defect {Join(codes)}: the findings changed with unrelated content installed:\n{Lines(noisyResult.Diagnostics)}\n--- alone ---\n{Lines(plain.Diagnostics)}" : null;
    }

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation.
    /// **Validates: Requirements R22.2, R22.4, R28.8**
    /// Content that is invalid and outside the closure (a package that does not load, a missing dependency, a revision installed twice with different digests, a set of
    /// packages whose resolution does not stabilise, a corrupt or digest-conflicting revision of a locked package that is not the locked one) never affects the creation of a
    /// lock or <c>ValidateLocked</c> (the locked closure stays usable). Invalid content inside the closure still prevents creation, and an installed locked closure that does not
    /// match the lock is unusable with exactly the expected findings (SFC-DEP-007, SFC-DEP-008 or the errors of the revision that does not load). The findings are identical with and without the unrelated content.
    /// </summary>
    [Fact]
    public void Property_8_invalid_content_outside_the_closure_never_matters_and_invalid_content_inside_it_always_does()
    {
        Gen.Int.Sample(
            seed => CheckInvalidContent(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {CheckInvalidContent(seed)}");
    }

    [Fact]
    public void Property_8_fixed_scenarios_every_defect_inside_the_closure_with_and_without_unrelated_invalid_content()
    {
        var validator = FixtureValidation.Validator();
        const Noise AllNoise = (Noise)255;
        for (var kind = 0; kind < 7; kind++)
        {
            var (defective, code, package) = CreationDefect(kind);
            foreach (var noise in new[] { Noise.None, AllNoise })
            {
                var created = ContentLockFactory.Create(validator, [.. defective, .. Sources(noise, "n")], Request());
                Assert.True(!created.Succeeded && created.Diagnostics.Any(d => d.Code == code && (package is null || d.Subject.PackageId == package)), $"creation defect {kind} with noise {noise}: {Lines(created.Diagnostics)}");
            }
        }

        for (var kind = 0; kind < 5; kind++)
        {
            var (installed, codes, package) = UseDefect(kind);
            foreach (var noise in new[] { Noise.None, AllNoise })
            {
                var result = validator.ValidateLocked(Clean(), [.. installed, .. Sources(noise, "n"), .. Sources((Later)511)]);
                var found = Errors(result.Diagnostics).Select(d => d.Code).Distinct().Order(StringComparer.Ordinal).ToList();
                Assert.True(!result.Succeeded && found.SequenceEqual(codes.Order(StringComparer.Ordinal)) && Errors(result.Diagnostics).All(d => d.Subject.PackageId == package), $"use defect {kind} with noise {noise}: {Lines(result.Diagnostics)}");
            }
        }
    }

    // ==== Property 8, part 3: only recorded applied edges establish precedence =========================================================================

    private const string OptionalCase = "test:pkg/a-mystery";
    private const string OptionalMystery = "test:mystery/a-case";
    private const string ExtraPackage = "test:pkg/extra";

    private static InMemoryPackageSource OptionalCaseSource(int extraMin) =>
        Mystery(OptionalCase, OptionalMystery, 1, "2031-01-15T08:00:00+01:00", "2031-02-15T08:00:00+01:00", p => p.DependsOn(ExtraPackage, extraMin, optional: true));

    private static InMemoryPackageSource OptionalCampaign() => Campaign(1, 1, new Entry(OptionalMystery, OptionalCase, 1));

    private static IPackageSource Extra(int revision, bool corrupt = false) =>
        corrupt ? CorruptCached($"extra-{revision}", () => Extra(revision)) : Cached($"extra|{revision}", () => new TestPackage(ExtraPackage, PackageType.TownExtension, revision, 1).Build().Source);

    private static ContentLockRequest OptionalRequest() => new(Id(OptionalMystery), Id(OptionalCase), Id(CampaignPackage));

    private static LockedMystery OptionalActive() => new(Id(OptionalMystery), Id(OptionalCase), 1);

    private static List<string> Order(LockedContentResult result) => [.. result.Resolver!.Packages.Select(p => p.Manifest.PackageId.Value)];

    private static string? CheckOptional(int seed)
    {
        var r = new Random(seed);
        var validator = FixtureValidation.Validator();
        var revisions = new List<int>();
        if (r.Next(2) == 0)
        {
            revisions.Add(1);
        }

        if (r.Next(2) == 0)
        {
            revisions.Add(2);
        }

        var min = 1 + r.Next(2);
        List<IPackageSource> atCreation = [OptionalCaseSource(min), OptionalCampaign(), .. revisions.Select(v => Extra(v)), .. Sources((Noise)r.Next(256) & ~Noise.UnsupportedCaseRevision & ~Noise.FutureMystery, "a")];
        var created = ContentLockFactory.Create(validator, atCreation, OptionalRequest());
        if (!created.Succeeded)
        {
            return "creation refused: " + Lines(created.Diagnostics);
        }

        // oracle: the optional dependency is selected when some installed revision of the target is at least the minimum (revision 2 declares compatibility since 1)
        var highest = revisions.Count == 0 ? 0 : revisions.Max();
        var applied = highest >= min && highest > 0;
        var contentLock = created.Lock!;
        var edges = contentLock.AppliedDependencies.ToList();
        if (applied ? !(edges.Count == 1 && edges[0] == new AppliedDependency(Id(OptionalCase), Id(ExtraPackage), highest, true) && contentLock.Find(Id(ExtraPackage))?.Revision == highest)
                    : edges.Count != 0 || contentLock.Find(Id(ExtraPackage)) is not null)
        {
            return $"selected optional dependency: applied expected {applied}, lock has edges [{Join(edges.Select(e => $"{e.Package}->{e.Target}@{e.TargetRevision}"))}]";
        }

        var before = validator.ValidateLocked(contentLock, atCreation);
        if (!before.Succeeded)
        {
            return "the lock is not usable: " + Lines(before.Diagnostics);
        }

        // installed later: newer and corrupt revisions of the target, removal of every revision that is not locked, unrelated content, another order
        List<IPackageSource> later = [OptionalCaseSource(min), OptionalCampaign()];
        later.AddRange(revisions.Where(v => applied && v == highest).Select(v => Extra(v)));
        if (r.Next(2) == 0) { later.Add(Extra(3)); }
        if (r.Next(2) == 0) { later.Add(Extra(4, corrupt: true)); }
        if (r.Next(2) == 0) { later.AddRange(revisions.Where(v => !applied || v != highest).Select(v => Extra(v))); }
        later.AddRange(Sources((Noise)r.Next(256) & ~Noise.UnsupportedCaseRevision & ~Noise.FutureMystery, "b"));
        Shuffle(later, r);
        var after = validator.ValidateLocked(contentLock, later);
        if (!after.Succeeded || Snapshot(after) != Snapshot(before))
        {
            return "the answers under the lock changed after the installations:\n" + Lines(after.Diagnostics);
        }

        var resolver = after.Resolver!;
        if ((resolver.Package(Id(ExtraPackage)) is not null) != applied)
        {
            return "the target of the optional dependency is in the resolver exactly when the edge was applied";
        }

        var names = Order(after);
        var wrongOrder = applied
            ? names.IndexOf(ExtraPackage) < 0 || names.IndexOf(ExtraPackage) > names.IndexOf(OptionalCase)
            : !names.SequenceEqual([OptionalCase, CampaignPackage]);
        if (wrongOrder)
        {
            return $"order {Join(names)}: the target comes before its dependent exactly when the edge was recorded (applied {applied})";
        }

        return null;
    }

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation.
    /// **Validates: Requirements R22.2, R28.8**
    /// An optional dependency is applied under a lock exactly when creation selected it and recorded the edge. When the target was not installed (or no installed revision
    /// satisfied the declared range) at creation, installing it later, installing newer or corrupt revisions of it, or removing it never adds precedence, a package or a
    /// finding. When the edge was recorded, the target is locked at its revision, comes before its dependent in the merge order, and nothing installed later changes that.
    /// </summary>
    [Fact]
    public void Property_8_an_optional_dependency_is_applied_under_a_lock_only_when_creation_recorded_the_edge()
    {
        Gen.Int.Sample(
            seed => CheckOptional(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {CheckOptional(seed)}");
    }

    [Fact]
    public void Property_8_fixed_scenarios_a_recorded_edge_orders_the_target_first_and_an_unrecorded_one_does_not_even_when_the_target_is_locked()
    {
        var validator = FixtureValidation.Validator();
        List<IPackageSource> installed = [OptionalCaseSource(1), OptionalCampaign(), Extra(1)];

        var recorded = LockOf(installed, OptionalActive(), [new AppliedDependency(Id(OptionalCase), Id(ExtraPackage), 1, true)]);
        var withEdge = validator.ValidateLocked(recorded, installed);
        Assert.True(withEdge.Succeeded, Lines(withEdge.Diagnostics));
        Assert.True(Order(withEdge).IndexOf(ExtraPackage) < Order(withEdge).IndexOf(OptionalCase));

        // the same packages in the lock without the edge: the optional dependency is not applied, so "extra" is not placed before its would-be dependent
        var unrecorded = LockOf(installed, OptionalActive());
        var withoutEdge = validator.ValidateLocked(unrecorded, installed);
        Assert.True(withoutEdge.Succeeded, Lines(withoutEdge.Diagnostics));
        Assert.True(Order(withoutEdge).IndexOf(ExtraPackage) > Order(withoutEdge).IndexOf(OptionalCase));

        // Seeds that make every combination of installed revisions and ranges certain: nothing, only revision 1, only revision 2, both; with the minimum 1 and 2
        foreach (var seed in Enumerable.Range(0, 64))
        {
            Assert.Null(CheckOptional(seed));
        }
    }

    private static string? CheckForgedEdge(int seed)
    {
        var r = new Random(seed);
        var validator = FixtureValidation.Validator();
        var kind = r.Next(4);
        var plainCase = Mystery(OptionalCase, OptionalMystery, 1, "2031-01-15T08:00:00+01:00", "2031-02-15T08:00:00+01:00");
        string expected;
        List<IPackageSource> installed;
        ContentLock contentLock;
        switch (kind)
        {
            case 0:
                // an edge that matches no declared dependency of the locked package
                installed = [plainCase, OptionalCampaign(), Extra(1)];
                contentLock = LockOf(installed, OptionalActive(), [new AppliedDependency(Id(OptionalCase), Id(ExtraPackage), 1, true)]);
                expected = DiagnosticCodes.DepRecordedEdgeInconsistent;
                break;
            case 1:
                // a recorded optional dependency that the locked target does not satisfy (it asks for revision 2, the lock holds 1)
                installed = [OptionalCaseSource(2), OptionalCampaign(), Extra(1)];
                contentLock = LockOf(installed, OptionalActive(), [new AppliedDependency(Id(OptionalCase), Id(ExtraPackage), 1, true)]);
                expected = DiagnosticCodes.DepRecordedEdgeInconsistent;
                break;
            case 2:
                // a recorded edge whose target is installed but not in the lock
                installed = [OptionalCaseSource(1), OptionalCampaign(), Extra(1)];
                contentLock = LockOf([OptionalCaseSource(1), OptionalCampaign()], OptionalActive(), [new AppliedDependency(Id(OptionalCase), Id(ExtraPackage), 1, true)]);
                expected = WorldDiagnosticCodes.LockNotClosed;
                break;
            default:
                // a recorded edge that names another revision of the target than the one in the lock
                installed = [OptionalCaseSource(1), OptionalCampaign(), Extra(1)];
                contentLock = LockOf(installed, OptionalActive(), [new AppliedDependency(Id(OptionalCase), Id(ExtraPackage), 2, true)]);
                expected = WorldDiagnosticCodes.LockNotClosed;
                break;
        }

        var plain = validator.ValidateLocked(contentLock, installed);
        List<IPackageSource> noisy = [.. installed, .. Sources((Noise)r.Next(256) & ~Noise.UnsupportedCaseRevision & ~Noise.FutureMystery, "n"), Extra(3)];
        Shuffle(noisy, r);
        var withNoise = validator.ValidateLocked(contentLock, noisy);
        if (plain.Succeeded || plain.Resolver is not null || withNoise.Succeeded || withNoise.Resolver is not null)
        {
            return $"kind {kind}: the inconsistent lock was usable";
        }

        if (!plain.Diagnostics.Any(d => d.Code == expected && d.Severity == DiagnosticSeverity.Error) || plain.Diagnostics.Any(d => d.Code == DiagnosticCodes.DepNoSatisfyingRevision))
        {
            return $"kind {kind}: expected {expected}: {Lines(plain.Diagnostics)}";
        }

        return Lines(plain.Diagnostics) != Lines(withNoise.Diagnostics) ? $"kind {kind}: the findings changed with unrelated content installed" : null;
    }

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation.
    /// **Validates: Requirements R22.2, R28.8**
    /// A lock whose recorded edges are forged or inconsistent is unusable and never reaches a resolver: an edge that matches no declared dependency, an optional edge that the
    /// locked target does not satisfy (SFC-DEP-012), and an edge whose target is not in the lock or is locked at another revision (SFC-WORLD-012). Unrelated installed content
    /// changes none of the findings.
    /// </summary>
    [Fact]
    public void Property_8_forged_or_inconsistent_recorded_edges_make_the_lock_unusable_whatever_else_is_installed()
    {
        Gen.Int.Sample(
            seed => CheckForgedEdge(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {CheckForgedEdge(seed)}");

        // the four kinds, whatever the seed
        for (var seed = 0; seed < 40; seed++)
        {
            Assert.Null(CheckForgedEdge(seed));
        }
    }

    // ==== Property 8, part 4: the campaign in a locked Case (Owner option b) =============================================================================

    private static string? CheckCampaignScope(int seed)
    {
        var r = new Random(seed);
        var validator = FixtureValidation.Validator();
        var supported = Enumerable.Range(1, 1 + r.Next(3)).ToArray();
        var futures = new List<(Entry Entry, bool Installed)>();
        var badChronology = false;
        var entries = new List<Entry> { E1(supported) };
        var future = new List<IPackageSource>();
        foreach (var (entry, number) in new[] { (E2(1), 2), (E3(1), 3) }.Take(r.Next(3)))
        {
            var installedFuture = r.Next(2) == 0;
            entries.Add(entry);
            futures.Add((entry, installedFuture));
            if (installedFuture)
            {
                var bad = number == 2 && r.Next(2) == 0;
                badChronology |= bad;
                future.Add(number == 2
                    ? Mystery("test:pkg/case-002", "test:mystery/case-002", 1, bad ? "2031-02-01T08:00:00+01:00" : "2031-03-15T08:00:00+01:00", "2031-04-15T08:00:00+02:00")
                    : Mystery("test:pkg/case-003", "test:mystery/case-003", 1, "2031-05-15T08:00:00+02:00", "2031-06-15T08:00:00+02:00"));
            }
        }

        var campaign = Campaign(1, 1, [.. entries]);
        List<IPackageSource> core = [Fixture.Value["appearance"], Fixture.Value["town"], Fixture.Value["case"], campaign, .. future];
        List<IPackageSource> installed = [.. core, .. Sources((Noise)r.Next(256) & ~Noise.UnsupportedCaseRevision & ~Noise.FutureMystery, "n")];
        Shuffle(installed, r);

        var created = ContentLockFactory.Create(validator, installed, Request());
        if (!created.Succeeded)
        {
            return "creation refused: " + Lines(created.Diagnostics);
        }

        var result = validator.ValidateLocked(created.Lock!, installed);
        var names = created.Lock!.Packages.Select(p => p.Id.Value).ToList();
        if (!result.Succeeded || Errors(result.Diagnostics).Count > 0 || !names.SequenceEqual([Appearance, CampaignPackage, Case, Town]))
        {
            return "the locked case is affected by the future of the campaign: " + Lines(result.Diagnostics);
        }

        // global validation is unchanged: every supported revision of every entry must be installed, and the chronology must hold across the installed mysteries
        var missing = supported.Length > 1 || futures.Any(f => !f.Installed);
        var global = validator.Validate(core);
        if (missing || badChronology)
        {
            if (!global.HasErrors || global.UsablePackages.Count != 0)
            {
                return "global validation did not report the campaign (all or nothing)";
            }

            if (missing && !global.Diagnostics.Any(d => d.Code == DiagnosticCodes.DepRevisionUnavailable))
            {
                return "global validation did not report the revision or mystery that is not installed";
            }

            if (badChronology && !global.Diagnostics.Any(d => d.Code == DiagnosticCodes.HistSuccessorNotAfterPredecessor))
            {
                return "global validation did not report the chronology";
            }
        }
        else if (global.HasErrors)
        {
            return "global validation of a complete campaign failed: " + Lines(Errors(global.Diagnostics));
        }

        return null;
    }

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation.
    /// **Validates: Requirements R22.2, R22.4, R28.8**
    /// Owner option (b): future mysteries and other supported revisions that are outside the lock never affect the current case. For generated campaigns (further supported
    /// revisions of the active mystery, up to two future entries that are installed or not, a chronology that holds or is broken) creation and <c>ValidateLocked</c> succeed with
    /// the same four packages, and the global validation of the same installed set still reports every missing revision and mystery and a broken chronology (all or nothing).
    /// </summary>
    [Fact]
    public void Property_8_future_mysteries_and_other_supported_revisions_never_affect_the_locked_case_but_global_validation_still_reports_them()
    {
        Gen.Int.Sample(
            seed => CheckCampaignScope(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {CheckCampaignScope(seed)}");

        for (var seed = 0; seed < 40; seed++)
        {
            Assert.Null(CheckCampaignScope(seed));
        }
    }

    // ==== Property 8, part 5: the temporal policy =======================================================================================================

    private static string? CheckTemporal(int seed)
    {
        var r = new Random(seed);
        var validator = FixtureValidation.Validator();
        var rules = NodaTimeCivilTimeRules.Instance;
        var policy = new[] { 1, 2, 3, 7 }[r.Next(4)];
        var tzdb = new[] { rules.TzdbVersion, "2025a", "2027a", "0000z" }[r.Next(4)];
        var supported = policy == rules.PolicyVersion && tzdb == rules.TzdbVersion;
        var contentLock = LockOf(Base(), Active(), policy: policy, tzdb: tzdb);
        List<IPackageSource> installed = r.Next(4) == 0 ? [] : [.. Base(), .. Sources((Noise)r.Next(256), "n"), .. Sources((Later)r.Next(512))];
        Shuffle(installed, r);
        var result = validator.ValidateLocked(contentLock, installed);
        if (supported)
        {
            return result.Succeeded || installed.Count == 0 ? null : "a supported policy was rejected: " + Lines(result.Diagnostics);
        }

        // rejected without fallback and independent of what is installed: exactly one finding, and nothing was read
        return !result.Succeeded && result.Resolver is null && result.Diagnostics.Count == 1 && result.Diagnostics[0].Code == DiagnosticCodes.DepUnsupportedTemporalPolicy && result.Diagnostics[0].Severity == DiagnosticSeverity.Error
            ? null
            : $"policy {policy}, tzdb {tzdb}: {Lines(result.Diagnostics)}";
    }

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation.
    /// **Validates: Requirements R22.2, R28.8**
    /// A lock that records another temporal policy or TZDB version than the running implementation supports is rejected with SFC-DEP-011 and nothing else, whatever is
    /// installed (including nothing). A lock with the supported pair is read.
    /// </summary>
    [Fact]
    public void Property_8_a_lock_with_an_unsupported_temporal_policy_is_rejected_whatever_is_installed()
    {
        Gen.Int.Sample(
            seed => CheckTemporal(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {CheckTemporal(seed)}");

        for (var seed = 0; seed < 40; seed++)
        {
            Assert.Null(CheckTemporal(seed));
        }
    }

    // ==== Property 8, part 6: removing unlocked content versus removing required locked content ==========================================================

    private static readonly string[] LockedPackages = [Appearance, Town, Case, CampaignPackage];

    /// <summary>The installed copy of the locked revision of a package of the clean installation.</summary>
    private static IPackageSource LockedSource(string package) => package switch
    {
        Appearance => Fixture.Value["appearance"],
        Town => Fixture.Value["town"],
        Case => Fixture.Value["case"],
        _ => BaseCampaign(),
    };

    /// <summary>Other (unlocked) revisions of a locked package: newer, correcting, incompatible and corrupt ones. None of them may ever stand in for the locked revision.</summary>
    private static List<IPackageSource> OtherRevisions(string package) => package switch
    {
        Appearance => [Variant("appearance", 2, 1)],
        Town => [Variant("town", 2, 1), CorruptCached("town-6", () => Variant("town", 6, 1))],
        Case => [Variant("case", 2, 1, "2031-02-20T08:00:00+01:00"), Variant("case", 3, 1, "2031-03-01T08:00:00+01:00"), Variant("case", 4, 4, "2031-03-02T08:00:00+01:00"), Variant("case", 5, 1, "2031-02-15T07:00:00+00:00")],
        _ => [Cached("campaign-2", () => Campaign(2, 1, E1(1), E2(1))), CorruptCached("campaign-3", () => Campaign(3, 1, E1(1), E2(1), E3(1)))],
    };

    /// <summary>Every unlocked item that may be installed next to the locked content: unrelated packages and the other revisions of every locked package.</summary>
    private static List<IPackageSource> Unlocked() => [.. Sources((Noise)255, "u"), .. LockedPackages.SelectMany(OtherRevisions)];

    private static string? CheckRemoval(IReadOnlyCollection<string> removedLocked, bool othersInstalled, Noise noise, int shuffleSeed) =>
        CheckRemoval(Clean(), LockedPackages, LockedSource, OtherRevisions, removedLocked, othersInstalled, noise, shuffleSeed);

    private static string? CheckRemoval(
        ContentLock contentLock,
        string[] lockedPackages,
        Func<string, IPackageSource> lockedSource,
        Func<string, List<IPackageSource>> otherRevisions,
        IReadOnlyCollection<string> removedLocked,
        bool othersInstalled,
        Noise noise,
        int shuffleSeed)
    {
        var validator = FixtureValidation.Validator();
        List<IPackageSource> installed = [.. lockedPackages.Where(p => !removedLocked.Contains(p)).Select(lockedSource), .. Sources(noise, "n")];
        if (othersInstalled)
        {
            installed.AddRange(lockedPackages.SelectMany(otherRevisions));
        }

        Shuffle(installed, new Random(shuffleSeed));
        var result = validator.ValidateLocked(contentLock, installed);
        var what = $"removed [{Join(removedLocked)}], other revisions installed {othersInstalled}, noise [{noise}]";
        if (result.Succeeded || result.Resolver is not null)
        {
            return $"{what}: the lock was usable without its locked content (a substitute or a partial view)";
        }

        // exactly one SFC-DEP-008 per removed locked package, naming the package and the locked revision, and nothing else that is an error
        var errors = Errors(result.Diagnostics);
        var expected = removedLocked.Order(StringComparer.Ordinal).ToList();
        var reported = errors.Where(d => d.Code == DiagnosticCodes.DepRevisionUnavailable).Select(d => d.Subject.PackageId!).Order(StringComparer.Ordinal).ToList();
        if (errors.Count != expected.Count || !reported.SequenceEqual(expected))
        {
            return $"{what}: expected exactly SFC-DEP-008 for [{Join(expected)}]: {Lines(result.Diagnostics)}";
        }

        foreach (var d in errors)
        {
            if (d.Subject.Revision != 1 || !d.Message.Contains($"'{d.Subject.PackageId}'", StringComparison.Ordinal) || !d.Message.Contains("revision 1 ", StringComparison.Ordinal))
            {
                return $"{what}: the finding does not name the package and the locked revision: {Diag(d)}";
            }
        }

        // no output names another revision of a locked package: no substitute, and no correction notice is derived from content that is not the locked closure
        if (result.CorrectionNotices.Count != 0
            || result.Diagnostics.Any(d => d.Subject.PackageId is { } id && lockedPackages.Contains(id) && d.Subject.Revision != 1))
        {
            return $"{what}: an output names another revision: {Lines(result.Diagnostics)} / notices {Lines(result.CorrectionNotices)}";
        }

        return null;
    }

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation.
    /// **Validates: Requirements R22.2, R28.8**
    /// Removing <b>unlocked</b> content never affects the active case. Starting from the locked content with every unlocked item installed (unrelated valid and invalid packages
    /// and the newer, correcting, incompatible and corrupt revisions of every locked package), removing any one unlocked item, or all of them, leaves every answer under the lock
    /// identical to the clean installation.
    /// </summary>
    [Fact]
    public void Property_8_removing_unlocked_content_never_changes_the_answers_for_the_active_case()
    {
        var validator = FixtureValidation.Validator();
        var expected = Snapshot(validator.ValidateLocked(Clean(), Base()));
        var unlocked = Unlocked();
        var full = validator.ValidateLocked(Clean(), [.. Base(), .. unlocked]);
        Assert.True(full.Succeeded, Lines(full.Diagnostics));
        Assert.Equal(expected, Snapshot(full));
        for (var i = 0; i < unlocked.Count; i++)
        {
            List<IPackageSource> remaining = [.. Base(), .. unlocked.Where((_, j) => j != i)];
            Shuffle(remaining, new Random(i));
            var result = validator.ValidateLocked(Clean(), remaining);
            Assert.True(result.Succeeded, $"removing unlocked item {i}: {Lines(result.Diagnostics)}");
            Assert.Equal(expected, Snapshot(result));
        }
    }

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation.
    /// **Validates: Requirements R22.2, R22.4, R28.8**
    /// Removing <b>required locked</b> content (the locked revision of the catalogue, the town, the active mystery package or the campaign, alone or together) makes the lock
    /// unusable: exactly one SFC-DEP-008 per removed package naming the package and its locked revision, no resolver (no partial view) and no substitute, also when other revisions
    /// of the removed package and unrelated content are installed. Fixed scenarios cover every locked package with and without other revisions and noise; the property covers
    /// generated combinations.
    /// </summary>
    [Fact]
    public void Property_8_removing_required_locked_content_fails_with_DEP_008_and_is_never_substituted()
    {
        foreach (var package in LockedPackages)
        {
            foreach (var others in new[] { false, true })
            {
                foreach (var noise in new[] { Noise.None, (Noise)255 })
                {
                    Assert.Null(CheckRemoval([package], others, noise, 1));
                }
            }
        }

        Assert.Null(CheckRemoval(LockedPackages, true, (Noise)255, 2));

        Gen.Int.Sample(
            seed => CheckRemovalSeed(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {CheckRemovalSeed(seed)}");
    }

    private static string? CheckRemovalSeed(int seed)
    {
        var r = new Random(seed);
        var mask = 1 + r.Next(15);
        var removed = LockedPackages.Where((_, i) => (mask & (1 << i)) != 0).ToList();
        return CheckRemoval(removed, r.Next(2) == 0, (Noise)r.Next(256), r.Next());
    }

    // ---- selected optional dependencies: once recorded in the lock, an optional dependency is required for that locked state (contracts 4.6) ----

    private static readonly string[] OptionalLockedPackages = [ExtraPackage, OptionalCase, CampaignPackage];

    private static readonly Lazy<ContentLock> OptionalLock = new(() =>
    {
        var created = ContentLockFactory.Create(FixtureValidation.Validator(), OptionalBase(), OptionalRequest());
        Assert.True(created.Succeeded, Lines(created.Diagnostics));
        Assert.Contains(new AppliedDependency(Id(OptionalCase), Id(ExtraPackage), 1, true), created.Lock!.AppliedDependencies);
        return created.Lock!;
    });

    private static List<IPackageSource> OptionalBase() => [OptionalCaseSource(1), OptionalCampaign(), Extra(1)];

    private static IPackageSource OptionalLockedSource(string package) => package switch
    {
        ExtraPackage => Extra(1),
        OptionalCase => OptionalCaseSource(1),
        _ => OptionalCampaign(),
    };

    /// <summary>Other revisions of the optional target (newer and corrupt) and of the campaign. None of them may stand in for the locked revision.</summary>
    private static List<IPackageSource> OptionalOtherRevisions(string package) => package switch
    {
        ExtraPackage => [Extra(2), Extra(3), Extra(4, corrupt: true)],
        CampaignPackage => [Cached("campaign-opt-2", () => Campaign(2, 1, new Entry(OptionalMystery, OptionalCase, 1)))],
        _ => [],
    };

    private static string? CheckOptionalRemoval(IReadOnlyCollection<string> removed, bool othersInstalled, Noise noise, int shuffleSeed) =>
        CheckRemoval(OptionalLock.Value, OptionalLockedPackages, OptionalLockedSource, OptionalOtherRevisions, removed, othersInstalled, noise & ~Noise.UnsupportedCaseRevision & ~Noise.FutureMystery, shuffleSeed);

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation.
    /// **Validates: Requirements R22.2, R22.4, R28.8**
    /// An optional dependency that the lock recorded (<c>AppliedDependency</c>) is required for that locked state: removing its target fails with exactly one SFC-DEP-008 naming the
    /// package and its locked revision, with no resolver and no substitute, also when another revision of the target is installed, with and without unrelated content, alone and together
    /// with the other locked packages.
    /// </summary>
    [Fact]
    public void Property_8_removing_a_recorded_optional_dependency_fails_with_DEP_008_and_is_never_substituted()
    {
        foreach (var others in new[] { false, true })
        {
            foreach (var noise in new[] { Noise.None, (Noise)255 })
            {
                Assert.Null(CheckOptionalRemoval([ExtraPackage], others, noise, 1));
            }
        }

        Assert.Null(CheckOptionalRemoval(OptionalLockedPackages, true, (Noise)255, 2));

        Gen.Int.Sample(
            seed => CheckOptionalRemovalSeed(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {CheckOptionalRemovalSeed(seed)}");
    }

    private static string? CheckOptionalRemovalSeed(int seed)
    {
        var r = new Random(seed);
        var mask = 1 + r.Next(7);
        var removed = OptionalLockedPackages.Where((_, i) => (mask & (1 << i)) != 0).ToList();
        return CheckOptionalRemoval(removed, r.Next(2) == 0, (Noise)r.Next(256), r.Next());
    }

    // ==== Property 6 retest through IContentResolver and ValidateLocked =================================================================================

    private static ContentLock Rebuilt(ContentLock source, Func<LockedPackage, LockedPackage> change, Func<LockedPackage, bool> keep, LockedMystery? active = null) =>
        ContentLock.Create(source.Packages.Where(keep).Select(change), null, active ?? source.ActiveMystery, source.AppliedDependencies.Where(e => keep(source.Find(e.Package)!) && keep(source.Find(e.Target)!)), null, null, null, source.TemporalPolicy, source.Tzdb);

    private static string? CheckLockResolution(int seed)
    {
        var r = new Random(seed);
        var validator = FixtureValidation.Validator();
        var variant = r.Next(6);
        var source = Clean();
        List<IPackageSource> installed = [.. Base(), .. Sources((Noise)r.Next(256), "n"), .. Sources((Later)r.Next(512))];
        Shuffle(installed, r);
        var otherDigest = new string('a', 64);
        LockedPackage Change(LockedPackage p, string id, Func<LockedPackage, LockedPackage> edit) => p.Id.Value == id ? edit(p) : p;
        string? code = null;
        string? package = null;
        ContentLock contentLock;
        switch (variant)
        {
            case 1:
                contentLock = Rebuilt(source, p => Change(p, Town, x => x with { Revision = 9 }), _ => true);
                (code, package) = (DiagnosticCodes.DepRevisionUnavailable, Town);
                break;
            case 2:
                contentLock = Rebuilt(source, p => Change(p, Town, x => x with { Digest = otherDigest }), _ => true);
                (code, package) = (DiagnosticCodes.DepDigestMismatch, Town);
                break;
            case 3:
                contentLock = Rebuilt(source, p => Change(p, Appearance, x => x with { Revision = 8 }), _ => true);
                (code, package) = (DiagnosticCodes.DepRevisionUnavailable, Appearance);
                break;
            case 4:
                contentLock = Rebuilt(source, p => Change(p, Case, x => x with { Revision = 9 }), _ => true, new LockedMystery(Id(MysteryId), Id(Case), 9));
                (code, package) = (DiagnosticCodes.DepRevisionUnavailable, Case);
                break;
            case 5:
                contentLock = Rebuilt(source, p => p, p => p.Id.Value != Town);
                break;
            default:
                contentLock = source;
                break;
        }

        var plain = validator.ValidateLocked(contentLock, Base());
        var result = validator.ValidateLocked(contentLock, installed);
        if (Lines(plain.Diagnostics) != Lines(result.Diagnostics) || plain.Succeeded != result.Succeeded)
        {
            return $"variant {variant}: the answer changed with other content installed:\n{Lines(result.Diagnostics)}\n--- clean ---\n{Lines(plain.Diagnostics)}";
        }

        if (variant == 0)
        {
            var resolver = result.Resolver;
            return result.Succeeded && resolver!.World.Entities.Count == 0 && resolver.World.AvailabilityAt(EntityId.Authored(EntityKind.Person, Id("test:person/nobody")), new WorldInstant(0)) is null
                && resolver.Packages.All(p => p.Manifest.Revision == 1) && Snapshot(plain) == Snapshot(result)
                ? null
                : "a good lock was not resolved from the locked revisions: " + Lines(result.Diagnostics);
        }

        if (variant == 5)
        {
            // a lock that is not closed: the validation of the locked set refuses it (all or nothing) and no resolver exists
            return !result.Succeeded && result.Resolver is null && result.Diagnostics.Any(d => d.Code == DiagnosticCodes.DepMissing) && !result.Diagnostics.Any(d => d.Code == DiagnosticCodes.DepRevisionUnavailable)
                ? null
                : "a lock that is not closed was usable or reported another finding: " + Lines(result.Diagnostics);
        }

        // a missing or mismatched locked revision: exactly that one finding, about that package, never a substitute
        var errors = Errors(result.Diagnostics);
        return !result.Succeeded && result.Resolver is null && errors.Count == 1 && errors[0].Code == code && errors[0].Subject.PackageId == package
            ? null
            : $"variant {variant}: expected {code} for {package}: {Lines(result.Diagnostics)}";
    }

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R11.4, R19.3, R22.2, R22.4**
    /// Retest of the lock cases of Property 6 through the real <see cref="ContentLock"/>, <c>ValidateLocked</c> and <see cref="IContentResolver"/>: a locked revision that is not
    /// installed (SFC-DEP-008, never replaced by another revision) and an installed revision with another digest (SFC-DEP-007) give exactly that finding and no resolver; a lock
    /// that is not closed gives no resolver; a good lock resolves the locked revisions and its world view (<c>IContentResolver.World</c>, built by <c>WorldView.Build</c> from the
    /// lock, its recorded edges and the installed manifests) is the same with any other content installed. All answers are equal with and without other installed content.
    /// No dated content kind exists as content before task 9.1, so the world view of these locks has no entities and its answers are empty; the availability of dated entities is
    /// retested through <c>ContentLock</c> and <c>WorldView.Build</c> in <c>StadensFall.Core.Tests</c>, and task 9.6 retests with the real kinds.
    /// </summary>
    [Fact]
    public void Property_6_retest_missing_mismatched_and_unclosed_locks_and_the_world_view_through_the_resolver()
    {
        Gen.Int.Sample(
            seed => CheckLockResolution(seed) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {CheckLockResolution(seed)}");

        for (var seed = 0; seed < 60; seed++)
        {
            Assert.Null(CheckLockResolution(seed));
        }
    }
}
