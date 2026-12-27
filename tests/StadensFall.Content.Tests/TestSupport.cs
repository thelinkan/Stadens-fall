using System.Text;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;
using StadensFall.Core.Identity;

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

    public static string FixtureDirectory(string name) => Path.Combine(RepositoryRoot(), "tests", "fixtures", "content", name);

    public static byte[] Bytes(string text) => Utf8.GetBytes(text);

    public static AuthoredId Id(string text) => AuthoredId.Parse(text).Value;

    public static CorvusSchemaValidator EmbeddedValidator() => new(SchemaCatalogue.FromEmbedded(1));

    public static EngineProfile Engine(Action<CapabilityRegistry>? capabilities = null, EngineVersion? version = null)
    {
        var registry = new CapabilityRegistry();
        capabilities?.Invoke(registry);
        return new EngineProfile(version ?? new EngineVersion(0, 2, 0), EngineProfile.M01SchemaVersions, registry);
    }

    public static ContentLoader Loader(EngineProfile? engine = null, ValidationProfile profile = ValidationProfile.Development) =>
        new(engine ?? Engine(), EmbeddedValidator(), profile: profile);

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
        var definitionFile = ContentFile(
            "definitions/definitions.json",
            new ContentJsonObject([new("definitions", new ContentJsonArray(_definitions.Select(d => (ContentJsonValue)new ContentJsonObject(
            [
                new("id", new ContentJsonString(d.Id)),
                new("kind", new ContentJsonString(d.Kind)),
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

    private static (string Path, byte[] Bytes) ContentFile(string path, ContentJsonValue value) => (path, CanonicalJsonPrinter.Print(value));
}
