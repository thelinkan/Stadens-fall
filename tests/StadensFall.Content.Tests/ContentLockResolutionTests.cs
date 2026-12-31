using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Locking;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Core.Identity;
using StadensFall.Core.World;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// The Content_Lock and lock-aware content resolution (task 2.18, requirements R22.1, R22.2, R22.4, R28.8, R52.1, R20.6; contracts 4.6, 6, 8.4, 8.4a and 8.7). The packages
/// are those of <c>tests/fixtures/content/scenario-valid</c> (a catalogue, a town that depends on it and a mystery that depends on the town) with a campaign package that
/// sequences the mystery, and in-memory test packages. The properties that quantify over generated installations are task 2.19.
/// </summary>
public sealed class ContentLockResolutionTests
{
    private const string Case = "test:pkg/case-fixture";
    private const string Town = "test:pkg/town";
    private const string Appearance = "test:pkg/appearance";
    private const string CampaignPackage = "test:pkg/campaign";
    private const string MysteryId = "test:mystery/scenario-fixture";
    private const string MysteryFile = "case/definitions/mystery.json";

    private static AuthoredId Id(string text) => TestSupport.Id(text);

    private static Dictionary<string, IPackageSource> PackagesOf(FixtureSet set) =>
        PackageDiscovery.Discover(set.Build()).Packages.ToDictionary(p => p.Directory.Trim('/'), p => p.Source);

    private static List<IPackageSource> Scenario() => [.. PackagesOf(FixtureSet.Load("scenario-valid")).Values];

    // The campaign that sequences the mystery of the scenario fixture (position 0), followed by the given entries.
    private static InMemoryPackageSource ScenarioCampaign(int revision = 1, int compatibleSince = 1, params Entry[] more) =>
        Campaign(revision, compatibleSince, [new Entry(MysteryId, Case, 1), .. more]);

    private static List<IPackageSource> Installed(params Entry[] future) => [.. Scenario(), ScenarioCampaign(1, 1, future)];

    private static ContentLockRequest Request() => new(Id(MysteryId), Id(Case), Id(CampaignPackage));

    private static LockedMystery Active() => new(Id(MysteryId), Id(Case), 1);

    private static ContentLockResult Create(IEnumerable<IPackageSource> installed, ContentLockRequest? request = null) =>
        ContentLockFactory.Create(FixtureValidation.Validator(), installed, request ?? Request());

    private static ContentLock TakeLock(IEnumerable<IPackageSource> installed, ContentLockRequest? request = null)
    {
        var created = Create(installed, request);
        Assert.True(created.Succeeded, "LOCK REFUSED: " + string.Join(" | ", created.Diagnostics));
        return created.Lock!;
    }

    private static ContentLockResult Refused(IEnumerable<IPackageSource> installed, ContentLockRequest? request = null)
    {
        var created = Create(installed, request);
        Assert.False(created.Succeeded);
        Assert.Null(created.Lock);
        Assert.NotEmpty(created.Diagnostics);
        return created;
    }

    // A lock that is written by hand from the loadable packages of a set, so that a test can lock content that creation would refuse (the validation of a lock never trusts the lock).
    private static ContentLock LockOf(IEnumerable<IPackageSource> sources, LockedMystery active, IEnumerable<AppliedDependency>? edges = null, int policy = 2, string tzdb = "2026f")
    {
        var manifests = FixtureValidation.Validator().Validate(sources).Candidates.Select(p => p.Manifest).ToList();
        return ContentLock.Create(manifests.Select(m => new LockedPackage(m.PackageId, m.Revision, m.Integrity.PackageDigest)), null, active, edges, null, null, null, policy, tzdb);
    }

    private static List<Diagnostic> Errors(IEnumerable<Diagnostic> diagnostics) => diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    private static List<string> Names(IEnumerable<LockedPackage> packages) => [.. packages.Select(p => p.Id.Value)];

    // ---- creating a lock ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_lock_records_the_closure_of_the_case_roots_with_exact_revisions_digests_the_active_mystery_the_applied_edges_the_catalogue_and_the_temporal_policy()
    {
        var @lock = TakeLock(Installed());

        Assert.Equal([Appearance, CampaignPackage, Case, Town], Names(@lock.Packages));
        Assert.All(@lock.Packages, p => Assert.Equal(1, p.Revision));
        var validated = FixtureValidation.Validator().Validate(Installed());
        foreach (var package in validated.UsablePackages)
        {
            Assert.Equal(package.Manifest.Integrity.PackageDigest, @lock.Find(package.Manifest.PackageId)!.Digest);
        }

        Assert.Equal(new LockedMystery(Id(MysteryId), Id(Case), 1), @lock.ActiveMystery);
        Assert.Contains(new AppliedDependency(Id(Case), Id(Town), 1, false), @lock.AppliedDependencies);
        Assert.All(@lock.AppliedDependencies, e => Assert.False(e.Optional));
        Assert.Equal([Appearance], @lock.Catalogues.Select(p => p.Id.Value));
        Assert.Equal(NodaTimeCivilTimeRules.Instance.PolicyVersion, @lock.TemporalPolicy);
        Assert.Equal("2026f", @lock.Tzdb);
        Assert.Null(@lock.GeneratorVersion);
        Assert.Empty(@lock.GenerationInputs);
        Assert.Empty(@lock.ArchiveEntries);
    }

    [Fact]
    public void The_lock_holds_only_the_closure_of_the_roots_and_an_explicitly_selected_root_adds_its_own_closure()
    {
        var extra = new TestPackage("test:pkg/extra", PackageType.TownExtension).Build().Source;
        var installed = new List<IPackageSource>([.. Installed(), extra]);

        Assert.DoesNotContain(TakeLock(installed).Packages, p => p.Id.Value == "test:pkg/extra");
        var selected = TakeLock(installed, Request() with { AdditionalRoots = [Id("test:pkg/extra")] });
        Assert.Contains(selected.Packages, p => p.Id.Value == "test:pkg/extra");
    }

    // ---- Owner decision 3 (round 2): closure-scoped creation -------------------------------------------------------------------------------

    [Fact]
    public void Unrelated_invalid_installed_packages_do_not_prevent_creation_although_global_validation_fails()
    {
        // an unrelated package that loads but fails validation (missing dependency), one that does not load at all, and a revision installed twice with different digests
        var broken = new TestPackage("test:pkg/broken", PackageType.TownExtension).DependsOn("test:pkg/ghost", 1).Build().Source;
        var garbage = new InMemoryPackageSource().Add("manifest.json", "{ not json");
        var twiceA = new TestPackage("test:pkg/twice", PackageType.TownExtension).Resource("resources/a.txt", "a").Build().Source;
        var twiceB = new TestPackage("test:pkg/twice", PackageType.TownExtension).Resource("resources/a.txt", "b").Build().Source;
        var installed = new List<IPackageSource>([.. Installed(), broken, garbage, twiceA, twiceB]);

        var whole = FixtureValidation.Validator().Validate(installed);
        Assert.True(whole.HasErrors);
        Assert.Empty(whole.UsablePackages);

        var @lock = TakeLock(installed);
        Assert.Equal([Appearance, CampaignPackage, Case, Town], Names(@lock.Packages));
        Assert.Equal(@lock, TakeLock(Installed()));
    }

    [Fact]
    public void Invalid_content_inside_the_closure_prevents_creation()
    {
        // a closure package with a missing required dependency
        var ghost = FixtureSet.Load("scenario-valid").EditManifest("town", m => m with { Dependencies = [.. m.Dependencies, new PackageDependency(Id("test:pkg/ghost"), 1, null, false)] });
        Assert.Contains(Refused([.. PackagesOf(ghost).Values, ScenarioCampaign()]).Diagnostics, d => d.Code == DiagnosticCodes.DepMissing);

        // an invalid active mystery: a deadline that is not after its start
        var window = FixtureSet.Load("scenario-valid").EditDefinition(MysteryFile, MysteryId, d => d["deadline"] = "2031-01-01T08:00:00+01:00");
        Assert.Contains(Refused([.. PackagesOf(window).Values, ScenarioCampaign()]).Diagnostics, d => d.Code == DiagnosticCodes.HistDeadlineNotAfterStart);

        // a closure package that does not load (a file with another content than the manifest lists): it is relevant, so its own errors are reported
        var packages = PackagesOf(FixtureSet.Load("scenario-valid"));
        var corrupt = new InMemoryPackageSource();
        foreach (var file in packages["town"].ListFiles())
        {
            var bytes = packages["town"].ReadFile(file.Path, long.MaxValue);
            corrupt.Add(file.Path, file.Path == "definitions/people.json" ? [.. bytes, (byte)' '] : bytes);
        }

        var refused = Refused([packages["appearance"], corrupt, packages["case"], ScenarioCampaign()]);
        Assert.Contains(refused.Diagnostics, d => d.Code == DiagnosticCodes.FileIntegrityMismatch && d.Subject.PackageId == Town);

        // a closure package installed twice
        Assert.Contains(Refused([.. Installed(), PackagesOf(FixtureSet.Load("scenario-valid"))["town"]]).Diagnostics, d => d.Code == DiagnosticCodes.RefDuplicateDefinition);

        // the mystery package is not installed
        Assert.Contains(Refused([packages["appearance"], packages["town"], ScenarioCampaign()]).Diagnostics, d => d.Code == DiagnosticCodes.DepMissing);

        // the campaign is not installed
        Assert.Contains(Refused(Scenario()).Diagnostics, d => d.Code == DiagnosticCodes.DepMissing && d.Message.Contains("campaign", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void A_campaign_without_an_entry_for_the_active_mystery_prevents_creation()
    {
        var elsewhere = Campaign(1, 1, E2(1));
        var refused = Refused([.. Scenario(), elsewhere]);
        Assert.Contains(refused.Diagnostics, d => d.Code == DiagnosticCodes.HistActiveMysteryNotInSequence);

        // an entry that names the mystery in another package is not an entry for this package
        var otherPackage = Campaign(1, 1, new Entry(MysteryId, "test:pkg/other", 1));
        Assert.Contains(Refused([.. Scenario(), otherPackage]).Diagnostics, d => d.Code == DiagnosticCodes.HistActiveMysteryNotInSequence);
    }

    [Fact]
    public void A_resolution_of_the_closure_that_does_not_stabilise_gives_no_lock()
    {
        TestPackage[] oscillating =
        [
            new("acme:pkg/p", revision: 1, compatibleSince: 1),
            new TestPackage("acme:pkg/p", revision: 2, compatibleSince: 1).DependsOn("acme:pkg/q", 1, max: 1),
            new("acme:pkg/q", revision: 1, compatibleSince: 1),
            new TestPackage("acme:pkg/q", revision: 2, compatibleSince: 1).DependsOn("acme:pkg/p", 1, max: 1),
        ];
        var installed = new List<IPackageSource>([.. Installed(), .. oscillating.Select(p => (IPackageSource)p.Build().Source)]);

        // unselected, the oscillating packages are unrelated and the lock is created
        Assert.True(Create(installed).Succeeded);

        // selected as a root, they are part of the closure: the blocking SFC-DEP-003 and no lock
        var refused = Refused(installed, Request() with { AdditionalRoots = [Id("acme:pkg/p"), Id("acme:pkg/q")] });
        Assert.Contains(refused.Diagnostics, d => d.Code == DiagnosticCodes.DepConflictingConstraints && d.Message.Contains("did not stabilise", StringComparison.Ordinal));
    }

    // ---- validating exactly the locked closure --------------------------------------------------------------------------------------------

    [Fact]
    public void The_resolver_answers_every_query_from_the_locked_revisions()
    {
        var @lock = TakeLock(Installed());
        var result = FixtureValidation.Validator().ValidateLocked(@lock, Installed());

        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        Assert.Empty(Errors(result.Diagnostics));
        var resolver = result.Resolver!;
        Assert.Equal(@lock, resolver.Lock);
        Assert.Equal([Appearance, CampaignPackage, Town, Case], resolver.Packages.Select(p => p.Manifest.PackageId.Value)); // dependencies first
        Assert.Equal(1, resolver.Package(Id(Town))!.Manifest.Revision);
        Assert.Null(resolver.Package(Id("test:pkg/nothing")));
        Assert.Equal("mystery", resolver.Definition(Id(MysteryId))!.Kind);
        Assert.Null(resolver.Definition(Id("test:mystery/unknown")));
        Assert.Empty(resolver.ArchiveEntries);
        Assert.Empty(resolver.World.Entities);
    }

    [Fact]
    public void Invalid_unrelated_installed_content_never_affects_the_locked_closure()
    {
        var @lock = TakeLock(Installed());

        // an unrelated package that loads but fails validation (missing dependency), and one that does not load at all
        var broken = new TestPackage("test:pkg/broken", PackageType.TownExtension).DependsOn("test:pkg/ghost", 1).Build().Source;
        var garbage = new InMemoryPackageSource().Add("manifest.json", "{ not json");
        var installed = new List<IPackageSource>([.. Installed(), broken, garbage]);

        // validating the whole installed set is all or nothing and fails ...
        var whole = FixtureValidation.Validator().Validate(installed);
        Assert.True(whole.HasErrors);
        Assert.Empty(whole.UsablePackages);

        // ... but the exact locked closure is validated on its own and is usable
        var result = FixtureValidation.Validator().ValidateLocked(@lock, installed);
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        Assert.Empty(Errors(result.Diagnostics));
        Assert.DoesNotContain(result.Diagnostics, d => d.Subject.PackageId is "test:pkg/broken" or "test:pkg/ghost");
        Assert.Equal(4, result.Resolver!.Packages.Count);
    }

    [Fact]
    public void An_unrelated_installed_package_with_an_overflowing_schema_version_never_disturbs_a_locked_case()
    {
        // M01 post-gate review (2026-12-30), finding 3: such a package used to throw an OverflowException from the loader.
        var @lock = TakeLock(Installed());
        var before = FixtureValidation.Validator().ValidateLocked(@lock, Installed());
        Assert.True(before.Succeeded, string.Join("; ", before.Diagnostics));

        var overflow = new TestPackage("test:pkg/overflow", PackageType.TownExtension).Build().Source;
        overflow.Add("manifest.json", System.Text.Encoding.UTF8.GetString(overflow.ReadFile("manifest.json", long.MaxValue)).Replace("\"schema_version\": 1", "\"schema_version\": 3000000000", StringComparison.Ordinal));
        var installed = new List<IPackageSource>([.. Installed(), overflow]);

        var whole = FixtureValidation.Validator().Validate(installed);
        Assert.Contains(whole.Diagnostics, d => d.Code == DiagnosticCodes.SchemaUnsupportedVersion);

        var after = FixtureValidation.Validator().ValidateLocked(@lock, installed);
        Assert.True(after.Succeeded, string.Join("; ", after.Diagnostics));
        Assert.Empty(Errors(after.Diagnostics));
        Assert.DoesNotContain(after.Diagnostics, d => d.Subject.PackageId == "test:pkg/overflow");
        Assert.Equal(before.Resolver!.Packages.Select(p => (p.Manifest.PackageId, p.Manifest.Revision, p.Manifest.Integrity.PackageDigest)), after.Resolver!.Packages.Select(p => (p.Manifest.PackageId, p.Manifest.Revision, p.Manifest.Integrity.PackageDigest)));
    }

    [Fact]
    public void A_newer_revision_installed_after_the_lock_never_changes_resolution_under_the_lock()
    {
        var @lock = TakeLock(Installed());

        var next = FixtureSet.Load("scenario-valid")
            .EditManifest("town", m => m with { Revision = 2 })
            .EditManifest("case", m => m with { Revision = 2 });
        var newer = PackagesOf(next);
        var installed = new List<IPackageSource>([.. Installed(), newer["town"], newer["case"]]);

        // the newest installed revision of the town is 2 (the campaign supports revision 1 of the mystery only, so the global set is not valid) ...
        Assert.Contains(FixtureValidation.Validator().Validate(installed).Candidates, p => p.Manifest.PackageId.Value == Town && p.Manifest.Revision == 2);

        // ... and the lock still resolves revision 1, for the packages, the definitions and the availability
        var resolver = FixtureValidation.Validator().ValidateLocked(@lock, installed).Resolver!;
        Assert.All(resolver.Packages, p => Assert.Equal(1, p.Manifest.Revision));
        Assert.Equal(1, resolver.Package(Id(Case))!.Manifest.Revision);
        Assert.Equal(1, resolver.Definition(Id(MysteryId))!.Sources.Single().Revision);
    }

    [Fact]
    public void A_locked_revision_that_is_not_installed_is_dep_008_and_is_never_replaced()
    {
        var @lock = TakeLock(Installed());
        var newer = PackagesOf(FixtureSet.Load("scenario-valid").EditManifest("town", m => m with { Revision = 2 }));
        var installed = PackagesOf(FixtureSet.Load("scenario-valid")).Where(p => p.Key != "town").Select(p => p.Value).Append(newer["town"]).Append(ScenarioCampaign()).ToList();

        var result = FixtureValidation.Validator().ValidateLocked(@lock, installed);

        Assert.False(result.Succeeded);
        Assert.Null(result.Resolver);
        var finding = Assert.Single(Errors(result.Diagnostics));
        Assert.Equal(DiagnosticCodes.DepRevisionUnavailable, finding.Code);
        Assert.Equal(Town, finding.Subject.PackageId);
        Assert.Equal(1, finding.Subject.Revision);
    }

    [Fact]
    public void A_missing_active_mystery_package_is_dep_008()
    {
        var @lock = TakeLock(Installed());
        var packages = PackagesOf(FixtureSet.Load("scenario-valid"));
        var result = FixtureValidation.Validator().ValidateLocked(@lock, [packages["appearance"], packages["town"], ScenarioCampaign()]);

        Assert.False(result.Succeeded);
        var finding = Assert.Single(Errors(result.Diagnostics));
        Assert.Equal(DiagnosticCodes.DepRevisionUnavailable, finding.Code);
        Assert.Equal(Case, finding.Subject.PackageId);
    }

    [Fact]
    public void An_installed_revision_with_another_digest_than_the_lock_is_dep_007()
    {
        var @lock = TakeLock(Installed());
        var changed = FixtureSet.Load("scenario-valid").Replace("town/definitions/people.json", "Anna Prov", "Anna Prov (ändrad)");
        var installed = new List<IPackageSource>([.. PackagesOf(changed).Values, ScenarioCampaign()]);

        var result = FixtureValidation.Validator().ValidateLocked(@lock, installed);

        Assert.False(result.Succeeded);
        var finding = Assert.Single(Errors(result.Diagnostics));
        Assert.Equal(DiagnosticCodes.DepDigestMismatch, finding.Code);
        Assert.Equal(Town, finding.Subject.PackageId);
    }

    [Fact]
    public void A_locked_revision_that_is_installed_but_corrupt_reports_its_own_errors_and_is_not_usable()
    {
        var @lock = TakeLock(Installed());
        var packages = PackagesOf(FixtureSet.Load("scenario-valid"));
        var corrupt = new InMemoryPackageSource();
        foreach (var file in packages["town"].ListFiles())
        {
            var bytes = packages["town"].ReadFile(file.Path, long.MaxValue);
            corrupt.Add(file.Path, file.Path == "definitions/people.json" ? [.. bytes, (byte)' '] : bytes);
        }

        var installed = new List<IPackageSource> { packages["appearance"], corrupt, packages["case"], ScenarioCampaign() };
        var result = FixtureValidation.Validator().ValidateLocked(@lock, installed);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.FileIntegrityMismatch && d.Subject.PackageId == Town);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.DepRevisionUnavailable);
    }

    [Fact]
    public void A_locked_package_whose_file_changes_between_two_reads_is_reported_and_never_resolved_with_the_changed_content()
    {
        // M01 post-gate review (2026-12-30), finding 4: validating a lock reads every locked package more than once. A change between the reads must be reported.
        var @lock = TakeLock(Installed());
        var packages = PackagesOf(FixtureSet.Load("scenario-valid"));
        var original = packages["town"].ReadFile("definitions/people.json", long.MaxValue);
        var town = new ChangingSource(packages["town"], "definitions/people.json", [.. original, (byte)' ']);

        var result = FixtureValidation.Validator().ValidateLocked(@lock, new List<IPackageSource> { packages["appearance"], town, packages["case"], ScenarioCampaign() });

        Assert.False(result.Succeeded);
        Assert.Null(result.Resolver);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.FileIntegrityMismatch && d.Subject.PackageId == Town);
    }

    // ---- M01 post-gate review (2026-12-30), finding 5: a revision that is installed more than once ---------------------------------------------

    [Fact]
    public void An_identical_duplicate_copy_of_a_locked_revision_is_ref_004_as_in_global_validation_and_the_lock_is_not_usable()
    {
        var @lock = TakeLock(Installed());
        var duplicate = PackagesOf(FixtureSet.Load("scenario-valid"))["town"];
        var installed = new List<IPackageSource>([.. Installed(), duplicate]);

        // global validation: an error (contracts 4.3)
        Assert.Contains(FixtureValidation.Validator().Validate(installed).Diagnostics, d => d.Code == DiagnosticCodes.RefDuplicateDefinition && d.Subject.PackageId == Town);

        var result = FixtureValidation.Validator().ValidateLocked(@lock, installed);

        Assert.False(result.Succeeded);
        Assert.Null(result.Resolver);
        var finding = Assert.Single(Errors(result.Diagnostics));
        Assert.Equal(DiagnosticCodes.RefDuplicateDefinition, finding.Code);
        Assert.Equal(Town, finding.Subject.PackageId);
        Assert.Equal(1, finding.Subject.Revision);
    }

    [Fact]
    public void A_differing_duplicate_copy_of_a_locked_revision_is_dep_007_and_the_lock_is_not_usable()
    {
        var @lock = TakeLock(Installed());
        var changed = PackagesOf(FixtureSet.Load("scenario-valid").Replace("town/definitions/people.json", "Anna Prov", "Anna Prov (ändrad)"))["town"];

        var result = FixtureValidation.Validator().ValidateLocked(@lock, [.. Installed(), changed]);

        Assert.False(result.Succeeded);
        Assert.Null(result.Resolver);
        var finding = Assert.Single(Errors(result.Diagnostics));
        Assert.Equal(DiagnosticCodes.DepDigestMismatch, finding.Code);
        Assert.Equal(Town, finding.Subject.PackageId);
    }

    [Fact]
    public void Duplicate_copies_of_a_package_outside_the_lock_have_no_effect_on_the_locked_case()
    {
        var @lock = TakeLock(Installed());
        var twiceA = new TestPackage("test:pkg/twice", PackageType.TownExtension).Resource("resources/a.txt", "a").Build().Source;
        var twiceSame = new TestPackage("test:pkg/twice", PackageType.TownExtension).Resource("resources/a.txt", "a").Build().Source;
        var twiceB = new TestPackage("test:pkg/twice", PackageType.TownExtension).Resource("resources/a.txt", "b").Build().Source;

        foreach (var extra in new[] { new[] { twiceA, twiceSame }, new[] { twiceA, twiceB } })
        {
            var result = FixtureValidation.Validator().ValidateLocked(@lock, [.. Installed(), .. extra]);

            Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
            Assert.Empty(Errors(result.Diagnostics));
            Assert.DoesNotContain(result.Diagnostics, d => d.Subject.PackageId == "test:pkg/twice");
            Assert.Equal(4, result.Resolver!.Packages.Count);
        }
    }

    [Fact]
    public void A_lock_that_is_not_closed_is_not_usable()
    {
        // The lock lists the mystery and its campaign but neither the town nor the catalogue it depends on: all or nothing for the locked set.
        var open = LockOf([PackagesOf(FixtureSet.Load("scenario-valid"))["case"], ScenarioCampaign()], Active());

        var result = FixtureValidation.Validator().ValidateLocked(open, Installed());

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.DepMissing);
    }

    // ---- Owner decision 1 (round 2): the campaign in a locked Case --------------------------------------------------------------------------

    [Fact]
    public void Future_mysteries_and_other_revisions_that_are_outside_the_lock_never_affect_the_current_case_but_global_validation_still_reports_them()
    {
        // the sequence names two future mysteries that are not installed, and a second supported revision of the active mystery that is not installed either
        var campaign = Campaign(1, 1, new Entry(MysteryId, Case, 1, 2), E2(1), E3(1));
        var installed = new List<IPackageSource>([.. Scenario(), campaign]);

        var created = Create(installed);
        Assert.True(created.Succeeded, string.Join("; ", created.Diagnostics));
        var result = FixtureValidation.Validator().ValidateLocked(created.Lock!, installed);
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.DepRevisionUnavailable);
        Assert.Empty(Errors(result.Diagnostics));
        Assert.Equal([Appearance, CampaignPackage, Case, Town], Names(created.Lock!.Packages));

        // global validation of the same installed set is unchanged: rule 1 of section 8.4 holds across every supported revision of every entry
        var global = FixtureValidation.Validator().Validate(installed);
        Assert.True(global.HasErrors);
        Assert.Empty(global.UsablePackages);
        Assert.Contains(global.Diagnostics, d => d.Code == DiagnosticCodes.DepRevisionUnavailable && d.Message.Contains("test:mystery/case-002", StringComparison.Ordinal));
    }

    [Fact]
    public void The_chronology_against_other_entries_is_not_part_of_a_locked_case_and_global_validation_still_reports_it()
    {
        // an installed successor that starts before the deadline of the active mystery (2031-02-15)
        var early = Mystery("test:pkg/case-002", "test:mystery/case-002", 1, "2031-02-01T08:00:00+01:00", "2031-04-15T08:00:00+02:00");
        var installed = new List<IPackageSource>([.. Scenario(), ScenarioCampaign(1, 1, E2(1)), early]);

        var global = FixtureValidation.Validator().Validate(installed);
        Assert.Contains(global.Diagnostics, d => d.Code == DiagnosticCodes.HistSuccessorNotAfterPredecessor);

        var created = Create(installed);
        Assert.True(created.Succeeded, string.Join("; ", created.Diagnostics));
        Assert.True(FixtureValidation.Validator().ValidateLocked(created.Lock!, installed).Succeeded);
    }

    [Fact]
    public void An_active_mystery_that_the_locked_campaign_does_not_name_or_does_not_support_at_the_locked_revision_is_rejected()
    {
        var core = PackagesOf(FixtureSet.Load("scenario-valid")).Values.ToList();
        LockedContentResult Locked(InMemoryPackageSource? campaign)
        {
            IEnumerable<IPackageSource> sources = campaign is null ? core : [.. core, campaign];
            var result = FixtureValidation.Validator().ValidateLocked(LockOf(sources, Active()), sources);
            Assert.False(result.Succeeded);
            Assert.Null(result.Resolver);
            return result;
        }

        // no campaign in the lock
        Assert.Contains(Locked(null).Diagnostics, d => d.Code == DiagnosticCodes.HistInvalidSequence);

        // a sequence that does not name the mystery, or names it in another package
        var notInSequence = Locked(Campaign(1, 1, E2(1)));
        Assert.Contains(notInSequence.Diagnostics, d => d.Code == DiagnosticCodes.HistActiveMysteryNotInSequence && d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(notInSequence.Diagnostics, d => d.Code == DiagnosticCodes.HistDuplicateOrUnlistedEntry);
        Assert.Contains(Locked(Campaign(1, 1, new Entry(MysteryId, "test:pkg/other", 1))).Diagnostics, d => d.Code == DiagnosticCodes.HistActiveMysteryNotInSequence);

        // the mystery occurs in two entries: exactly the documented duplicate-entry meaning of SFC-HIST-004 (an error)
        var duplicate = Locked(Campaign(1, 1, new Entry(MysteryId, Case, 1), new Entry(MysteryId, Case, 1)));
        Assert.Contains(duplicate.Diagnostics, d => d.Code == DiagnosticCodes.HistDuplicateOrUnlistedEntry && d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(duplicate.Diagnostics, d => d.Code == DiagnosticCodes.HistActiveMysteryNotInSequence);

        // the locked revision is not among the supported revisions of its entry
        Assert.Contains(Locked(Campaign(1, 1, new Entry(MysteryId, Case, 2))).Diagnostics, d => d.Code == DiagnosticCodes.HistRevisionNotSupported);
    }

    [Fact]
    public void The_window_of_the_active_mystery_is_checked_under_a_lock()
    {
        var window = FixtureSet.Load("scenario-valid").EditDefinition(MysteryFile, MysteryId, d => d["deadline"] = "2031-01-01T08:00:00+01:00");
        var sources = new List<IPackageSource>([.. PackagesOf(window).Values, ScenarioCampaign()]);
        var result = FixtureValidation.Validator().ValidateLocked(LockOf(sources, Active()), sources);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.HistDeadlineNotAfterStart);
    }

    // ---- Owner decision 2 (round 2): applied dependency edges ---------------------------------------------------------------------------------

    private const string OptionalCase = "test:pkg/a-mystery";
    private const string OptionalMystery = "test:mystery/a-case";
    private const string ExtraPackage = "test:pkg/extra";

    // A mystery with an optional dependency on "extra". The ids are chosen so that the package order of the resolver shows whether the edge is applied:
    // by id "a-mystery" comes before "extra", so only an applied dependency puts "extra" first.
    private static InMemoryPackageSource OptionalCaseSource(int extraMin = 1) =>
        Mystery(OptionalCase, OptionalMystery, 1, "2031-01-15T08:00:00+01:00", "2031-02-15T08:00:00+01:00", p => p.DependsOn(ExtraPackage, extraMin, optional: true));

    private static InMemoryPackageSource OptionalCampaign() => Campaign(1, 1, new Entry(OptionalMystery, OptionalCase, 1));

    private static InMemoryPackageSource Extra() => new TestPackage(ExtraPackage, PackageType.TownExtension).Build().Source;

    private static ContentLockRequest OptionalRequest() => new(Id(OptionalMystery), Id(OptionalCase), Id(CampaignPackage));

    private static LockedMystery OptionalActive() => new(Id(OptionalMystery), Id(OptionalCase), 1);

    private static List<string> Order(LockedContentResult result) => [.. result.Resolver!.Packages.Select(p => p.Manifest.PackageId.Value)];

    [Fact]
    public void An_optional_dependency_that_was_not_selected_at_creation_never_becomes_active_when_it_is_installed_later()
    {
        List<IPackageSource> without = [OptionalCaseSource(), OptionalCampaign()];
        var @lock = TakeLock(without, OptionalRequest());
        Assert.Empty(@lock.AppliedDependencies);
        Assert.Equal([OptionalCase, CampaignPackage], Names(@lock.Packages));

        // the optional package is installed after the lock was taken
        List<IPackageSource> later = [.. without, Extra()];
        var result = FixtureValidation.Validator().ValidateLocked(@lock, later);

        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        Assert.Empty(Errors(result.Diagnostics));
        Assert.Null(result.Resolver!.Package(Id(ExtraPackage)));
        Assert.Equal([OptionalCase, CampaignPackage], Order(result));
        Assert.Empty(result.Resolver.World.Entities);

        // a lock taken now is another lock: it records the edge
        Assert.NotEqual(@lock, TakeLock(later, OptionalRequest()));
    }

    [Fact]
    public void An_optional_dependency_that_was_selected_at_creation_is_recorded_and_applied()
    {
        List<IPackageSource> installed = [OptionalCaseSource(), OptionalCampaign(), Extra()];
        var @lock = TakeLock(installed, OptionalRequest());

        Assert.Equal(new AppliedDependency(Id(OptionalCase), Id(ExtraPackage), 1, true), Assert.Single(@lock.AppliedDependencies));
        Assert.Contains(@lock.Packages, p => p.Id.Value == ExtraPackage);

        var result = FixtureValidation.Validator().ValidateLocked(@lock, installed);
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        Assert.Equal([CampaignPackage, ExtraPackage, OptionalCase], Order(result)); // the applied dependency orders "extra" before its dependent
    }

    [Fact]
    public void Only_recorded_edges_are_applied_under_a_lock_whatever_is_in_the_lock_or_installed()
    {
        List<IPackageSource> installed = [OptionalCaseSource(), OptionalCampaign(), Extra()];

        // the same packages, locked without the edge: "extra" is in the lock and installed, but the optional dependency was not applied
        var unrecorded = LockOf(installed, OptionalActive());
        var result = FixtureValidation.Validator().ValidateLocked(unrecorded, installed);
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        Assert.Equal([OptionalCase, CampaignPackage, ExtraPackage], Order(result)); // no edge: plain package order, "extra" is not placed before its would-be dependent
    }

    [Fact]
    public void A_recorded_optional_dependency_whose_target_is_missing_from_the_lock_is_world_012()
    {
        List<IPackageSource> installed = [OptionalCaseSource(), OptionalCampaign(), Extra()];
        var edge = new AppliedDependency(Id(OptionalCase), Id(ExtraPackage), 1, true);
        var @lock = LockOf([OptionalCaseSource(), OptionalCampaign()], OptionalActive(), [edge]);

        var result = FixtureValidation.Validator().ValidateLocked(@lock, installed);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, d => d.Code == WorldDiagnosticCodes.LockNotClosed);
    }

    [Fact]
    public void A_recorded_edge_that_matches_no_declared_dependency_of_the_locked_package_makes_the_lock_unusable()
    {
        // a forged edge: "extra" is locked, but the mystery declares no dependency on it at all
        List<IPackageSource> installed = [Mystery(OptionalCase, OptionalMystery, 1, "2031-01-15T08:00:00+01:00", "2031-02-15T08:00:00+01:00"), OptionalCampaign(), Extra()];
        var @lock = LockOf(installed, OptionalActive(), [new AppliedDependency(Id(OptionalCase), Id(ExtraPackage), 1, true)]);

        var result = FixtureValidation.Validator().ValidateLocked(@lock, installed);

        Assert.False(result.Succeeded);
        Assert.Null(result.Resolver);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.DepRecordedEdgeInconsistent && d.Severity == DiagnosticSeverity.Error && d.Subject.PackageId == OptionalCase);
    }

    [Fact]
    public void A_recorded_optional_dependency_that_the_locked_target_does_not_satisfy_is_dep_012()
    {
        // the dependent asks for revision 2 or newer of "extra", the lock records the edge and holds revision 1
        List<IPackageSource> installed = [OptionalCaseSource(extraMin: 2), OptionalCampaign(), Extra()];
        var @lock = LockOf(installed, OptionalActive(), [new AppliedDependency(Id(OptionalCase), Id(ExtraPackage), 1, true)]);

        var result = FixtureValidation.Validator().ValidateLocked(@lock, installed);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.DepRecordedEdgeInconsistent && d.Subject.PackageId == OptionalCase);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.DepNoSatisfyingRevision);
    }

    // ---- Owner decision 4 (round 2): the temporal policy ----------------------------------------------------------------------------------------

    [Fact]
    public void A_lock_with_a_temporal_policy_or_tzdb_version_that_this_implementation_does_not_support_is_rejected_without_fallback()
    {
        Assert.True(FixtureValidation.Validator().ValidateLocked(LockOf(Installed(), Active()), Installed()).Succeeded);

        foreach (var (policy, tzdb) in new[] { (3, "2026f"), (1, "2026f"), (2, "2025a") })
        {
            var result = FixtureValidation.Validator().ValidateLocked(LockOf(Installed(), Active(), policy: policy, tzdb: tzdb), Installed());
            Assert.False(result.Succeeded);
            Assert.Null(result.Resolver);
            var finding = Assert.Single(Errors(result.Diagnostics));
            Assert.Equal(DiagnosticCodes.DepUnsupportedTemporalPolicy, finding.Code);
        }
    }

    // ---- SFC-HIST-007: a correction never changes a locked deadline (R20.6) ----------------------------------------------------------------

    private static FixtureSet Correction(Action<FixtureSet>? edit = null, int compatibleSince = 1)
    {
        var set = FixtureSet.Load("scenario-valid").EditManifest("case", m => m with { Revision = 2, BackwardCompatibleSince = compatibleSince });
        edit?.Invoke(set);
        return set;
    }

    [Fact]
    public void A_compatible_correction_that_changes_a_locked_deadline_is_hist_007_and_the_locked_deadline_is_kept()
    {
        var @lock = TakeLock(Installed());
        var corrected = PackagesOf(Correction(s => s.EditDefinition(MysteryFile, MysteryId, d => d["deadline"] = "2031-03-01T08:00:00+01:00")))["case"];
        var installed = new List<IPackageSource>([.. Installed(), corrected]);

        var result = FixtureValidation.Validator().ValidateLocked(@lock, installed);

        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        var notice = Assert.Single(result.CorrectionNotices);
        Assert.Equal(DiagnosticCodes.HistLockedDeadlineChanged, notice.Code);
        Assert.Equal(DiagnosticSeverity.Error, notice.Severity);
        Assert.Equal(Case, notice.Subject.PackageId);
        Assert.Equal(2, notice.Subject.Revision);
        Assert.Equal("/definitions/0/deadline", notice.Subject.Pointer);
        Assert.Equal(1, Assert.Single(notice.Related).Location.Revision);

        // the locked revision, and with it the locked deadline, is what the resolver sees
        Assert.Equal(1, result.Resolver!.Package(Id(Case))!.Manifest.Revision);
        Assert.Equal("2031-02-15T08:00:00+01:00", result.Resolver.Definition(Id(MysteryId))!.Body.GetString("deadline"));
    }

    [Fact]
    public void A_revision_that_keeps_the_deadline_or_is_not_declared_compatible_is_no_correction_of_the_locked_deadline()
    {
        var @lock = TakeLock(Installed());

        // the same deadline in another spelling (same instant)
        var same = PackagesOf(Correction(s => s.EditDefinition(MysteryFile, MysteryId, d => d["deadline"] = "2031-02-15T07:00:00+00:00")))["case"];
        Assert.Empty(FixtureValidation.Validator().ValidateLocked(@lock, [.. Installed(), same]).CorrectionNotices);

        // a changed deadline in a revision that does not declare compatibility with the locked one
        var other = PackagesOf(Correction(s => s.EditDefinition(MysteryFile, MysteryId, d => d["deadline"] = "2031-03-01T08:00:00+01:00"), compatibleSince: 2))["case"];
        Assert.Empty(FixtureValidation.Validator().ValidateLocked(@lock, [.. Installed(), other]).CorrectionNotices);
    }

    // ---- SFC-HIST-009: adopting a newer campaign revision at a transition (contracts 8.7) ---------------------------------------------------

    private static InMemoryPackageSource Mystery(string package, string mystery, int revision, string start, string deadline, Action<TestPackage>? configure = null)
    {
        var source = new TestPackage(package, PackageType.Mystery, revision)
            .WithRawDefinitions($"{{\"definitions\":[{{\"deadline\":\"{deadline}\",\"id\":\"{mystery}\",\"kind\":\"mystery\",\"start\":\"{start}\"}}]}}");
        configure?.Invoke(source);
        return source.Build().Source;
    }

    private sealed record Entry(string Mystery, string Package, params int[] Revisions);

    private static Entry E1(params int[] revisions) => new("test:mystery/case-001", "test:pkg/case-001", revisions);

    private static Entry E2(params int[] revisions) => new("test:mystery/case-002", "test:pkg/case-002", revisions);

    private static Entry E3(params int[] revisions) => new("test:mystery/case-003", "test:pkg/case-003", revisions);

    private static InMemoryPackageSource Campaign(int revision, int compatibleSince, params Entry[] entries)
    {
        var list = string.Join(",", entries.Select(e => $"{{\"mystery\":\"{e.Mystery}\",\"package\":\"{e.Package}\",\"supported_revisions\":[{string.Join(",", e.Revisions)}]}}"));
        return new TestPackage(CampaignPackage, PackageType.Campaign, revision, compatibleSince)
            .WithRawDefinitions($"{{\"definitions\":[{{\"entries\":[{list}],\"id\":\"test:campaign/official\",\"kind\":\"campaign_sequence\"}}]}}")
            .Build().Source;
    }

    private static InMemoryPackageSource Case1(int revision = 1) => Mystery("test:pkg/case-001", "test:mystery/case-001", revision, "2031-01-15T08:00:00+01:00", "2031-02-15T08:00:00+01:00");

    private static InMemoryPackageSource Case2() => Mystery("test:pkg/case-002", "test:mystery/case-002", 1, "2031-03-15T08:00:00+01:00", "2031-04-15T08:00:00+02:00");

    private static InMemoryPackageSource Case3(string start = "2031-05-15T08:00:00+02:00") => Mystery("test:pkg/case-003", "test:mystery/case-003", 1, start, "2031-06-15T08:00:00+02:00");

    private static LoadedPackage Load(InMemoryPackageSource source) => TestSupport.Loader().Load(source).Package!;

    private static CampaignAdoptionResult Adopt(AdoptionContext context, InMemoryPackageSource locked, IEnumerable<InMemoryPackageSource> installed, params PlayedCase[] played) =>
        new CampaignAdoption(NodaTimeCivilTimeRules.Instance).Evaluate(context, Load(locked), [.. installed.Select(Load)], played);

    private static PlayedCase Played1(int revision = 1) => new(Id("test:mystery/case-001"), revision);

    [Fact]
    public void A_compatible_append_only_campaign_revision_is_adopted_at_a_transition_and_only_there()
    {
        var locked = Campaign(1, 1, E1(1), E2(1));
        var newer = Campaign(2, 1, E1(1), E2(1), E3(1));
        InMemoryPackageSource[] installed = [Case1(), Case2(), Case3(), locked, newer];

        var adopted = Adopt(AdoptionContext.Transition, locked, installed, Played1());
        Assert.True(adopted.Adopted);
        Assert.Equal(2, adopted.Effective.Manifest.Revision);
        Assert.Empty(adopted.Rejections);

        foreach (var context in new[] { AdoptionContext.ActiveCase, AdoptionContext.SaveOrBackup })
        {
            var refused = Adopt(context, locked, installed, Played1());
            Assert.False(refused.Adopted);
            Assert.Equal(1, refused.Effective.Manifest.Revision);
            Assert.Equal(DiagnosticCodes.HistCampaignNotAdoptable, Assert.Single(refused.Rejections).Code);
        }
    }

    [Fact]
    public void A_career_that_waits_for_its_next_case_adopts_a_revision_that_appends_one()
    {
        var locked = Campaign(1, 1, E1(1));
        var newer = Campaign(2, 1, E1(1), E2(1));
        var result = Adopt(AdoptionContext.Transition, locked, [Case1(), Case2(), locked, newer], Played1());
        Assert.True(result.Adopted);
        Assert.Equal(2, result.Effective.Manifest.Revision);
    }

    [Fact]
    public void A_candidate_that_changes_the_prefix_drops_a_played_revision_or_breaks_chronology_is_rejected_as_a_whole_and_the_career_keeps_its_revision()
    {
        var locked = Campaign(1, 1, E1(1), E2(1));

        var reordered = Campaign(2, 1, E2(1), E1(1));
        var prefix = Adopt(AdoptionContext.Transition, locked, [Case1(), Case2(), locked, reordered], Played1());
        Assert.False(prefix.Adopted);
        Assert.Equal(1, prefix.Effective.Manifest.Revision);
        var finding = Assert.Single(prefix.Rejections);
        Assert.Equal(DiagnosticCodes.HistCampaignNotAdoptable, finding.Code);
        Assert.Contains(DiagnosticCodes.HistSequenceNotAppendOnly, finding.Message, StringComparison.Ordinal);
        Assert.Contains("revision 2", finding.Message, StringComparison.Ordinal);
        Assert.Contains("revision 1", finding.Message, StringComparison.Ordinal);

        var dropsPlayed = Campaign(2, 1, E1(2), E2(1));
        var dropped = Adopt(AdoptionContext.Transition, locked, [Case1(), Case1(2), Case2(), locked, dropsPlayed], Played1());
        Assert.False(dropped.Adopted);
        Assert.Contains(DiagnosticCodes.HistSupportedRevisionsShrank, Assert.Single(dropped.Rejections).Message, StringComparison.Ordinal);

        var overlapping = Campaign(2, 1, E1(1), E2(1), E3(1));
        var chronology = Adopt(AdoptionContext.Transition, locked, [Case1(), Case2(), Case3("2031-04-01T08:00:00+02:00"), locked, overlapping], Played1());
        Assert.False(chronology.Adopted);
        Assert.Contains(DiagnosticCodes.HistSuccessorNotAfterPredecessor, Assert.Single(chronology.Rejections).Message, StringComparison.Ordinal);

        var incompatible = Campaign(2, 2, E1(1), E2(1), E3(1));
        var declared = Adopt(AdoptionContext.Transition, locked, [Case1(), Case2(), Case3(), locked, incompatible], Played1());
        Assert.False(declared.Adopted);
        Assert.Contains(DiagnosticCodes.DepNoSatisfyingRevision, Assert.Single(declared.Rejections).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_highest_passing_revision_is_adopted_whatever_the_installation_order_and_a_failing_higher_one_is_reported()
    {
        var locked = Campaign(1, 1, E1(1), E2(1));
        var good = Campaign(2, 1, E1(1), E2(1), E3(1));
        var bad = Campaign(3, 1, E2(1), E1(1));
        var best = Campaign(4, 1, E1(1), E2(1), E3(1));
        InMemoryPackageSource[] mysteries = [Case1(), Case2(), Case3()];

        foreach (var order in new[] { new[] { locked, good, bad, best }, [best, bad, good, locked], [bad, locked, best, good] })
        {
            var result = Adopt(AdoptionContext.Transition, locked, [.. mysteries, .. order], Played1());
            Assert.Equal(4, result.Effective.Manifest.Revision);
            Assert.Empty(result.Rejections);
        }

        // when the highest is the failing one, the next lower one that passes is adopted and the failing one is reported
        var next = Adopt(AdoptionContext.Transition, locked, [.. mysteries, locked, good, bad], Played1());
        Assert.Equal(2, next.Effective.Manifest.Revision);
        Assert.Equal(3, Assert.Single(next.Rejections).Subject.Revision);
    }

    [Fact]
    public void Evaluation_changes_nothing_and_a_retry_from_the_restored_lock_evaluates_again()
    {
        var lockedSource = Campaign(1, 1, E1(1), E2(1));
        var locked = Load(lockedSource);
        InMemoryPackageSource[] installedSources = [Case1(), Case2(), Case3(), lockedSource, Campaign(2, 1, E1(1), E2(1), E3(1))];
        var installed = installedSources.Select(Load).ToList();
        var adoption = new CampaignAdoption(NodaTimeCivilTimeRules.Instance);

        var first = adoption.Evaluate(AdoptionContext.Transition, locked, installed, [Played1()]);
        Assert.True(first.Adopted);

        // the earlier lock is untouched, so restoring it and evaluating again gives the same answer (rule 4)
        Assert.Equal(1, locked.Manifest.Revision);
        var again = adoption.Evaluate(AdoptionContext.Transition, locked, installed, [Played1()]);
        Assert.Equal(first.Effective.Manifest.Revision, again.Effective.Manifest.Revision);
    }

    [Fact]
    public void The_lock_of_the_next_case_is_created_under_the_adopted_campaign_revision_and_needs_only_that_case()
    {
        var locked = Campaign(1, 1, E1(1), E2(1));
        var newer = Campaign(2, 1, E1(1), E2(1), E3(1));
        InMemoryPackageSource[] installed = [Case1(), Case2(), Case3(), locked, newer];

        // the transition adopts revision 2 (chronology and compatibility of the whole candidate are checked there) ...
        var adopted = Adopt(AdoptionContext.Transition, locked, installed, Played1());
        Assert.Equal(2, adopted.Effective.Manifest.Revision);

        // ... and the next case is locked under exactly that revision. The played case and the case after the next one are not part of the lock.
        var request = new ContentLockRequest(Id("test:mystery/case-002"), Id("test:pkg/case-002"), Id(CampaignPackage)) { CampaignRevision = adopted.Effective.Manifest.Revision };
        var created = Create(installed, request);
        Assert.True(created.Succeeded, string.Join("; ", created.Diagnostics));
        Assert.Equal(["test:pkg/campaign", "test:pkg/case-002"], Names(created.Lock!.Packages));
        Assert.Equal(2, created.Lock.Find(Id(CampaignPackage))!.Revision);
        Assert.True(FixtureValidation.Validator().ValidateLocked(created.Lock, installed).Succeeded);

        // a career that keeps its locked revision pins it
        var kept = Create(installed, request with { CampaignRevision = 1 });
        Assert.True(kept.Succeeded, string.Join("; ", kept.Diagnostics));
        Assert.Equal(1, kept.Lock!.Find(Id(CampaignPackage))!.Revision);

        // the mystery revision is chosen among the revisions that the entry supports
        Assert.Equal(1, created.Lock.ActiveMystery.Revision);
    }
}
