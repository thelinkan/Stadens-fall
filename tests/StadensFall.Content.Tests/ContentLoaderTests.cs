using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>The loader: file and package layer, schema layer, manifest-level dependency checks and integrity (content contracts 1, 2.4, 4.5, 5).</summary>
public class ContentLoaderTests
{
    private static InMemoryPackageSource Fixture() => TestSupport.CopyDirectory(TestSupport.FixtureDirectory("valid-mystery"));

    private static PackageLoadResult Load(IPackageSource source, EngineProfile? engine = null, ValidationProfile profile = ValidationProfile.Development) =>
        TestSupport.Loader(engine, profile).Load(source);

    private static IEnumerable<string> Errors(PackageLoadResult result) =>
        result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Code);

    // Owner decision 7 (2026-12-30): the civil-time rules are mandatory. The parameter is not optional (compile time), and null is refused at run time.
    [Fact]
    public void A_loader_cannot_be_constructed_without_civil_time_rules()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new ContentLoader(TestSupport.Engine(), TestSupport.EmbeddedValidator(), null!));
        Assert.Equal("time", exception.ParamName);
        Assert.NotNull(new ContentLoader(TestSupport.Engine(), TestSupport.EmbeddedValidator(), NodaTimeCivilTimeRules.Instance));
    }

    [Fact]
    public void The_valid_fixture_package_loads_from_a_directory_without_diagnostics()
    {
        var result = Load(new DirectoryPackageSource(TestSupport.FixtureDirectory("valid-mystery")));
        Assert.Empty(result.Diagnostics);
        var package = Assert.IsType<LoadedPackage>(result.Package);
        Assert.Equal("test:pkg/fixture-mystery", package.Manifest.PackageId.Value);
        var definition = Assert.Single(package.Definitions);
        Assert.Equal(("mystery", "test:mystery/fixture", "/definitions/0"), (definition.Kind, definition.Id.Value, definition.Pointer));
        Assert.Equal("resources/intro.txt", Assert.Single(package.Resources).Path);
    }

    [Fact]
    public void Loading_from_memory_and_from_a_directory_gives_the_same_result()
    {
        var fromDirectory = Load(new DirectoryPackageSource(TestSupport.FixtureDirectory("valid-mystery"))).Package!;
        var fromMemory = Load(Fixture()).Package!;
        Assert.Equal(fromDirectory.Definitions.Select(d => d.Id.Value), fromMemory.Definitions.Select(d => d.Id.Value));
        Assert.Equal(fromDirectory.Resources, fromMemory.Resources);
    }

    [Fact]
    public void The_directory_source_lists_files_sorted_and_reads_them_within_a_size_bound()
    {
        var source = new DirectoryPackageSource(TestSupport.FixtureDirectory("valid-mystery"));
        var paths = source.ListFiles().Select(f => f.Path).ToList();
        Assert.Equal(paths.Order(StringComparer.Ordinal), paths);
        Assert.Equal(["definitions/mystery.json", "manifest.json", "resources/intro.txt"], paths);
        Assert.Throws<PackageFileTooLargeException>(() => source.ReadFile("manifest.json", 10));
    }

    [Fact]
    public void A_missing_manifest_is_file_010()
    {
        var result = Load(Fixture().Remove("manifest.json"));
        Assert.Equal([DiagnosticCodes.FileMissingManifestOrNestedRoot], Errors(result));
    }

    [Fact]
    public void A_changed_byte_is_an_integrity_mismatch_naming_the_file()
    {
        var source = Fixture();
        var bytes = (byte[])source.ReadFile("resources/intro.txt", 1000).Clone();
        bytes[0] ^= 1;
        source.Add("resources/intro.txt", bytes);
        var result = Load(source);
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.FileIntegrityMismatch && d.Subject.File == "resources/intro.txt");
        Assert.Contains("SHA-256", diagnostic.Message, StringComparison.Ordinal);
        Assert.Null(result.Package);
    }

    [Fact]
    public void A_file_of_the_wrong_size_is_an_integrity_mismatch()
    {
        var source = Fixture();
        source.Add("resources/intro.txt", source.ReadFile("resources/intro.txt", 1000).Concat(new byte[] { 0x0A }).ToArray());
        Assert.Contains(DiagnosticCodes.FileIntegrityMismatch, Errors(Load(source)));
    }

    [Fact]
    public void A_missing_listed_file_and_an_unlisted_file_are_file_009()
    {
        var missing = Load(Fixture().Remove("resources/intro.txt"));
        Assert.Contains(missing.Diagnostics, d => d.Code == DiagnosticCodes.FileMissingOrUnlisted && d.Subject.File == "resources/intro.txt");

        var extra = Load(Fixture().Add("resources/extra.txt", "x\n"));
        Assert.Contains(extra.Diagnostics, d => d.Code == DiagnosticCodes.FileMissingOrUnlisted && d.Subject.File == "resources/extra.txt");
    }

    [Fact]
    public void A_changed_manifest_member_breaks_the_package_digest()
    {
        var source = Fixture();
        var text = System.Text.Encoding.UTF8.GetString(source.ReadFile("manifest.json", 10_000)).Replace("\"title\": \"Provpaket\"", "\"title\": \"Andrat\"", StringComparison.Ordinal);
        source.Add("manifest.json", text);
        var result = Load(source);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.FileIntegrityMismatch && d.Subject.Pointer == "/integrity/package_digest");
    }

    [Fact]
    public void An_unsupported_schema_version_is_rejected_with_no_greater_or_equal_rule()
    {
        var source = Fixture();
        source.Add("manifest.json", System.Text.Encoding.UTF8.GetString(source.ReadFile("manifest.json", 10_000)).Replace("\"schema_version\": 1", "\"schema_version\": 2", StringComparison.Ordinal));
        var result = Load(source);
        Assert.Equal([DiagnosticCodes.SchemaUnsupportedVersion], Errors(result));
    }

    [Fact]
    public void A_definition_is_interpreted_from_the_exact_bytes_that_were_verified_even_if_the_source_changes_afterwards()
    {
        // M01 post-gate review (2026-12-30), finding 4: the definition file was read a second time after its digest had been verified.
        var inner = Fixture();
        var expected = Load(Fixture()).Package!.Definitions.Select(d => d.Id.Value).ToList();
        Assert.Equal(["test:mystery/fixture"], expected);

        var substituted = System.Text.Encoding.UTF8.GetBytes(System.Text.Encoding.UTF8.GetString(inner.ReadFile("definitions/mystery.json", 10_000)).Replace("fixture", "swapped", StringComparison.Ordinal));
        var source = new ChangingSource(inner, "definitions/mystery.json", substituted);

        var result = Load(source);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(expected, result.Package!.Definitions.Select(d => d.Id.Value));
        Assert.Equal(1, source.ReadsOf("definitions/mystery.json"));
    }

    [Fact]
    public void A_text_resource_is_checked_from_the_exact_bytes_that_were_verified_even_if_the_source_changes_afterwards()
    {
        var inner = Fixture();
        var source = new ChangingSource(inner, "resources/intro.txt", [0xFF, 0xFE, 0x00]);

        var result = Load(source);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(1, source.ReadsOf("resources/intro.txt"));
        Assert.Single(result.Package!.Resources);
    }

    [Theory]
    [InlineData("2147483647")]
    [InlineData("2147483648")]
    [InlineData("3000000000")]
    [InlineData("9007199254740991")]
    [InlineData("-3000000000")]
    public void A_schema_version_outside_the_integer_range_is_an_unsupported_schema_version_and_never_an_exception(string version)
    {
        // M01 post-gate review (2026-12-30), finding 3: the version check ran before schema validation and cast the number with a checked conversion.
        var source = Fixture();
        source.Add("manifest.json", System.Text.Encoding.UTF8.GetString(source.ReadFile("manifest.json", 10_000)).Replace("\"schema_version\": 1", $"\"schema_version\": {version}", StringComparison.Ordinal));
        var result = Load(source);
        Assert.Equal([DiagnosticCodes.SchemaUnsupportedVersion], Errors(result));
        Assert.Null(result.Package);
    }

    [Theory]
    [InlineData("\"revision\": 1", "\"revision\": 3000000000")]
    [InlineData("\"backward_compatible_since\": 1", "\"backward_compatible_since\": 3000000000")]
    public void Another_numeric_manifest_field_outside_the_integer_range_is_a_schema_finding_and_never_an_exception(string original, string replacement)
    {
        var source = Fixture();
        source.Add("manifest.json", System.Text.Encoding.UTF8.GetString(source.ReadFile("manifest.json", 10_000)).Replace(original, replacement, StringComparison.Ordinal));
        var result = Load(source);
        Assert.NotEmpty(Errors(result));
        Assert.All(Errors(result), code => Assert.StartsWith("SFC-", code, StringComparison.Ordinal));
        Assert.Null(result.Package);
    }

    [Fact]
    public void An_unknown_manifest_member_is_schema_003_and_a_wrong_value_is_schema_001_with_pointer()
    {
        var source = Fixture();
        var text = System.Text.Encoding.UTF8.GetString(source.ReadFile("manifest.json", 10_000));
        source.Add("manifest.json", text.Replace("  \"revision\": 1,", "  \"bonus\": true,\n  \"revision\": 0,", StringComparison.Ordinal));
        var result = Load(source);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.SchemaNullOrUnknownMember && d.Subject.Pointer == "/bonus");
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.SchemaViolation && d.Subject.Pointer == "/revision" && d.Message.StartsWith("minimum", StringComparison.Ordinal));
    }

    [Fact]
    public void An_engine_outside_the_declared_range_and_an_unsupported_capability_are_reported_and_loading_continues()
    {
        var package = new TestPackage("test:pkg/needs", PackageType.Mystery)
            .Defines("mystery", "test:mystery/needs")
            .Requires("investigation.interview", 2);
        package.Engine = new EngineCompatibility(new EngineVersion(1, 0, 0), new EngineVersion(2, 0, 0));
        var (source, _) = package.Build();

        var result = Load(source, TestSupport.Engine(c => c.Register("investigation.interview", 1), new EngineVersion(0, 2, 0)));
        Assert.Contains(DiagnosticCodes.DepEngineVersion, Errors(result));
        var capability = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.DepUnsupportedCapability);
        Assert.Equal("/required_capabilities/0", capability.Subject.Pointer);
        Assert.Contains("version 2", capability.Message, StringComparison.Ordinal);

        var ok = Load(package.Build().Source, TestSupport.Engine(c => c.Register("investigation.interview", 1, 2), new EngineVersion(1, 5, 0)));
        Assert.Empty(ok.Diagnostics);
    }

    [Fact]
    public void A_mystery_package_defines_exactly_one_mystery_and_a_campaign_exactly_one_sequence()
    {
        Assert.Contains(DiagnosticCodes.SchemaViolation, Errors(Load(new TestPackage("test:pkg/m", PackageType.Mystery).Build().Source)));
        Assert.Contains(DiagnosticCodes.SchemaViolation, Errors(Load(new TestPackage("test:pkg/m", PackageType.Mystery).Defines("mystery", "test:mystery/a").Defines("mystery", "test:mystery/b").Build().Source)));
        Assert.Empty(Load(new TestPackage("test:pkg/m", PackageType.Mystery).Defines("mystery", "test:mystery/a").Build().Source).Diagnostics);

        Assert.Contains(DiagnosticCodes.SchemaViolation, Errors(Load(new TestPackage("test:pkg/c", PackageType.Campaign).Build().Source)));
        Assert.Contains(DiagnosticCodes.HistInvalidSequence, Errors(Load(new TestPackage("test:pkg/c", PackageType.Campaign).Defines("campaign_sequence", "test:campaign/a").Defines("campaign_sequence", "test:campaign/b").Build().Source)));
        Assert.Empty(Load(new TestPackage("test:pkg/c", PackageType.Campaign).Defines("campaign_sequence", "test:campaign/a").Build().Source).Diagnostics);
    }

    [Fact]
    public void Duplicate_identifiers_in_one_package_are_ref_004_naming_every_definition()
    {
        var (source, _) = new TestPackage("test:pkg/d").Defines("person", "test:person/a").Defines("object", "test:person/a").Defines("person", "test:person/a").Build();
        var diagnostic = Assert.Single(Load(source).Diagnostics, d => d.Code == DiagnosticCodes.RefDuplicateDefinition);
        Assert.Equal("test:person/a", diagnostic.Subject.EntityId);
        Assert.Equal(2, diagnostic.Related.Count);
        Assert.All(diagnostic.Related, r => Assert.Equal("conflicts_with", r.Role));
    }

    [Fact]
    public void A_generated_identity_in_authored_content_is_ref_006_and_an_invalid_identifier_is_a_schema_violation_with_the_pointer()
    {
        var (generated, _) = new TestPackage("test:pkg/g").Defines("person", "gen:0123456789abcdef0123456789abcdef:1").Build();
        var generatedResult = Load(generated);
        Assert.Contains(generatedResult.Diagnostics, d => d.Code == DiagnosticCodes.RefGeneratedIdentity && d.Subject.Pointer == "/definitions/0/id");
        Assert.Null(generatedResult.Package);

        var (invalid, _) = new TestPackage("test:pkg/g").Defines("person", "Test:Person/A").Build();
        Assert.Contains(Load(invalid).Diagnostics, d => d.Code == DiagnosticCodes.SchemaViolation && d.Subject.Pointer == "/definitions/0/id" && d.Message.StartsWith("oneOf", StringComparison.Ordinal));
    }

    [Fact]
    public void Definitions_are_sorted_by_identifier_whatever_the_file_or_listing_order()
    {
        var ascending = new TestPackage("test:pkg/o").Defines("person", "test:person/a").Defines("person", "test:person/b").Defines("person", "test:person/c").Build().Source;
        var descending = new TestPackage("test:pkg/o").Defines("person", "test:person/c").Defines("person", "test:person/b").Defines("person", "test:person/a").Build().Source;
        var first = Load(ascending).Package!.Definitions.Select(d => d.Id.Value);
        var second = Load(descending).Package!.Definitions.Select(d => d.Id.Value);
        Assert.Equal(["test:person/a", "test:person/b", "test:person/c"], first);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Moving_a_definition_to_another_file_keeps_its_identity()
    {
        var original = new TestPackage("test:pkg/m").Defines("person", "test:person/a").Build();
        var source = original.Source;
        var definitionBytes = source.ReadFile("definitions/definitions.json", 100_000);
        source.Remove("definitions/definitions.json");
        source.Add("definitions/people/renamed.json", definitionBytes);
        var manifest = original.Manifest with
        {
            Integrity = original.Manifest.Integrity with
            {
                Files = [new IntegrityFile("definitions/people/renamed.json", definitionBytes.Length, Sha256Hex.Of(definitionBytes))],
            },
        };
        manifest = ManifestWriter.WithComputedDigest(manifest);
        source.Add("manifest.json", ManifestWriter.ToCanonicalBytes(manifest));
        var result = Load(source);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("test:person/a", Assert.Single(result.Package!.Definitions).Id.Value);
        Assert.Equal("definitions/people/renamed.json", result.Package.Definitions[0].File);
    }

    // ---- paths, links and limits ---------------------------------------------------------------------------------

    [Fact]
    public void Unsafe_file_names_links_and_case_collisions_are_rejected()
    {
        var source = Fixture();
        source.Add("resources/CON.txt", "x\n");
        source.Add("resources/a.png", new byte[] { 1 });
        source.Add("resources/linked.txt", Array.Empty<byte>(), isLink: true);
        source.Add("resources/Intro.txt", "y\n");
        var result = Load(source);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.FileUnsafePath && d.Subject.File == "resources/CON.txt");
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.FileUnsafePath && d.Subject.File == "resources/a.png");
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.FileLink && d.Subject.File == "resources/linked.txt");
        var collision = Assert.Single(result.Diagnostics, d => d.Message.Contains("only by case", StringComparison.Ordinal));
        Assert.Single(collision.Related);
    }

    [Fact]
    public void Entry_points_are_validated_as_paths_and_must_match_files()
    {
        var text = System.Text.Encoding.UTF8.GetString(Fixture().ReadFile("manifest.json", 10_000));
        var traversal = Fixture();
        traversal.Add("manifest.json", text.Replace("\"definitions/\"", "\"../outside/\"", StringComparison.Ordinal));
        Assert.Contains(Load(traversal).Diagnostics, d => d.Code == DiagnosticCodes.FileUnsafePath && d.Subject.Pointer == "/entry_points/definitions/0");

        var missing = Fixture();
        missing.Add("manifest.json", text.Replace("\"definitions/\"", "\"nothing/\"", StringComparison.Ordinal));
        Assert.Contains(Load(missing).Diagnostics, d => d.Code == DiagnosticCodes.FileMissingOrUnlisted && d.Subject.Pointer == "/entry_points/definitions/0");
    }

    [Fact]
    public void An_oversized_document_is_file_004_before_it_is_parsed_and_too_many_files_are_rejected()
    {
        var limits = ContentJsonLimits.Default with { MaxDocumentBytes = 50 };
        var oversized = new ContentLoader(TestSupport.Engine(), TestSupport.EmbeddedValidator(), NodaTimeCivilTimeRules.Instance, limits).Load(Fixture());
        Assert.Contains(oversized.Diagnostics, d => d.Code == DiagnosticCodes.FileLimitExceeded);

        var tooMany = new ContentLoader(TestSupport.Engine(), TestSupport.EmbeddedValidator(), NodaTimeCivilTimeRules.Instance, ContentJsonLimits.Default with { MaxFilesPerPackage = 2 }).Load(Fixture());
        Assert.Equal([DiagnosticCodes.FileLimitExceeded], tooMany.Diagnostics.Select(d => d.Code));
        Assert.Contains("MaxFilesPerPackage", tooMany.Diagnostics[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_json_syntax_error_in_a_definition_file_names_the_file_and_stops_that_file_only()
    {
        var (source, manifest) = new TestPackage("test:pkg/s").Defines("person", "test:person/a").Build();
        var broken = TestSupport.Bytes("{ \"definitions\": [ ,] }");
        source.Add("definitions/definitions.json", broken);
        source.Add("manifest.json", ManifestWriter.ToCanonicalBytes(ManifestWriter.WithComputedDigest(manifest with
        {
            Integrity = manifest.Integrity with { Files = [new IntegrityFile("definitions/definitions.json", broken.Length, Sha256Hex.Of(broken))] },
        })));
        var result = Load(source);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.FileSyntax && d.Subject.File == "definitions/definitions.json");
    }

    // ---- text resources, format check ------------------------------------------------------------------------------

    private static PackageLoadResult LoadWithResource(byte[] resource, ValidationProfile profile = ValidationProfile.Development)
    {
        var (source, manifest) = new TestPackage("test:pkg/r").Defines("person", "test:person/a").Resource("resources/t.txt", "x\n").Build();
        source.Add("resources/t.txt", resource);
        var files = manifest.Integrity.Files.Select(f => f.Path == "resources/t.txt" ? f with { Bytes = resource.Length, Sha256 = Sha256Hex.Of(resource) } : f).ToList();
        source.Add("manifest.json", ManifestWriter.ToCanonicalBytes(ManifestWriter.WithComputedDigest(manifest with { Integrity = manifest.Integrity with { Files = files } })));
        return Load(source, profile: profile);
    }

    [Fact]
    public void Text_resources_must_be_utf8_without_bom_and_nfc()
    {
        Assert.Contains(DiagnosticCodes.FileBadEncoding, Errors(LoadWithResource([0xEF, 0xBB, 0xBF, 0x78])));
        Assert.Contains(DiagnosticCodes.FileBadEncoding, Errors(LoadWithResource([0xC3, 0x28])));
        Assert.Contains(DiagnosticCodes.FileNotNfc, Errors(LoadWithResource(TestSupport.Bytes("A\u030A\n"))));
        Assert.Empty(LoadWithResource(TestSupport.Bytes("Åke\n")).Diagnostics);
    }

    [Fact]
    public void A_text_resource_with_crlf_is_accepted_and_reported_by_the_format_check_which_is_an_error_in_release()
    {
        var development = LoadWithResource(TestSupport.Bytes("a\r\nb\r\n"));
        Assert.NotNull(development.Package);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(development.Diagnostics).Severity);

        var release = LoadWithResource(TestSupport.Bytes("a\r\nb\r\n"), ValidationProfile.Release);
        Assert.Null(release.Package);
        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(release.Diagnostics).Severity);
        Assert.Equal(DiagnosticCodes.FileNotCanonical, release.Diagnostics[0].Code);
    }

    [Fact]
    public void A_non_canonical_definition_file_is_file_007_warning_or_error_by_profile()
    {
        var (source, manifest) = new TestPackage("test:pkg/f").Defines("person", "test:person/a").Build();
        var loose = TestSupport.Bytes("{\"definitions\":[{\"kind\":\"person\",\"id\":\"test:person/a\"," + TestSupport.PersonMembersJson + "}]}");
        source.Add("definitions/definitions.json", loose);
        source.Add("manifest.json", ManifestWriter.ToCanonicalBytes(ManifestWriter.WithComputedDigest(manifest with
        {
            Integrity = manifest.Integrity with { Files = [new IntegrityFile("definitions/definitions.json", loose.Length, Sha256Hex.Of(loose))] },
        })));
        var development = Load(source);
        Assert.NotNull(development.Package);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(development.Diagnostics, d => d.Code == DiagnosticCodes.FileNotCanonical).Severity);
        Assert.Null(Load(source, profile: ValidationProfile.Release).Package);
    }

    [Fact]
    public void Diagnostics_are_sorted_and_the_same_for_the_same_input()
    {
        var source = Fixture();
        source.Add("resources/CON.txt", "x\n");
        source.Add("zzz.png", new byte[] { 1 });
        var first = Load(source).Diagnostics;
        var second = Load(source).Diagnostics;
        Assert.Equal(first.Select(d => (d.Code, d.Subject.File, d.Message)), second.Select(d => (d.Code, d.Subject.File, d.Message)));
        Assert.Equal(DiagnosticCollector.Sort(first).Select(d => d.Message), first.Select(d => d.Message));
    }

    // ---- discovery ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Discovery_finds_package_roots_by_manifest_json_and_rejects_nested_roots()
    {
        var tree = new InMemoryPackageSource()
            .Add("town/base/manifest.json", "{}")
            .Add("town/base/definitions/x.json", "{}")
            .Add("mysteries/a/manifest.json", "{}")
            .Add("mysteries/a/nested/manifest.json", "{}")
            .Add("mysteries/a-b/manifest.json", "{}")
            .Add("mysteries/a/zzz/deeper/manifest.json", "{}");
        var (packages, diagnostics) = PackageDiscovery.Discover(tree);
        Assert.Equal(["mysteries/a", "mysteries/a-b", "town/base"], packages.Select(p => p.Directory));
        Assert.Equal(2, diagnostics.Count(d => d.Code == DiagnosticCodes.FileMissingManifestOrNestedRoot));
        Assert.Equal(["manifest.json"], packages[0].Source.ListFiles().Select(f => f.Path).Where(p => p == "manifest.json"));
    }

    [Fact]
    public void Discovery_does_not_depend_on_listing_order_and_gives_sub_sources_rooted_at_the_package()
    {
        var one = new InMemoryPackageSource().Add("b/manifest.json", "{}").Add("a/manifest.json", "{}").Add("a/x.json", "{}");
        var two = new InMemoryPackageSource().Add("a/x.json", "{}").Add("a/manifest.json", "{}").Add("b/manifest.json", "{}");
        Assert.Equal(PackageDiscovery.Discover(one).Packages.Select(p => p.Directory), PackageDiscovery.Discover(two).Packages.Select(p => p.Directory));
        Assert.Equal(["manifest.json", "x.json"], PackageDiscovery.Discover(one).Packages[0].Source.ListFiles().Select(f => f.Path));
    }
}
