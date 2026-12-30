using System.Text;
using CsCheck;
using StadensFall.Content.Locking;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using StadensFall.TestSupport.Archive;
using Xunit;
using static StadensFall.TestSupport.Archive.ArchiveFixture;

namespace StadensFall.Content.Tests;

/// <summary>
/// Task 2.23, archive part of Property 8 (content lock isolation, requirements R22.2, R28.8, R28.9): the retest of the lock-isolation checks of
/// <c>ContentLockIsolationPropertyTests</c> with <b>real</b> archive search results (Owner, session of task 2.19). The lock is created by the real <see cref="ContentLockFactory"/> with the
/// archive set that the real <see cref="ArchiveSetResolver"/> resolves from the fixture files, opened by the real <c>ValidateLocked</c>, and read through the real
/// <see cref="PoliceArchive"/>. Nothing is mocked.
/// <para>
/// <b>Method.</b> A property takes one integer seed and builds a scenario from it. Every comparison is exact: a snapshot of the resolved archive set of the lock
/// (<c>IContentResolver.ArchiveEntries</c> with entry, digest and admission) and of every answer that the archive gives under the lock (the full search result and the opened
/// text of every fixture entry, for both career timelines, four world times and four permission views) is compared before and after the change, and against the answer of the
/// untouched store. The oracle for "what must change for a later Case" is written independently of the code under test, from the generated operations. A property that
/// found no change at all would prove nothing, so every property also asserts that a Case locked <i>after</i> the change does see it.
/// </para>
/// <para>
/// Scope: this file covers the lock-isolation part with search results and opened content. The archive part of Property 10 (reading versus acquiring, task 2.24) and the
/// Property 9 and Property 45 properties (tasks 2.25 and 2.26) are not written here.
/// </para>
/// </summary>
public sealed class ContentLockArchiveIsolationPropertyTests
{
    private const string Case = "test:pkg/case-fixture";
    private const string MysteryId = "test:mystery/scenario-fixture";
    private const string CampaignPackage = "test:pkg/campaign";
    private const int Iterations = 120;

    private static readonly AuthoredId[] FixtureFiles = [OrdinaryFile, RestrictedFile, LaterFile, EarlierPermittedFile, UnvalidatedFile, NoRuleFile];

    private static readonly WorldInstant[] Times = [new(1_000_000), new(1_500_000), new(2_500_000), new(4_500_000)];

    private static readonly PermissionView[] Views =
    [
        PermissionView.None, new([RestrictedAccess]), new([OtherAccess]), new([RestrictedAccess, OtherAccess]),
    ];

    // ==== the packages of the Case (the same fixture as the package part of Property 8) =========================================================

    internal static readonly Lazy<List<IPackageSource>> BasePackages = new(() =>
    {
        var set = PackageDiscovery.Discover(FixtureSet.Load("scenario-valid").Build()).Packages.ToDictionary(p => p.Directory.Trim('/'), p => p.Source);
        var campaign = new TestPackage(CampaignPackage, PackageType.Campaign, 1, 1)
            .WithRawDefinitions($"{{\"definitions\":[{{\"entries\":[{{\"mystery\":\"{MysteryId}\",\"package\":\"{Case}\",\"supported_revisions\":[1]}}],\"id\":\"test:campaign/official\",\"kind\":\"campaign_sequence\"}}]}}")
            .Build().Source;
        return [set["appearance"], set["town"], set["case"], campaign];
    });

    internal static ContentLockRequest Request() => new(Id(MysteryId), Id(Case), Id(CampaignPackage));

    private static IPackageSource NoisePackage(int n) => new TestPackage($"test:pkg/noise-archive-{n}", PackageType.TownExtension).Build().Source;

    // ==== one scenario: a store, the lock that is taken from it, and the answers under that lock ====================================================

    /// <summary>The lock of the first Case, created from <paramref name="store"/> by the real factory, and the validated resolver of it.</summary>
    private static (ContentLock Lock, IContentResolver Resolver) Take(ArchiveContentStore store, IEnumerable<IPackageSource>? extra = null)
    {
        var validator = FixtureValidation.Validator();
        var created = ContentLockFactory.Create(validator, [.. BasePackages.Value, .. extra ?? []], Request(), archiveEntries: SetForCase1(store.Current));
        Assert.True(created.Succeeded, string.Join("\n", created.Diagnostics.Select(d => d.Code + " " + d.Message)));
        return (created.Lock!, Open(created.Lock!, extra));
    }

    internal static IContentResolver Open(ContentLock contentLock, IEnumerable<IPackageSource>? extra = null)
    {
        var opened = FixtureValidation.Validator().ValidateLocked(contentLock, [.. BasePackages.Value, .. extra ?? []]);
        Assert.True(opened.Succeeded, string.Join("\n", opened.Diagnostics.Select(d => d.Code + " " + d.Message)));
        return opened.Resolver!;
    }

    private static ArchiveEntryId Authored(AuthoredId id) => ArchiveEntryId.Authored(id);

    /// <summary>Everything that a consumer can observe from the archive under the lock of the resolver.</summary>
    private static string Answers(PoliceArchive archive, IContentResolver resolver)
    {
        var text = new StringBuilder("set ");
        text.Append(string.Join(",", resolver.ArchiveEntries.Select(e => $"{e.Entry}@{e.Digest}:{e.Admission}")));
        var played = Played(Revision2).EntryId;
        var openable = FixtureFiles.Select(Authored).Append(played).ToList();
        foreach (var timeline in new[] { EmptyTimeline(), TimelineAfterCase1() })
        {
            foreach (var now in Times)
            {
                foreach (var view in Views)
                {
                    text.Append("\nS ").Append(timeline.Revision.Value).Append(' ').Append(now.Milliseconds).Append(' ').Append(Array.IndexOf(Views, view));
                    foreach (var term in new string?[] { null, "hamnen", "bruksgatan", "akt" })
                    {
                        var result = archive.Search(new ArchiveQuery(term), resolver.Lock, timeline, now, view);
                        text.Append(" [").Append(term).Append(": ").Append(string.Join(";", result.Hits.Select(h => h.Id + "=" + h.Title))).Append(']');
                    }

                    foreach (var id in openable)
                    {
                        var document = archive.Open(id, resolver.Lock, timeline, now, view);
                        text.Append(" {").Append(id.Value).Append(document is null ? "-" : "=" + document.Title + "/" + document.Text + "/" + document.ContextText).Append('}');
                    }
                }
            }
        }

        return text.ToString();
    }

    // ==== operations on the installed archive content (after the lock was taken) ===============================================================

    private enum Op
    {
        CorrectOrdinary,
        CorrectRestricted,
        CorrectEarlierPermitted,
        AddNewFile,
        RemoveLaterFile,
        RemoveNoRuleFile,
        RemoveUnvalidatedFile,
        ReinstallUnchanged,
        AddFileWithLockedTitle,
        GiveNoRuleFileARule,
        TakeAwayRuleOfRestricted,
    }

    /// <summary>
    /// The oracle, written from the operations and not from the archive: a Case that is locked <i>afterwards</i> resolves another set exactly when an operation installed another
    /// revision or file that the Case admits, or dropped one that it admitted. The one operation that another one can undo is giving the no-rule file a rule, which the
    /// removal of that file afterwards takes back.
    /// </summary>
    private static bool ExpectedLaterChange(IEnumerable<Op> ops)
    {
        var other = false;
        var ruleGiven = false;
        foreach (var op in ops)
        {
            switch (op)
            {
                case Op.GiveNoRuleFileARule:
                    ruleGiven = true;
                    break;
                case Op.RemoveNoRuleFile:
                    ruleGiven = false;
                    break;
                case Op.CorrectOrdinary or Op.CorrectRestricted or Op.CorrectEarlierPermitted or Op.AddNewFile or Op.AddFileWithLockedTitle or Op.TakeAwayRuleOfRestricted:
                    other = true;
                    break;
            }
        }

        return other || ruleGiven;
    }

    private static void Apply(ArchiveContentStore store, Op op, int n)
    {
        var open = new ArchiveAvailability(new WorldInstant(0), null, null);
        switch (op)
        {
            case Op.CorrectOrdinary:
                store.Install(new AuthoredHistoricalFile(OrdinaryFile, "Inbrott i Bruksgatan 1998", $"Rättad text {n}.", open, contextText: "Ur polisens arkiv."));
                break;
            case Op.CorrectRestricted:
                store.Install(new AuthoredHistoricalFile(RestrictedFile, $"Brand vid hamnen 2003 (rättad {n})", "Rättad.", open, n % 2 == 0 ? OtherAccess : null));
                break;
            case Op.CorrectEarlierPermitted:
                store.Install(new AuthoredHistoricalFile(EarlierPermittedFile, "Gammalt vittnesmål", $"Rättat vittnesmål {n}.", EarlierPermitted().Availability));
                break;
            case Op.AddNewFile:
                store.Install(new AuthoredHistoricalFile(Id($"test:archive/ny-akt-{n}"), $"Ny akt {n}", "Tillkom efter låsningen.", open));
                break;
            case Op.RemoveLaterFile:
                store.Remove(LaterFile);
                break;
            case Op.RemoveNoRuleFile:
                store.Remove(NoRuleFile);
                break;
            case Op.RemoveUnvalidatedFile:
                store.Remove(UnvalidatedFile);
                break;
            case Op.ReinstallUnchanged:
                foreach (var file in store.Current.ToList())
                {
                    store.Install(file);
                }

                break;
            case Op.AddFileWithLockedTitle:
                store.Install(new AuthoredHistoricalFile(Id($"test:archive/skuggakt-{n}"), "Brand vid hamnen 2003", "En till akt med samma rubrik.", open));
                break;
            case Op.GiveNoRuleFileARule:
                store.Install(new AuthoredHistoricalFile(NoRuleFile, "Akt utan tillgänglighetsregel", $"Fick en regel {n}.", open));
                break;
            case Op.TakeAwayRuleOfRestricted:
                store.Install(new AuthoredHistoricalFile(RestrictedFile, "Brand vid hamnen 2003", "Utredningen lades ned. Orsaken förblev oklar.", ArchiveAvailability.Never, RestrictedAccess));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(op), op, null);
        }
    }

    private sealed record Spec(int InstallShuffle, List<Op> Ops, int NoiseBefore, int NoiseAfter);

    private static Spec SpecOf(int seed)
    {
        var r = new Random(seed);
        var ops = Enumerable.Range(0, 1 + r.Next(6)).Select(_ => (Op)r.Next(Enum.GetValues<Op>().Length)).ToList();
        return new Spec(r.Next(), ops, r.Next(4), r.Next(4));
    }

    private static string Describe(Spec s) => $"install order seed {s.InstallShuffle}, ops [{string.Join(", ", s.Ops)}], package noise {s.NoiseBefore}/{s.NoiseAfter}";

    private static ArchiveContentStore ShuffledStore(int seed)
    {
        var files = AllFiles().ToList();
        var r = new Random(seed);
        for (var i = files.Count - 1; i > 0; i--)
        {
            var j = r.Next(i + 1);
            (files[i], files[j]) = (files[j], files[i]);
        }

        var store = new ArchiveContentStore();
        foreach (var file in files)
        {
            store.Install(file);
        }

        return store;
    }

    private static List<IPackageSource> Noise(int count) => [.. Enumerable.Range(0, count).Select(NoisePackage)];

    // ==== Property 8, archive part, 1: installing, correcting, adding, removing unlocked content and reordering never changes the answers ===========

    private static string? CheckInstallation(Spec s)
    {
        var clean = Fixture();
        var store = ShuffledStore(s.InstallShuffle);
        var (contentLock, resolver) = Take(store, Noise(s.NoiseBefore));
        var archive = new PoliceArchive(store);

        // the lock does not depend on the order in which the files were installed
        if (!contentLock.Equals(clean.Lock) || !resolver.ArchiveEntries.SequenceEqual(clean.Resolver.ArchiveEntries))
        {
            return "the lock or its archive set depends on the installation order or on unrelated packages";
        }

        var expected = Answers(clean.Archive, clean.Resolver);
        var before = Answers(archive, resolver);
        if (before != expected)
        {
            return "the answers at creation differ from the answers of the untouched store:\n" + before + "\n--- expected ---\n" + expected;
        }

        var n = 0;
        foreach (var op in s.Ops)
        {
            Apply(store, op, ++n);
        }

        var reopened = Open(contentLock, Noise(s.NoiseAfter));
        var after = Answers(archive, reopened);
        if (after != expected)
        {
            return "the answers under the lock changed after the installations:\n" + after + "\n--- expected ---\n" + expected;
        }

        if (!reopened.ArchiveEntries.SequenceEqual(contentLock.ArchiveEntries) || archive.MissingEntries(contentLock).Count != 0)
        {
            return "the resolved archive set or its availability changed";
        }

        // the changes are real: a Case that is locked afterwards resolves another set exactly when an operation installed another revision or file that the Case admits
        var later = SetForCase1(store.Current);
        var changed = !later.SequenceEqual(contentLock.ArchiveEntries);
        return changed != ExpectedLaterChange(s.Ops) ? $"a later Case resolves {(changed ? "another" : "the same")} set, which the operations do not explain" : null;
    }

    private sealed record Clean(ContentLock Lock, IContentResolver Resolver, PoliceArchive Archive);

    private static readonly Lazy<Clean> CleanScenario = new(() =>
    {
        var store = Store();
        var (contentLock, resolver) = Take(store);
        return new Clean(contentLock, resolver, new PoliceArchive(store));
    });

    private static Clean Fixture() => CleanScenario.Value;

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation (archive part).
    /// **Validates: Requirements R22.2, R28.8, R28.9**
    /// For generated installation orders and generated operations after the lock (corrected, new, shadowing and newly admitted files, removal of unlocked files, a reinstallation
    /// in another order, and unrelated packages) every search result and every opened document under the lock, and the resolved archive set of the lock, equal the answers of the untouched store.
    /// </summary>
    [Fact]
    public void Property_8_installing_correcting_adding_removing_and_reordering_archive_content_never_changes_the_answers_under_the_lock()
    {
        Gen.Int.Sample(
            seed => CheckInstallation(SpecOf(seed)) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {Describe(SpecOf(seed))} => {CheckInstallation(SpecOf(seed))}");
    }

    [Fact]
    public void Property_8_fixed_scenarios_cover_every_operation_alone_and_all_together()
    {
        var specs = Enum.GetValues<Op>().Select(op => new Spec(1, [op], 0, 1)).ToList();
        specs.Add(new Spec(2, [.. Enum.GetValues<Op>()], 3, 3));
        specs.Add(new Spec(3, [.. Enum.GetValues<Op>().OrderDescending()], 0, 0));
        specs.Add(new Spec(4, [], 0, 0));
        foreach (var spec in specs)
        {
            Assert.True(CheckInstallation(spec) is null, $"{Describe(spec)} => {CheckInstallation(spec)}");
        }
    }

    // ==== Property 8, archive part, 2: removing locked content is reported, never substituted, and the exact revision restores it ================

    private sealed record RemovalSpec(int Mask, bool CorrectionInstalled, bool ByRevision);

    private static RemovalSpec RemovalOf(int seed)
    {
        var r = new Random(seed);
        return new RemovalSpec(1 + r.Next(7), r.Next(2) == 0, r.Next(2) == 0);
    }

    private static string? CheckRemoval(RemovalSpec s)
    {
        var clean = Fixture();
        var store = Store();
        var (contentLock, resolver) = Take(store);
        var archive = new PoliceArchive(store);
        var expected = Answers(clean.Archive, clean.Resolver);

        AuthoredId[] locked = [OrdinaryFile, RestrictedFile, EarlierPermittedFile];
        var removed = locked.Where((_, i) => (s.Mask & (1 << i)) != 0).ToList();
        var originals = removed.ToDictionary(id => id, id => store.Current.Single(f => f.Id == id));
        foreach (var id in removed)
        {
            if (s.CorrectionInstalled)
            {
                Apply(store, id == OrdinaryFile ? Op.CorrectOrdinary : id == RestrictedFile ? Op.CorrectRestricted : Op.CorrectEarlierPermitted, 7);
            }

            if (s.ByRevision)
            {
                store.RemoveRevision(id, originals[id].Digest);
            }
            else
            {
                store.Remove(id);
            }
        }

        // exactly the removed locked revisions are reported, in lock order, and no archive call answers: no substitute, whatever else is installed
        var missing = archive.MissingEntries(contentLock).Select(e => e.Entry).Order(Comparer<AuthoredId>.Create((a, b) => string.CompareOrdinal(a.Value, b.Value))).ToList();
        var expectedMissing = removed.Order(Comparer<AuthoredId>.Create((a, b) => string.CompareOrdinal(a.Value, b.Value))).ToList();
        if (!missing.SequenceEqual(expectedMissing))
        {
            return $"missing [{string.Join(", ", missing)}] but expected [{string.Join(", ", expectedMissing)}]";
        }

        foreach (var view in Views)
        {
            if (!Throws(() => archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), Times[1], view))
                || !Throws(() => archive.Open(Authored(OrdinaryFile), contentLock, EmptyTimeline(), Times[1], view)))
            {
                return "an archive call answered although a locked revision is missing";
            }
        }

        // the package part of the lock is not affected, and the set recorded in the lock is the same
        if (!Open(contentLock).ArchiveEntries.SequenceEqual(contentLock.ArchiveEntries))
        {
            return "the lock changed";
        }

        // installing the exact locked revisions again restores every answer: the content is addressed by its digest
        foreach (var file in originals.Values)
        {
            store.Install(file);
        }

        var restored = Answers(archive, resolver);
        return restored != expected ? "the answers differ after the exact revisions were installed again:\n" + restored + "\n--- expected ---\n" + expected : null;
    }

    private static bool Throws(Action call)
    {
        try
        {
            call();
            return false;
        }
        catch (LockedArchiveContentMissingException)
        {
            return true;
        }
    }

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation (archive part, removal of locked content).
    /// **Validates: Requirements R22.4, R28.8, R28.9**
    /// Removing a locked archive file, or only its locked revision, with or without a corrected revision installed, is reported for exactly the removed entries and no search or opening answers
    /// from another revision. The same holds as for a removed locked package (SFC-DEP-008): there is no substitute.
    /// </summary>
    [Fact]
    public void Property_8_removing_locked_archive_content_is_reported_and_never_substituted()
    {
        Gen.Int.Sample(
            seed => CheckRemoval(RemovalOf(seed)) is null,
            iter: Iterations,
            print: seed => $"seed {seed}: {RemovalOf(seed)} => {CheckRemoval(RemovalOf(seed))}");
    }

    [Fact]
    public void Property_8_fixed_removals_cover_every_combination()
    {
        for (var mask = 1; mask <= 7; mask++)
        {
            foreach (var corrected in new[] { false, true })
            {
                foreach (var byRevision in new[] { false, true })
                {
                    var spec = new RemovalSpec(mask, corrected, byRevision);
                    Assert.True(CheckRemoval(spec) is null, $"{spec} => {CheckRemoval(spec)}");
                }
            }
        }
    }

    // ==== the lock's mystery is the authoritative Case identity (Owner decision 7, 2026-12-30) ==================================================

    [Fact]
    public void The_factory_refuses_an_archive_set_that_was_resolved_for_another_Case_and_creates_no_lock()
    {
        var validator = FixtureValidation.Validator();
        var packages = BasePackages.Value;

        // a set for a Case that is not the mystery of the request, whether it is a real Case of the fixture career or any other identity
        foreach (var other in new[] { Case2, Id("test:mystery/annan") })
        {
            var wrong = ArchiveSetResolver.Resolve(AllFiles(), other, Case2Start);
            Assert.NotEmpty(wrong);
            var thrown = Assert.Throws<ArgumentException>(() => ContentLockFactory.Create(validator, packages, Request(), archiveEntries: wrong));
            Assert.Equal("archiveEntries", thrown.ParamName);
        }

        // the set that was resolved for the request's own mystery is accepted and is what the lock records
        var created = ContentLockFactory.Create(validator, packages, Request(), archiveEntries: SetForCase1());
        Assert.True(created.Succeeded);
        Assert.Equal(SetForCase1().ToList(), created.Lock!.ArchiveEntries.ToList());
        Assert.Equal(Request().Mystery, created.Lock.ActiveMystery.Mystery);
        Assert.Equal(Case1, Request().Mystery);
    }

    // ==== the answers are real, not empty =======================================================================================================

    [Fact]
    public void The_compared_answers_contain_real_search_results_and_documents()
    {
        var clean = Fixture();
        Assert.Equal(3, clean.Lock.ArchiveEntries.Count);
        var restricted = clean.Archive.Search(new ArchiveQuery(), clean.Lock, EmptyTimeline(), Times[1], new PermissionView([RestrictedAccess]));
        Assert.Equal([RestrictedFile.Value, EarlierPermittedFile.Value, OrdinaryFile.Value], restricted.Hits.Select(h => h.Id.Value));
        Assert.Equal(Ordinary().Text, clean.Archive.Open(Authored(OrdinaryFile), clean.Lock, EmptyTimeline(), Times[1], PermissionView.None)!.Text);
        Assert.Contains("Inbrott i Bruksgatan 1998", Answers(clean.Archive, clean.Resolver));
    }
}
