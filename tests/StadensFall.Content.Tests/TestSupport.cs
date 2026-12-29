using System.Text;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;
using StadensFall.Core.Identity;
using StadensFall.Time;

namespace StadensFall.Content.Tests;

internal static class TestSupport
{
    private static readonly UTF8Encoding Utf8 = new(false);

    public static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "StadensFall.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("StadensFall.slnx was not found above the test output directory.");
    }

    /// <summary>The members that a <c>person</c> definition needs besides <c>id</c> and <c>kind</c> (the real kind schema): a background person whose attributes are explicitly unknown.</summary>
    public static IReadOnlyList<KeyValuePair<string, ContentJsonValue>> PersonMembers { get; } =
    [
        new("attributes_unknown", new ContentJsonBoolean(true)),
        new("presence", new ContentJsonString("permanent_resident")),
        new("provenance", new ContentJsonString("authored")),
        new("recurrence", new ContentJsonString("newly_introduced")),
        new("relevance", new ContentJsonString("background")),
    ];

    /// <summary>The same members as JSON text, to append after <c>"kind":"person"</c>.</summary>
    public const string PersonMembersJson = "\"attributes_unknown\":true,\"presence\":\"permanent_resident\",\"provenance\":\"authored\",\"recurrence\":\"newly_introduced\",\"relevance\":\"background\"";

    public static string FixtureDirectory(string name) => Path.Combine(RepositoryRoot(), "tests", "fixtures", "content", name);

    public static byte[] Bytes(string text) => Utf8.GetBytes(text);

    public static AuthoredId Id(string text) => AuthoredId.Parse(text).Value;

    public static CorvusSchemaValidator EmbeddedValidator() => new(SchemaCatalogue.FromEmbedded(1));

    public static EngineProfile Engine(Action<CapabilityRegistry>? capabilities = null, EngineVersion? version = null)
    {
        var registry = new CapabilityRegistry();
        capabilities?.Invoke(registry);
        return new EngineProfile(version ?? EngineProfile.DevelopmentVersion, EngineProfile.M01SchemaVersions, registry);
    }

    public static ContentLoader Loader(EngineProfile? engine = null, ValidationProfile profile = ValidationProfile.Development) =>
        new(engine ?? Engine(), EmbeddedValidator(), NodaTimeCivilTimeRules.Instance, profile: profile);

    /// <summary>The embedded schemas (which include the real campaign_sequence and mystery kind schemas) plus the test-only person kind schema below, as the schema walkers (order, number tokens) see them.</summary>
    public static SchemaCatalogue CatalogueWithTestKinds() => SchemaCatalogue.FromEmbedded(1).Combine(SchemaCatalogue.FromDocuments([TestPersonKindSchema]));

    public static ContentLoader LoaderWithTestKinds(ValidationProfile profile = ValidationProfile.Development) =>
        new(Engine(), EmbeddedValidator(), NodaTimeCivilTimeRules.Instance, profile: profile, catalogue: CatalogueWithTestKinds());

    /// <summary>Test-only kind schema for <c>person</c>: a decimal with scale 2, an integer, a set of strings, a set of objects by id and an ordered list.</summary>
    public const string TestPersonKindSchema = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "$id": "urn:stadensfall:content:v1:kind:object",
          "type": "object",
          "additionalProperties": true,
          "properties": {
            "weight": { "type": "number", "x-sf-type": "decimal", "x-sf-scale": 2 },
            "precise": { "type": "number", "x-sf-type": "decimal", "x-sf-scale": 9 },
            "count": { "type": "integer" },
            "tags": { "type": "array", "x-sf-array": "set", "items": { "type": "string" } },
            "links": {
              "type": "array",
              "x-sf-array": "set",
              "x-sf-key": "id",
              "items": { "type": "object", "additionalProperties": true, "properties": { "id": { "type": "string" }, "amount": { "type": "number", "x-sf-type": "decimal", "x-sf-scale": 1 } } }
            },
            "steps": { "type": "array", "x-sf-array": "ordered", "items": { "type": "string" } },
            "unmarked": { "type": "array", "items": { "type": "string" } }
          }
        }
        """;

    public static ContentJsonObject Parse(string json)
    {
        var read = ContentJsonReader.Read(Bytes(json));
        return read.Root as ContentJsonObject ?? throw new InvalidOperationException(read.Error?.Message ?? "not an object");
    }

    public static InMemoryPackageSource CopyDirectory(string directory)
    {
        var source = new InMemoryPackageSource();
        var root = new DirectoryInfo(directory);
        foreach (var file in root.EnumerateFiles("*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root.FullName, file.FullName).Replace('\\', '/');
            source.Add(relative, File.ReadAllBytes(file.FullName));
        }

        return source;
    }

    public static IEnumerable<string> Codes(IEnumerable<Diagnostic> diagnostics) => diagnostics.Select(d => d.Code);
}

/// <summary>Builds a valid in-memory package with correct sizes, hashes and digest (the packaging tool of the future, in test form).</summary>
internal sealed class TestPackage
{
    private readonly List<(string Kind, string Id)> _definitions = [];
    private readonly List<(string Path, string Text)> _resources = [];
    private readonly List<PackageDependency> _dependencies = [];
    private readonly List<CapabilityRequirement> _capabilities = [];
    private string? _rawDefinitions;

    public TestPackage(string id, PackageType type = PackageType.TownBase, int revision = 1, int compatibleSince = 1)
    {
        Id = id;
        Type = type;
        Revision = revision;
        CompatibleSince = compatibleSince;
    }

    public string Id { get; }

    public PackageType Type { get; }

    public int Revision { get; }

    public int CompatibleSince { get; }

    public EngineCompatibility Engine { get; set; } = new(new EngineVersion(0, 1, 0), null);

    public TestPackage Defines(string kind, string id)
    {
        _definitions.Add((kind, id));
        return this;
    }

    /// <summary>Replaces the generated definition file by this exact text (for tests that need members, numbers or an order of their own).</summary>
    public TestPackage WithRawDefinitions(string json)
    {
        _rawDefinitions = json;
        return this;
    }

    public TestPackage Resource(string path, string text)
    {
        _resources.Add((path, text));
        return this;
    }

    public TestPackage DependsOn(string package, int min, int? max = null, bool optional = false)
    {
        _dependencies.Add(new PackageDependency(TestSupport.Id(package), min, max, optional));
        return this;
    }

    public TestPackage Requires(string capability, int version)
    {
        _capabilities.Add(new CapabilityRequirement(capability, version));
        return this;
    }

    public (InMemoryPackageSource Source, PackageManifest Manifest) Build()
    {
        var source = new InMemoryPackageSource();
        var files = new List<IntegrityFile>();
        (string Path, byte[] Bytes) definitionFile = _rawDefinitions is not null
            ? ("definitions/definitions.json", TestSupport.Bytes(_rawDefinitions))
            : ContentFile(
            "definitions/definitions.json",
            new ContentJsonObject([new("definitions", new ContentJsonArray(_definitions.Select(d => (ContentJsonValue)new ContentJsonObject(
            [
                new("id", new ContentJsonString(d.Id)),
                new("kind", new ContentJsonString(d.Kind)),
                .. d.Kind == "person" ? TestSupport.PersonMembers : [],
            ]))))]));
        source.Add(definitionFile.Path, definitionFile.Bytes);
        files.Add(new IntegrityFile(definitionFile.Path, definitionFile.Bytes.Length, Sha256Hex.Of(definitionFile.Bytes)));
        foreach (var (path, text) in _resources)
        {
            var bytes = TestSupport.Bytes(text);
            source.Add(path, bytes);
            files.Add(new IntegrityFile(path, bytes.Length, Sha256Hex.Of(bytes)));
        }

        var manifest = new PackageManifest(
            TestSupport.Id(Id),
            Type,
            Revision,
            CompatibleSince,
            1,
            Engine,
            _capabilities.ToList(),
            _dependencies.ToList(),
            new EntryPoints(["definitions/"], _resources.Count > 0 ? ["resources/"] : []),
            new PackageIntegrity(files, new string('0', 64)),
            null);
        manifest = ManifestWriter.WithComputedDigest(manifest);
        source.Add("manifest.json", ManifestWriter.ToCanonicalBytes(manifest));
        return (source, manifest);
    }

    public PackageManifest Manifest => Build().Manifest;

    private static (string Path, byte[] Bytes) ContentFile(string path, ContentJsonValue value) =>
        (path, CanonicalJsonPrinter.Print(value, new SchemaOrder(SchemaCatalogue.FromEmbedded(1)).ForDefinitionFile(SchemaIds.Definitions)));
}
