using StadensFall.Content.Json;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;

namespace StadensFall.Content.Manifest;

/// <summary>
/// The canonical printer for manifests and the package digest (content contracts sections 4.5 and 5). Set arrays (capabilities, dependencies, integrity
/// files) are printed sorted by their key, so the printed manifest is a pure function of its meaning.
/// </summary>
public static class ManifestWriter
{
    /// <summary>
    /// Order classes of the manifest arrays (contracts 5.2 rule 4), read from the <c>x-sf-array</c> annotations of the embedded manifest schema.
    /// Capabilities, dependencies and integrity files are sets. Entry-point arrays keep their order.
    /// </summary>
    public static ArrayOrderLocator OrderOf { get; } = new SchemaOrder(SchemaCatalogue.FromEmbedded(1)).ForSchema(SchemaIds.Manifest);

    /// <summary>Builds the content JSON of a manifest. Optional members that are absent stay omitted (never null).</summary>
    public static ContentJsonObject ToNode(PackageManifest manifest)
    {
        var engine = new List<KeyValuePair<string, ContentJsonValue>>
        {
            new("min_version", new ContentJsonString(manifest.Engine.MinVersion.ToString())),
        };
        if (manifest.Engine.MaxVersionExclusive is { } max)
        {
            engine.Add(new("max_version_exclusive", new ContentJsonString(max.ToString())));
        }

        var members = new List<KeyValuePair<string, ContentJsonValue>>
        {
            new("package_id", new ContentJsonString(manifest.PackageId.Value)),
            new("package_type", new ContentJsonString(PackageTypeNames.ToContentName(manifest.PackageType))),
            new("revision", Int(manifest.Revision)),
            new("backward_compatible_since", Int(manifest.BackwardCompatibleSince)),
            new("schema_version", Int(manifest.SchemaVersion)),
            new("engine", new ContentJsonObject(engine)),
            new("required_capabilities", new ContentJsonArray(manifest.RequiredCapabilities.Select(c => (ContentJsonValue)new ContentJsonObject(
            [
                new("id", new ContentJsonString(c.Id)),
                new("version", Int(c.Version)),
            ])))),
            new("dependencies", new ContentJsonArray(manifest.Dependencies.Select(d => (ContentJsonValue)DependencyNode(d)))),
            new("entry_points", new ContentJsonObject(
            [
                new("definitions", new ContentJsonArray(manifest.EntryPoints.Definitions.Select(p => (ContentJsonValue)new ContentJsonString(p)))),
                new("resources", new ContentJsonArray(manifest.EntryPoints.Resources.Select(p => (ContentJsonValue)new ContentJsonString(p)))),
            ])),
            new("integrity", new ContentJsonObject(
            [
                new("algorithm", new ContentJsonString(PackageIntegrity.Algorithm)),
                new("files", new ContentJsonArray(manifest.Integrity.Files.Select(f => (ContentJsonValue)new ContentJsonObject(
                [
                    new("bytes", ContentJsonNumber.FromInt64(f.Bytes)),
                    new("path", new ContentJsonString(f.Path)),
                    new("sha256", new ContentJsonString(f.Sha256)),
                ])))),
                new("package_digest", new ContentJsonString(manifest.Integrity.PackageDigest)),
            ])),
        };

        if (manifest.PublicMetadata is { } metadata)
        {
            var publicMembers = new List<KeyValuePair<string, ContentJsonValue>>();
            if (metadata.Title is not null)
            {
                publicMembers.Add(new("title", new ContentJsonString(metadata.Title)));
            }

            if (metadata.Description is not null)
            {
                publicMembers.Add(new("description", new ContentJsonString(metadata.Description)));
            }

            members.Add(new("public_metadata", new ContentJsonObject(publicMembers)));
        }

        return new ContentJsonObject(members);
    }

    /// <summary>The canonical bytes of a manifest (contracts section 5.2).</summary>
    public static byte[] ToCanonicalBytes(PackageManifest manifest) => CanonicalJsonPrinter.Print(ToNode(manifest), OrderOf);

    /// <summary>
    /// The package digest (contracts 4.5): SHA-256 of the canonical manifest with the member <c>integrity.package_digest</c> removed.
    /// Because the manifest lists every file hash, the digest covers the whole package.
    /// </summary>
    public static string ComputeDigest(ContentJsonObject manifest)
    {
        var integrity = manifest.GetObject("integrity")
            ?? throw new ArgumentException("The manifest has no integrity object.", nameof(manifest));
        var withoutDigest = new ContentJsonObject(manifest.Members.Select(m => m.Key == "integrity"
            ? new KeyValuePair<string, ContentJsonValue>("integrity", new ContentJsonObject(integrity.Members.Where(i => i.Key != "package_digest")))
            : m));
        return Sha256Hex.Of(CanonicalJsonPrinter.Print(withoutDigest, OrderOf));
    }

    public static string ComputeDigest(PackageManifest manifest) => ComputeDigest(ToNode(manifest));

    /// <summary>Returns the manifest with its <c>package_digest</c> set to the computed value (used by the packaging tool and by tests).</summary>
    public static PackageManifest WithComputedDigest(PackageManifest manifest) =>
        manifest with { Integrity = manifest.Integrity with { PackageDigest = ComputeDigest(manifest) } };

    private static ContentJsonObject DependencyNode(PackageDependency dependency)
    {
        var members = new List<KeyValuePair<string, ContentJsonValue>>
        {
            new("package", new ContentJsonString(dependency.Package.Value)),
            new("min_revision", Int(dependency.MinRevision)),
        };
        if (dependency.MaxRevision is { } max)
        {
            members.Add(new("max_revision", Int(max)));
        }

        if (dependency.Optional)
        {
            members.Add(new("optional", new ContentJsonBoolean(true)));
        }

        return new ContentJsonObject(members);
    }

    private static ContentJsonNumber Int(long value) => ContentJsonNumber.FromInt64(value);
}
