using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Manifest;
using StadensFall.Content.Schema;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>Manifest model, schema, typed mapping, canonical print and digest (content contracts sections 2, 4.5 and 5).</summary>
public class ManifestTests
{
    private static readonly string FixtureManifestPath = Path.Combine(TestSupport.FixtureDirectory("valid-mystery"), "manifest.json");

    private static (PackageManifest? Manifest, IReadOnlyList<Diagnostic> Diagnostics) ReadTyped(ContentJsonObject node) => ManifestReader.Read(node);

    private static string FixtureText() => File.ReadAllText(FixtureManifestPath);

    private static IReadOnlyList<SchemaViolation> SchemaViolations(string json) =>
        TestSupport.EmbeddedValidator().Validate(SchemaIds.Manifest, TestSupport.Bytes(json)).Violations;

    [Fact]
    public void The_fixture_manifest_is_valid_against_the_schema_and_maps_to_the_typed_model()
    {
        Assert.Empty(SchemaViolations(FixtureText()));
        var (manifest, diagnostics) = ReadTyped(TestSupport.Parse(FixtureText()));
        Assert.Empty(diagnostics);
        Assert.NotNull(manifest);
        Assert.Equal("test:pkg/fixture-mystery", manifest.PackageId.Value);
        Assert.Equal(PackageType.Mystery, manifest.PackageType);
        Assert.Equal((1, 1, 1), (manifest.Revision, manifest.BackwardCompatibleSince, manifest.SchemaVersion));
        Assert.Equal(new EngineVersion(0, 1, 0), manifest.Engine.MinVersion);
        Assert.Equal(["definitions/"], manifest.EntryPoints.Definitions);
        Assert.Equal(2, manifest.Integrity.Files.Count);
    }

    [Fact]
    public void The_fixture_manifest_is_byte_identical_to_its_canonical_print_and_its_digest_verifies()
    {
        var bytes = File.ReadAllBytes(FixtureManifestPath);
        var node = TestSupport.Parse(FixtureText());
        Assert.Equal(bytes, CanonicalJsonPrinter.Print(node, ManifestWriter.OrderOf));
        Assert.Equal(node.GetObject("integrity")!.GetString("package_digest"), ManifestWriter.ComputeDigest(node));
        var (manifest, _) = ReadTyped(node);
        Assert.Equal(bytes, ManifestWriter.ToCanonicalBytes(manifest!));
        Assert.Equal(manifest!.Integrity.PackageDigest, ManifestWriter.ComputeDigest(manifest));
    }

    [Fact]
    public void The_digest_ignores_member_order_and_set_array_order_but_changes_with_any_other_change()
    {
        var (manifest, _) = ReadTyped(TestSupport.Parse(FixtureText()));
        var reordered = manifest! with { Integrity = manifest.Integrity with { Files = manifest.Integrity.Files.Reverse().ToList() } };
        Assert.Equal(ManifestWriter.ComputeDigest(manifest), ManifestWriter.ComputeDigest(reordered));
        var changed = manifest with { Revision = 2 };
        Assert.NotEqual(ManifestWriter.ComputeDigest(manifest), ManifestWriter.ComputeDigest(changed));
        var differentDigestField = manifest with { Integrity = manifest.Integrity with { PackageDigest = new string('f', 64) } };
        Assert.Equal(ManifestWriter.ComputeDigest(manifest), ManifestWriter.ComputeDigest(differentDigestField));
    }

    [Fact]
    public void Sets_in_the_manifest_print_sorted_so_the_print_does_not_depend_on_listing_order()
    {
        var a = new TestPackage("test:pkg/a").DependsOn("test:pkg/z", 1).DependsOn("test:pkg/b", 1).Requires("x.two", 1).Requires("x.one", 1).Manifest;
        var b = new TestPackage("test:pkg/a").DependsOn("test:pkg/b", 1).DependsOn("test:pkg/z", 1).Requires("x.one", 1).Requires("x.two", 1).Manifest;
        Assert.Equal(ManifestWriter.ToCanonicalBytes(a), ManifestWriter.ToCanonicalBytes(b));
    }

    [Fact]
    public void Required_members_are_enforced_by_the_schema()
    {
        var node = TestSupport.Parse(FixtureText());
        foreach (var required in new[] { "package_id", "package_type", "revision", "backward_compatible_since", "schema_version", "engine", "required_capabilities", "dependencies", "entry_points", "integrity" })
        {
            var without = new ContentJsonObject(node.Members.Where(m => m.Key != required));
            var json = CanonicalJsonPrinter.PrintToString(without, ManifestWriter.OrderOf);
            Assert.Contains(SchemaViolations(json), v => v.Keyword == "required" && v.Pointer == "/" + required);
        }
    }

    [Fact]
    public void Unknown_members_including_the_reserved_generator_version_are_rejected()
    {
        var json = FixtureText().Replace("  \"revision\": 1,", "  \"required_generator_version\": 1,\n  \"revision\": 1,", StringComparison.Ordinal);
        Assert.Contains(SchemaViolations(json), v => v.Keyword == "additionalProperties" && v.Pointer == "/required_generator_version");
    }

    [Theory]
    [InlineData("\"package_id\": \"test:pkg/fixture-mystery\"", "\"package_id\": \"Test:pkg/Fixture\"", "/package_id", "pattern")]
    [InlineData("\"package_type\": \"mystery\"", "\"package_type\": \"campaign_x\"", "/package_type", "enum")]
    [InlineData("\"revision\": 1,\n  \"schema", "\"revision\": 0,\n  \"schema", "/revision", "minimum")]
    [InlineData("\"min_version\": \"0.1.0\"", "\"min_version\": \"0.1\"", "/engine/min_version", "pattern")]
    [InlineData("\"algorithm\": \"sha256\"", "\"algorithm\": \"md5\"", "/integrity/algorithm", "const")]
    public void Invalid_member_values_are_schema_violations_with_pointer_and_keyword(string from, string to, string pointer, string keyword)
    {
        var json = FixtureText().Replace(from, to, StringComparison.Ordinal);
        Assert.NotEqual(FixtureText(), json);
        Assert.Contains(SchemaViolations(json), v => v.Pointer == pointer && v.Keyword == keyword);
    }

    [Fact]
    public void Package_type_names_map_one_to_one_and_include_the_campaign_type()
    {
        Assert.Equal(6, PackageTypeNames.All.Count);
        foreach (var type in PackageTypeNames.All)
        {
            Assert.True(PackageTypeNames.TryParse(PackageTypeNames.ToContentName(type), out var back));
            Assert.Equal(type, back);
        }

        Assert.True(PackageTypeNames.TryParse("campaign", out _));
        Assert.False(PackageTypeNames.TryParse("Campaign", out _));
        var schema = TestSupport.Parse(File.ReadAllText(Path.Combine(TestSupport.RepositoryRoot(), "schemas", "content", "v1", "manifest.schema.json")));
        var enumValues = schema.GetObject("properties")!.GetObject("package_type")!.GetArray("enum")!.Items.Cast<ContentJsonString>().Select(s => s.Value);
        Assert.Equal(PackageTypeNames.All.Select(PackageTypeNames.ToContentName).Order(StringComparer.Ordinal), enumValues.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void An_integer_field_never_accepts_a_fractional_token_even_though_json_schema_does()
    {
        var node = TestSupport.Parse(FixtureText().Replace("\"revision\": 1,\n  \"schema", "\"revision\": 1.0,\n  \"schema", StringComparison.Ordinal));
        var (manifest, diagnostics) = ReadTyped(node);
        Assert.Null(manifest);
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.SchemaNumberForm && d.Subject.Pointer == "/revision");
    }

    [Fact]
    public void Compatibility_cannot_claim_a_revision_later_than_the_package_itself()
    {
        var node = TestSupport.Parse(FixtureText().Replace("\"backward_compatible_since\": 1", "\"backward_compatible_since\": 2", StringComparison.Ordinal));
        var (manifest, diagnostics) = ReadTyped(node);
        Assert.Null(manifest);
        Assert.Contains(diagnostics, d => d.Subject.Pointer == "/backward_compatible_since");
    }

    [Fact]
    public void Duplicate_capabilities_and_dependencies_are_rejected_and_a_campaign_cannot_have_dependencies()
    {
        var duplicateCapability = FixtureText().Replace("\"required_capabilities\": []", "\"required_capabilities\": [{\"id\":\"a.b\",\"version\":1},{\"id\":\"a.b\",\"version\":2}]", StringComparison.Ordinal);
        Assert.Contains(ReadTyped(TestSupport.Parse(duplicateCapability)).Diagnostics, d => d.Subject.Pointer == "/required_capabilities/1/id");

        var duplicateDependency = FixtureText().Replace("\"dependencies\": []", "\"dependencies\": [{\"package\":\"test:pkg/b\",\"min_revision\":1},{\"package\":\"test:pkg/b\",\"min_revision\":2}]", StringComparison.Ordinal);
        Assert.Contains(ReadTyped(TestSupport.Parse(duplicateDependency)).Diagnostics, d => d.Subject.Pointer == "/dependencies/1/package");

        var campaign = FixtureText().Replace("\"package_type\": \"mystery\"", "\"package_type\": \"campaign\"", StringComparison.Ordinal)
            .Replace("\"dependencies\": []", "\"dependencies\": [{\"package\":\"test:pkg/b\",\"min_revision\":1}]", StringComparison.Ordinal);
        Assert.Contains(ReadTyped(TestSupport.Parse(campaign)).Diagnostics, d => d.Subject.Pointer == "/dependencies");
    }

    [Fact]
    public void Identifiers_are_checked_with_the_authored_identifier_grammar_including_gen_and_length()
    {
        var node = TestSupport.Parse(FixtureText().Replace("test:pkg/fixture-mystery", "gen:abc:1", StringComparison.Ordinal));
        Assert.Contains(ReadTyped(node).Diagnostics, d => d.Code == DiagnosticCodes.SchemaInvalidIdentifier);
    }

    [Theory]
    [InlineData("0.1.0", "0.1.0", true)]
    [InlineData("1.2.3", "1.2.3", true)]
    [InlineData("1.10.0", "1.10.0", true)]
    [InlineData("0.1", null, false)]
    [InlineData("01.1.1", null, false)]
    [InlineData("1.1.1-beta", null, false)]
    [InlineData("a.b.c", null, false)]
    public void Engine_versions_parse_numerically(string text, string? roundTrip, bool ok)
    {
        Assert.Equal(ok, EngineVersion.TryParse(text, out var version));
        if (ok)
        {
            Assert.Equal(roundTrip, version.ToString());
        }
    }

    [Fact]
    public void Engine_versions_compare_per_component_and_the_range_is_half_open()
    {
        Assert.True(EngineVersion.TryParse("1.9.0", out var nineteen));
        Assert.True(EngineVersion.TryParse("1.10.0", out var tenth));
        Assert.True(nineteen < tenth);
        var range = new EngineCompatibility(new EngineVersion(0, 2, 0), new EngineVersion(1, 0, 0));
        Assert.True(range.Accepts(new EngineVersion(0, 2, 0)));
        Assert.True(range.Accepts(new EngineVersion(0, 99, 99)));
        Assert.False(range.Accepts(new EngineVersion(1, 0, 0)));
        Assert.False(range.Accepts(new EngineVersion(0, 1, 9)));
    }
}
