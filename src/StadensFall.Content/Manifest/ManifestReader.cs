using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Core.Identity;

namespace StadensFall.Content.Manifest;

/// <summary>
/// Maps a manifest that already passed the bounded reader and the schema layer to <see cref="PackageManifest"/>, and applies the manifest-level
/// rules that JSON Schema cannot express (content contracts 2.1 and 2.4): integer tokens, identifier grammar, <c>backward_compatible_since</c>
/// within <c>[1, revision]</c>, no duplicate member of a set array, dependency revision ranges and the campaign rule.
/// </summary>
public static class ManifestReader
{
    public static (PackageManifest? Manifest, IReadOnlyList<Diagnostic> Diagnostics) Read(ContentJsonObject root, DiagnosticLocation? location = null)
    {
        var context = new Context(location ?? DiagnosticLocation.None);
        var manifest = Build(root, context);
        return (context.Diagnostics.Count == 0 ? manifest : null, context.Diagnostics);
    }

    private sealed class Context(DiagnosticLocation location)
    {
        public List<Diagnostic> Diagnostics { get; } = [];

        public void Error(string code, string pointer, string message) =>
            Diagnostics.Add(Diagnostic.Create(code, message, location with { Pointer = pointer }));
    }

    private static PackageManifest? Build(ContentJsonObject root, Context context)
    {
        var packageId = ReadId(root.GetString("package_id"), "/package_id", context);
        PackageType type = default;
        if (!PackageTypeNames.TryParse(root.GetString("package_type"), out type))
        {
            context.Error(DiagnosticCodes.SchemaViolation, "/package_type", "Unknown package_type.");
        }

        var revision = ReadInt(root, "revision", "/revision", context);
        var compatibleSince = ReadInt(root, "backward_compatible_since", "/backward_compatible_since", context);
        var schemaVersion = ReadInt(root, "schema_version", "/schema_version", context);
        if (revision is not null && compatibleSince is not null && compatibleSince > revision)
        {
            context.Error(DiagnosticCodes.SchemaViolation, "/backward_compatible_since", $"backward_compatible_since ({compatibleSince}) must not be greater than revision ({revision}).");
        }

        var engine = ReadEngine(root.GetObject("engine"), context);
        var capabilities = ReadCapabilities(root.GetArray("required_capabilities"), context);
        var dependencies = ReadDependencies(root.GetArray("dependencies"), context);
        var entryPoints = root.GetObject("entry_points") is { } ep
            ? new EntryPoints(Strings(ep.GetArray("definitions")), Strings(ep.GetArray("resources")))
            : null;
        var integrity = ReadIntegrity(root.GetObject("integrity"), context);
        var metadata = root.GetObject("public_metadata") is { } pm ? new PublicMetadata(pm.GetString("title"), pm.GetString("description")) : null;

        if (type == PackageType.Campaign && dependencies is { Count: > 0 })
        {
            context.Error(DiagnosticCodes.SchemaViolation, "/dependencies", "A campaign package must have dependencies: [] (contracts 2.1).");
        }

        if (context.Diagnostics.Count > 0 || packageId is null || revision is null || compatibleSince is null || schemaVersion is null
            || engine is null || capabilities is null || dependencies is null || entryPoints is null || integrity is null)
        {
            return null;
        }

        return new PackageManifest(packageId, type, revision.Value, compatibleSince.Value, schemaVersion.Value, engine, capabilities, dependencies, entryPoints, integrity, metadata);
    }

    private static AuthoredId? ReadId(string? text, string pointer, Context context)
    {
        var parse = AuthoredId.Parse(text);
        if (parse.IsSuccess)
        {
            return parse.Value;
        }

        context.Error(DiagnosticCodes.SchemaInvalidIdentifier, pointer, $"Invalid identifier '{text}': {parse.Failure.Message}");
        return null;
    }

    private static int? ReadInt(ContentJsonObject parent, string name, string pointer, Context context)
    {
        if (parent.Get(name) is not ContentJsonNumber number)
        {
            return null; // the schema layer reports a missing or mistyped member
        }

        if (!number.IsIntegerToken)
        {
            context.Error(DiagnosticCodes.SchemaNumberForm, pointer, $"'{number.Token}' is not allowed here: this field is an integer and a fraction is never accepted (contracts 5.1).");
            return null;
        }

        return checked((int)number.AsInt64());
    }

    private static EngineCompatibility? ReadEngine(ContentJsonObject? engine, Context context)
    {
        if (engine is null)
        {
            return null;
        }

        if (!EngineVersion.TryParse(engine.GetString("min_version"), out var min))
        {
            context.Error(DiagnosticCodes.SchemaViolation, "/engine/min_version", "min_version must be MAJOR.MINOR.PATCH.");
            return null;
        }

        EngineVersion? max = null;
        if (engine.Get("max_version_exclusive") is not null)
        {
            if (!EngineVersion.TryParse(engine.GetString("max_version_exclusive"), out var parsed))
            {
                context.Error(DiagnosticCodes.SchemaViolation, "/engine/max_version_exclusive", "max_version_exclusive must be MAJOR.MINOR.PATCH.");
                return null;
            }

            max = parsed;
            if (parsed <= min)
            {
                context.Error(DiagnosticCodes.SchemaViolation, "/engine/max_version_exclusive", "max_version_exclusive must be greater than min_version.");
            }
        }

        return new EngineCompatibility(min, max);
    }

    private static List<CapabilityRequirement>? ReadCapabilities(ContentJsonArray? array, Context context)
    {
        if (array is null)
        {
            return null;
        }

        var result = new List<CapabilityRequirement>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < array.Items.Count; i++)
        {
            if (array.Items[i] is not ContentJsonObject item || item.GetString("id") is not { } id)
            {
                continue;
            }

            var pointer = $"/required_capabilities/{i}";
            var version = ReadInt(item, "version", pointer + "/version", context);
            if (!seen.Add(id))
            {
                context.Error(DiagnosticCodes.SchemaViolation, pointer + "/id", $"Capability '{id}' is listed more than once.");
            }
            else if (version is not null)
            {
                result.Add(new CapabilityRequirement(id, version.Value));
            }
        }

        return result;
    }

    private static List<PackageDependency>? ReadDependencies(ContentJsonArray? array, Context context)
    {
        if (array is null)
        {
            return null;
        }

        var result = new List<PackageDependency>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < array.Items.Count; i++)
        {
            if (array.Items[i] is not ContentJsonObject item)
            {
                continue;
            }

            var pointer = $"/dependencies/{i}";
            var package = ReadId(item.GetString("package"), pointer + "/package", context);
            var min = ReadInt(item, "min_revision", pointer + "/min_revision", context);
            var max = ReadInt(item, "max_revision", pointer + "/max_revision", context);
            var optional = (item.Get("optional") as ContentJsonBoolean)?.Value ?? false;
            if (package is null || min is null)
            {
                continue;
            }

            if (!seen.Add(package.Value))
            {
                context.Error(DiagnosticCodes.SchemaViolation, pointer + "/package", $"Dependency '{package}' is listed more than once.");
            }

            if (max is not null && max < min)
            {
                context.Error(DiagnosticCodes.SchemaViolation, pointer + "/max_revision", "max_revision must not be smaller than min_revision.");
            }

            result.Add(new PackageDependency(package, min.Value, max, optional));
        }

        return result;
    }

    private static PackageIntegrity? ReadIntegrity(ContentJsonObject? integrity, Context context)
    {
        if (integrity is null)
        {
            return null;
        }

        var files = new List<IntegrityFile>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (integrity.GetArray("files") is { } array)
        {
            for (var i = 0; i < array.Items.Count; i++)
            {
                if (array.Items[i] is not ContentJsonObject item || item.GetString("path") is not { } path || item.GetString("sha256") is not { } sha)
                {
                    continue;
                }

                var pointer = $"/integrity/files/{i}";
                if (item.Get("bytes") is not ContentJsonNumber bytes)
                {
                    continue;
                }

                if (!bytes.IsIntegerToken)
                {
                    context.Error(DiagnosticCodes.SchemaNumberForm, pointer + "/bytes", $"'{bytes.Token}' is not allowed here: bytes is an integer (contracts 5.1).");
                    continue;
                }

                if (!seen.Add(path))
                {
                    context.Error(DiagnosticCodes.SchemaViolation, pointer + "/path", $"File '{path}' is listed more than once.");
                    continue;
                }

                files.Add(new IntegrityFile(path, bytes.AsInt64(), sha));
            }
        }

        return integrity.GetString("package_digest") is { } digest ? new PackageIntegrity(files, digest) : null;
    }

    private static List<string> Strings(ContentJsonArray? array) =>
        array?.Items.OfType<ContentJsonString>().Select(s => s.Value).ToList() ?? [];
}
