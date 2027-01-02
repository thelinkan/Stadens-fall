using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using StadensFall.Content.Behaviour;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;
using StadensFall.Content.Validation;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// A content directory of the fixtures (<c>tests/fixtures/content/&lt;name&gt;</c>, several package roots below it) held in memory, so that a test can change a
/// file and validate the result as a real package set. <see cref="Build"/> recomputes the integrity data of every package (sizes, hashes, digest), exactly as
/// the packaging tool does, so that a deliberate content mistake is reported by the layer under test and not as an integrity mismatch.
/// </summary>
internal sealed class FixtureSet
{
    private readonly SortedDictionary<string, byte[]> _files = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<PackageManifest, PackageManifest>> _manifestEdits = new(StringComparer.Ordinal);

    public static FixtureSet Load(string name)
    {
        var set = new FixtureSet();
        var root = new DirectoryInfo(TestSupport.FixtureDirectory(name));
        foreach (var file in root.EnumerateFiles("*", SearchOption.AllDirectories))
        {
            set._files[Path.GetRelativePath(root.FullName, file.FullName).Replace('\\', '/')] = File.ReadAllBytes(file.FullName);
        }

        return set;
    }

    /// <summary>The files as they are now (package manifests still carry the integrity data they were written with until <see cref="Build"/> recomputes it).</summary>
    public IReadOnlyDictionary<string, byte[]> Files => _files;

    /// <summary>A set made of exactly these files (task 2.12: the file-order property rewrites the layout of a whole content directory).</summary>
    public static FixtureSet FromFiles(IEnumerable<KeyValuePair<string, byte[]>> files)
    {
        var set = new FixtureSet();
        foreach (var (path, bytes) in files)
        {
            set._files[path] = bytes;
        }

        return set;
    }

    public string Text(string path) => new System.Text.UTF8Encoding(false).GetString(_files[path]);

    /// <summary>Replaces <paramref name="old"/> with <paramref name="replacement"/> in a file. The text must occur, so a test never silently changes nothing.</summary>
    public FixtureSet Replace(string path, string old, string replacement)
    {
        var text = Text(path);
        Assert.True(text.Contains(old, StringComparison.Ordinal), $"'{old}' does not occur in {path}.");
        _files[path] = TestSupport.Bytes(text.Replace(old, replacement, StringComparison.Ordinal));
        return this;
    }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Parses JSON text into a node, for building the value of an edit.</summary>
    public static JsonNode J(string json) => JsonNode.Parse(json)!;

    /// <summary>
    /// Edits the definition with the given identifier in a definition file. Structural, so a test does not depend on the layout of the file. The file is written
    /// back as ordinary indented JSON (not canonical, which the development profile only warns about).
    /// </summary>
    public FixtureSet EditDefinition(string path, string id, Action<JsonObject> edit)
    {
        var root = JsonNode.Parse(_files[path])!.AsObject();
        var definition = root["definitions"]!.AsArray().Select(d => d!.AsObject()).Single(d => d["id"]!.GetValue<string>() == id);
        edit(definition);
        _files[path] = TestSupport.Bytes(root.ToJsonString(Options));
        return this;
    }

    /// <summary>Appends a definition (JSON object text) to a definition file.</summary>
    public FixtureSet AddDefinition(string path, string definitionJson)
    {
        var root = JsonNode.Parse(_files[path])!.AsObject();
        root["definitions"]!.AsArray().Add(JsonNode.Parse(definitionJson));
        _files[path] = TestSupport.Bytes(root.ToJsonString(Options));
        return this;
    }

    public FixtureSet Write(string path, string text)
    {
        _files[path] = TestSupport.Bytes(text);
        return this;
    }

    public FixtureSet Remove(string path)
    {
        _files.Remove(path);
        return this;
    }

    /// <summary>Edits the manifest of the package at <paramref name="directory"/> (for example its required capabilities). Integrity is recomputed afterwards.</summary>
    public FixtureSet EditManifest(string directory, Func<PackageManifest, PackageManifest> edit)
    {
        _manifestEdits[directory] = edit;
        return this;
    }

    /// <summary>The whole content directory with valid integrity data in every package.</summary>
    public InMemoryPackageSource Build()
    {
        var result = new InMemoryPackageSource();
        var directories = _files.Keys.Where(k => k.EndsWith("/manifest.json", StringComparison.Ordinal)).Select(k => k[..k.LastIndexOf('/')]).ToList();
        foreach (var (path, bytes) in _files.Where(f => !f.Key.EndsWith("/manifest.json", StringComparison.Ordinal)))
        {
            result.Add(path, bytes);
        }

        foreach (var directory in directories)
        {
            var prefix = directory + "/";
            var read = ContentJsonReader.Read(_files[prefix + "manifest.json"]);
            var (manifest, _) = ManifestReader.Read((ContentJsonObject)read.Root!);
            Assert.NotNull(manifest);
            var files = _files
                .Where(f => f.Key.StartsWith(prefix, StringComparison.Ordinal) && f.Key != prefix + "manifest.json")
                .Select(f => new IntegrityFile(f.Key[prefix.Length..], f.Value.Length, Sha256Hex.Of(f.Value)))
                .OrderBy(f => f.Path, StringComparer.Ordinal)
                .ToList();
            manifest = manifest! with { Integrity = new PackageIntegrity(files, new string('0', 64)) };
            if (_manifestEdits.TryGetValue(directory, out var edit))
            {
                manifest = edit(manifest);
            }

            result.Add(prefix + "manifest.json", ManifestWriter.ToCanonicalBytes(ManifestWriter.WithComputedDigest(manifest)));
        }

        return result;
    }
}

/// <summary>The validator as the scenario tests use it: the development engine with the capability that the fixture condition needs, and that condition registered.</summary>
internal static class FixtureValidation
{
    public const string InterviewCapability = "investigation.interview";

    public static BehaviourRegistry Behaviours() =>
        new BehaviourRegistry().Register(new BehaviourTypeDescriptor(
            BehaviourCategory.Condition,
            "event_occurred",
            """
            {
              "$schema": "https://json-schema.org/draft/2020-12/schema",
              "$id": "urn:stadensfall:content:v1:behaviour:condition:event_occurred",
              "type": "object",
              "additionalProperties": false,
              "required": ["event"],
              "properties": { "event": { "type": "string", "maxLength": 128 } }
            }
            """,
            InterviewCapability));

    public static ContentValidator Validator(ValidationProfile profile = ValidationProfile.Development, bool engineHasCapability = true)
    {
        var catalogue = SchemaCatalogue.FromEmbedded(1);
        var engine = engineHasCapability ? TestSupport.Engine(c => c.Register(InterviewCapability, 1)) : TestSupport.Engine();
        return new ContentValidator(engine, new CorvusSchemaValidator(catalogue), NodaTimeCivilTimeRules.Instance, profile, catalogue, behaviours: Behaviours());
    }

    public static ContentValidationResult Validate(FixtureSet set, ValidationProfile profile = ValidationProfile.Development, bool engineHasCapability = true) =>
        Validator(profile, engineHasCapability).ValidateContentRoot(set.Build());

    public static List<Diagnostic> Errors(ContentValidationResult result) => result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
}
