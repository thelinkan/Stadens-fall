using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Resolution;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>Dependency resolution (content contracts 4.3, R17.4) and dependency-based typed merge (R17.5). Property 5 is task 2.12.</summary>
public class ResolutionTests
{
    private static PackageManifest M(string id, int revision = 1, int compatibleSince = 1, Action<TestPackage>? configure = null)
    {
        var package = new TestPackage(id, PackageType.TownBase, revision, compatibleSince);
        configure?.Invoke(package);
        return package.Manifest;
    }

    private static DependencyResolution Resolve(IEnumerable<PackageManifest> installed, params string[] roots) =>
        DependencyResolver.Resolve(installed, roots.Select(TestSupport.Id));

    private static string[] Chosen(DependencyResolution resolution) => resolution.Packages.Select(p => $"{p.PackageId.Value}@{p.Revision}").ToArray();

    [Fact]
    public void Dependencies_come_first_and_the_highest_installed_revision_that_satisfies_is_chosen()
    {
        var installed = new[]
        {
            M("test:pkg/base", 1),
            M("test:pkg/base", 3, compatibleSince: 1),
            M("test:pkg/ext", 1, configure: p => p.DependsOn("test:pkg/base", 1)),
        };
        var resolution = Resolve(installed, "test:pkg/ext");
        Assert.True(resolution.Succeeded);
        Assert.Equal(["test:pkg/base@3", "test:pkg/ext@1"], Chosen(resolution));
    }

    [Fact]
    public void A_newer_revision_is_accepted_only_if_it_declares_compatibility_with_the_requested_minimum()
    {
        var installed = new[]
        {
            M("test:pkg/base", 2, compatibleSince: 2),
            M("test:pkg/base", 5, compatibleSince: 4), // declares compatibility only back to revision 4
            M("test:pkg/ext", 1, configure: p => p.DependsOn("test:pkg/base", 2)),
        };
        // r5 is newer but says it is compatible only since 4, so it does not satisfy "min 2". r2 does.
        Assert.Equal(["test:pkg/base@2", "test:pkg/ext@1"], Chosen(Resolve(installed, "test:pkg/ext")));

        var declared = new[]
        {
            M("test:pkg/base", 2, compatibleSince: 2),
            M("test:pkg/base", 5, compatibleSince: 2),
            M("test:pkg/ext", 1, configure: p => p.DependsOn("test:pkg/base", 2)),
        };
        Assert.Equal(["test:pkg/base@5", "test:pkg/ext@1"], Chosen(Resolve(declared, "test:pkg/ext")));
    }

    [Fact]
    public void The_maximum_revision_limits_the_choice()
    {
        var installed = new[]
        {
            M("test:pkg/base", 1), M("test:pkg/base", 2, compatibleSince: 1), M("test:pkg/base", 3, compatibleSince: 1),
            M("test:pkg/ext", 1, configure: p => p.DependsOn("test:pkg/base", 1, max: 2)),
        };
        Assert.Equal("test:pkg/base@2", Chosen(Resolve(installed, "test:pkg/ext"))[0]);
    }

    [Fact]
    public void A_missing_required_dependency_is_dep_001_and_an_unsatisfiable_single_constraint_is_dep_002()
    {
        var missing = Resolve([M("test:pkg/ext", 1, configure: p => p.DependsOn("test:pkg/base", 1))], "test:pkg/ext");
        var diagnostic = Assert.Single(missing.Diagnostics);
        Assert.Equal(DiagnosticCodes.DepMissing, diagnostic.Code);
        Assert.Contains("test:pkg/ext", diagnostic.Message, StringComparison.Ordinal);

        var unsatisfiable = Resolve([M("test:pkg/base", 1), M("test:pkg/ext", 1, configure: p => p.DependsOn("test:pkg/base", 2))], "test:pkg/ext");
        var second = Assert.Single(unsatisfiable.Diagnostics);
        Assert.Equal(DiagnosticCodes.DepNoSatisfyingRevision, second.Code);
        Assert.Contains("r1", second.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Conflicting_constraints_are_dep_003_and_name_every_requirer()
    {
        var installed = new[]
        {
            M("test:pkg/base", 1), M("test:pkg/base", 3, compatibleSince: 1),
            M("test:pkg/a", 1, configure: p => p.DependsOn("test:pkg/base", 1, max: 1)),
            M("test:pkg/b", 1, configure: p => p.DependsOn("test:pkg/base", 3)),
            M("test:pkg/top", 1, configure: p => p.DependsOn("test:pkg/a", 1).DependsOn("test:pkg/b", 1)),
        };
        var resolution = Resolve(installed, "test:pkg/top");
        var diagnostic = Assert.Single(resolution.Diagnostics);
        Assert.Equal(DiagnosticCodes.DepConflictingConstraints, diagnostic.Code);
        Assert.Contains("test:pkg/a", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("test:pkg/b", diagnostic.Message, StringComparison.Ordinal);
        Assert.Single(diagnostic.Related);
    }

    [Fact]
    public void A_dependency_cycle_is_dep_004_and_names_the_cycle()
    {
        var installed = new[]
        {
            M("test:pkg/a", 1, configure: p => p.DependsOn("test:pkg/b", 1)),
            M("test:pkg/b", 1, configure: p => p.DependsOn("test:pkg/c", 1)),
            M("test:pkg/c", 1, configure: p => p.DependsOn("test:pkg/a", 1)),
        };
        var resolution = Resolve(installed, "test:pkg/a");
        var diagnostic = Assert.Single(resolution.Diagnostics);
        Assert.Equal(DiagnosticCodes.DepCycle, diagnostic.Code);
        Assert.Contains("test:pkg/a -> test:pkg/b -> test:pkg/c -> test:pkg/a", diagnostic.Message, StringComparison.Ordinal);
        Assert.Empty(resolution.Packages);
    }

    [Fact]
    public void An_optional_dependency_is_used_when_installed_and_ignored_when_absent_or_unsatisfiable()
    {
        var ext = M("test:pkg/ext", 1, configure: p => p.DependsOn("test:pkg/extra", 2, optional: true));
        Assert.Equal(["test:pkg/ext@1"], Chosen(Resolve([ext], "test:pkg/ext")));
        Assert.Equal(["test:pkg/ext@1"], Chosen(Resolve([ext, M("test:pkg/extra", 1)], "test:pkg/ext")));
        Assert.Equal(["test:pkg/extra@2", "test:pkg/ext@1"], Chosen(Resolve([ext, M("test:pkg/extra", 2)], "test:pkg/ext")));
    }

    [Fact]
    public void The_same_revision_with_different_digests_is_dep_007_and_the_copy_is_not_used()
    {
        var one = M("test:pkg/base", 1);
        var other = one with { Integrity = one.Integrity with { PackageDigest = new string('a', 64) } };
        var resolution = Resolve([one, other, M("test:pkg/ext", 1, configure: p => p.DependsOn("test:pkg/base", 1))], "test:pkg/ext");
        Assert.Contains(resolution.Diagnostics, d => d.Code == DiagnosticCodes.DepDigestMismatch);
        Assert.Contains(resolution.Diagnostics, d => d.Code == DiagnosticCodes.DepMissing);
    }

    [Fact]
    public void The_result_is_independent_of_the_order_of_the_installed_packages()
    {
        var installed = new[]
        {
            M("test:pkg/base", 1), M("test:pkg/base", 2, compatibleSince: 1), M("test:pkg/mid", 1, configure: p => p.DependsOn("test:pkg/base", 1)),
            M("test:pkg/side", 1, configure: p => p.DependsOn("test:pkg/base", 1)), M("test:pkg/top", 1, configure: p => p.DependsOn("test:pkg/mid", 1).DependsOn("test:pkg/side", 1)),
        };
        var expected = Chosen(Resolve(installed, "test:pkg/top"));
        Assert.Equal(["test:pkg/base@2", "test:pkg/mid@1", "test:pkg/side@1", "test:pkg/top@1"], expected);
        var random = new Random(7);
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(expected, Chosen(Resolve(installed.OrderBy(_ => random.Next()).ToArray(), "test:pkg/top")));
        }
    }

    [Fact]
    public void DependsOn_follows_dependencies_transitively_and_in_one_direction()
    {
        var resolution = Resolve(
        [
            M("test:pkg/base", 1), M("test:pkg/mid", 1, configure: p => p.DependsOn("test:pkg/base", 1)),
            M("test:pkg/top", 1, configure: p => p.DependsOn("test:pkg/mid", 1)),
        ], "test:pkg/top");
        Assert.True(resolution.DependsOn(TestSupport.Id("test:pkg/top"), TestSupport.Id("test:pkg/base")));
        Assert.False(resolution.DependsOn(TestSupport.Id("test:pkg/base"), TestSupport.Id("test:pkg/top")));
    }

    // ---- typed merge ------------------------------------------------------------------------------------------------

    private sealed class TakeLaterRule(string kind) : IDefinitionMergeRule
    {
        public string Kind { get; } = kind;

        public MergeOutcome Merge(string id, ContentJsonObject current, LoadedDefinition extension) =>
            MergeOutcome.Ok(new ContentJsonObject(current.Members.Concat([new KeyValuePair<string, ContentJsonValue>("merged_from_" + extension.File.Replace('/', '_').Replace('.', '_'), new ContentJsonBoolean(true))])));
    }

    private static (DependencyResolution Resolution, List<LoadedPackage> Loaded) Setup(params TestPackage[] packages)
    {
        var loader = TestSupport.Loader();
        var built = packages.Select(p => p.Build()).ToList();
        var loaded = built.Select(b => loader.Load(b.Source)).ToList();
        Assert.All(loaded, l => Assert.Empty(l.Diagnostics));
        var resolution = DependencyResolver.Resolve(built.Select(b => b.Manifest), [built[^1].Manifest.PackageId]);
        return (resolution, loaded.Select(l => l.Package!).ToList());
    }

    [Fact]
    public void Competing_definitions_without_a_merge_rule_are_ref_004_naming_every_definition_and_never_last_file_wins()
    {
        var (resolution, loaded) = Setup(
            new TestPackage("test:pkg/base").Defines("building", "test:building/town-hall"),
            new TestPackage("test:pkg/ext").DependsOn("test:pkg/base", 1).Defines("building", "test:building/town-hall"));
        var set = DefinitionMerger.Merge(resolution, loaded, new MergeRuleRegistry());
        var diagnostic = Assert.Single(set.Diagnostics);
        Assert.Equal(DiagnosticCodes.RefDuplicateDefinition, diagnostic.Code);
        Assert.Equal("test:pkg/base", diagnostic.Subject.PackageId);
        Assert.Equal("test:pkg/ext", Assert.Single(diagnostic.Related).Location.PackageId);
        Assert.Empty(set.Definitions);
    }

    [Fact]
    public void With_a_typed_rule_the_extension_merges_into_the_base_in_dependency_order_whatever_the_loading_order()
    {
        var rules = new MergeRuleRegistry().Register(new TakeLaterRule("building"));
        var basePackage = new TestPackage("test:pkg/base").Defines("building", "test:building/town-hall").Defines("person", "test:person/a");
        var extension = new TestPackage("test:pkg/ext").DependsOn("test:pkg/base", 1).Defines("building", "test:building/town-hall");

        var (resolution, loaded) = Setup(basePackage, extension);
        var forward = DefinitionMerger.Merge(resolution, loaded, rules);
        var backward = DefinitionMerger.Merge(resolution, Enumerable.Reverse(loaded), rules);
        Assert.True(forward.Succeeded);
        Assert.Equal(["test:building/town-hall", "test:person/a"], forward.Definitions.Select(d => d.Id.Value));
        var townHall = forward.Definitions[0];
        Assert.Equal(["test:pkg/base", "test:pkg/ext"], townHall.Sources.Select(s => s.PackageId));
        Assert.Contains(townHall.Body.Members, m => m.Key.StartsWith("merged_from_", StringComparison.Ordinal));
        Assert.Equal(CanonicalJsonPrinter.PrintToString(townHall.Body), CanonicalJsonPrinter.PrintToString(backward.Definitions[0].Body));
    }

    [Fact]
    public void Extensions_that_are_not_ordered_by_a_declared_dependency_cannot_merge()
    {
        var rules = new MergeRuleRegistry().Register(new TakeLaterRule("building"));
        var loader = TestSupport.Loader();
        var packages = new[]
        {
            new TestPackage("test:pkg/base").Defines("building", "test:building/town-hall"),
            new TestPackage("test:pkg/left").DependsOn("test:pkg/base", 1).Defines("building", "test:building/town-hall"),
            new TestPackage("test:pkg/right").DependsOn("test:pkg/base", 1).Defines("building", "test:building/town-hall"),
            new TestPackage("test:pkg/top").DependsOn("test:pkg/left", 1).DependsOn("test:pkg/right", 1),
        }.Select(p => p.Build()).ToList();
        var loaded = packages.Select(p => loader.Load(p.Source).Package!).ToList();
        var resolution = DependencyResolver.Resolve(packages.Select(p => p.Manifest), [packages[^1].Manifest.PackageId]);
        var set = DefinitionMerger.Merge(resolution, loaded, rules);
        var diagnostic = Assert.Single(set.Diagnostics);
        Assert.Equal(DiagnosticCodes.RefDuplicateDefinition, diagnostic.Code);
        Assert.Contains("not ordered by a declared dependency", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void One_identifier_used_for_different_kinds_is_ref_004()
    {
        var (resolution, loaded) = Setup(
            new TestPackage("test:pkg/base").Defines("person", "test:thing/x"),
            new TestPackage("test:pkg/ext").DependsOn("test:pkg/base", 1).Defines("building", "test:thing/x"));
        var set = DefinitionMerger.Merge(resolution, loaded, new MergeRuleRegistry().Register(new TakeLaterRule("person")));
        Assert.Contains("different kinds", Assert.Single(set.Diagnostics).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Definitions_that_exist_once_resolve_in_identifier_order_independent_of_packages_and_files()
    {
        var (resolution, loaded) = Setup(
            new TestPackage("test:pkg/base").Defines("person", "test:person/z"),
            new TestPackage("test:pkg/ext").DependsOn("test:pkg/base", 1).Defines("person", "test:person/a"));
        var set = DefinitionMerger.Merge(resolution, loaded, new MergeRuleRegistry());
        Assert.Equal(["test:person/a", "test:person/z"], set.Definitions.Select(d => d.Id.Value));
    }
}
