using System.Text;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Manifest;
using StadensFall.Content.Schema;
using StadensFall.Core.Time;

namespace StadensFall.Content.Packaging;

/// <summary>The outcome of <see cref="PackageCanonicaliser.Canonicalise"/>: the bytes every file of the package should have, and what differs from the source.</summary>
/// <param name="Files">Package-relative path to canonical bytes, including <c>manifest.json</c>. Empty when <see cref="Succeeded"/> is false.</param>
/// <param name="ChangedPaths">Paths whose canonical bytes differ from the source (a file that is missing from the source and would be created counts too), sorted ordinally.</param>
public sealed record CanonicalisationResult(
    IReadOnlyDictionary<string, byte[]> Files,
    IReadOnlyList<string> ChangedPaths,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool Succeeded => Diagnostics.All(d => d.Severity != DiagnosticSeverity.Error);
}

/// <summary>
/// The packaging and formatting step of the authoring tool (contracts 4.5, 5.2, 5.3), as a pure function over an <see cref="IPackageSource"/>
/// (the library itself never writes files). It rewrites definition files to their canonical print (schema-driven array order, canonical numbers),
/// converts CRLF in text resources to LF, and recomputes <c>integrity.files</c> and <c>integrity.package_digest</c> of the manifest, which is also written in
/// canonical form. Schema-identified exact times are printed as Stockholm local time with the offset in force, never <c>Z</c> (<see cref="ExactTimeCanonicaliser"/>,
/// task 2.14). It never changes the meaning of a file: a file that is not valid content (syntax, NFC, limits, an integer field with a fraction,
/// a decimal beyond its scale, an exact time that does not parse or whose offset is wrong) is reported and nothing is produced, and a value is never rounded or corrected silently.
/// Everything else (references, dependencies, history) stays with the validator.
/// </summary>
public sealed class PackageCanonicaliser
{
    private readonly ISchemaValidator _schemas;
    private readonly SchemaOrder _order;
    private readonly SchemaNumbers _numbers;
    private readonly ExactTimeCanonicaliser _times;
    private readonly ContentJsonLimits _limits;

    /// <param name="schemas">Validates the manifest and the definition files before anything is rewritten, so that no unknown member is ever dropped by a rewrite.</param>
    /// <param name="time">The civil-time rules (the pinned Stockholm policy) that give the canonical offset of every exact time (contracts 5.2 rule 7, 7.4).</param>
    public PackageCanonicaliser(ISchemaValidator schemas, ICivilTimeRules time, SchemaCatalogue? catalogue = null, ContentJsonLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(time);
        _schemas = schemas;
        _order = new SchemaOrder(catalogue ?? SchemaCatalogue.FromEmbedded(1));
        _numbers = new SchemaNumbers(_order);
        _times = new ExactTimeCanonicaliser(_order, time);
        _limits = limits ?? ContentJsonLimits.Default;
    }

    public CanonicalisationResult Canonicalise(IPackageSource source)
    {
        var diagnostics = new List<Diagnostic>();
        var entries = source.ListFiles().OrderBy(e => e.Path, StringComparer.Ordinal).ToList();
        foreach (var entry in entries)
        {
            var problem = entry.IsLink
                ? "it is a symbolic link or reparse point"
                : PackagePath.Validate(entry.Path, _limits) ?? (PackagePath.HasAllowedExtension(entry.Path) ? null : "its extension is not allowed");
            if (problem is not null)
            {
                diagnostics.Add(Diagnostic.Create(DiagnosticCodes.FileUnsafePath, $"Path '{entry.Path}' is not allowed: {problem}.", new DiagnosticLocation(File: entry.Path)));
            }
        }

        if (!entries.Any(e => e.Path == PackageDiscovery.ManifestFileName))
        {
            diagnostics.Add(Diagnostic.Create(DiagnosticCodes.FileMissingManifestOrNestedRoot, $"The package has no {PackageDiscovery.ManifestFileName} at its root."));
        }

        if (diagnostics.Count > 0)
        {
            return Failed(diagnostics);
        }

        var manifestLocation = new DiagnosticLocation(File: PackageDiscovery.ManifestFileName);
        if (!TryRead(source, PackageDiscovery.ManifestFileName, manifestLocation, diagnostics, out var manifestRoot) || manifestRoot is not ContentJsonObject manifestObject)
        {
            if (diagnostics.Count == 0)
            {
                diagnostics.Add(Diagnostic.Create(DiagnosticCodes.SchemaViolation, "The manifest must be a JSON object.", manifestLocation));
            }

            return Failed(diagnostics);
        }

        var stubbed = WithIntegrityStub(manifestObject);
        if (stubbed.Get("schema_version") is ContentJsonNumber { IsIntegerToken: true } version && version.AsInt64() != 1)
        {
            diagnostics.Add(Diagnostic.Create(DiagnosticCodes.SchemaUnsupportedVersion, $"schema_version {version.Token} is not supported by this tool (supported: 1).", manifestLocation with { Pointer = "/schema_version" }));
            return Failed(diagnostics);
        }

        var manifestOutcome = _schemas.Validate(SchemaIds.Manifest, CanonicalJsonPrinter.Print(stubbed));
        diagnostics.AddRange(SchemaDiagnostics.From(manifestOutcome, manifestLocation));
        if (!manifestOutcome.IsValid)
        {
            return Failed(diagnostics);
        }

        var (manifest, manifestDiagnostics) = ManifestReader.Read(stubbed, manifestLocation);
        diagnostics.AddRange(manifestDiagnostics);
        if (manifest is null)
        {
            return Failed(diagnostics);
        }

        var definitionFiles = DefinitionFiles(manifest, entries);
        var output = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var entry in entries.Where(e => e.Path != PackageDiscovery.ManifestFileName))
        {
            var location = new DiagnosticLocation(manifest.PackageId.Value, manifest.Revision, entry.Path);
            var bytes = ReadBounded(source, entry.Path, diagnostics, location);
            if (bytes is null)
            {
                continue;
            }

            if (definitionFiles.Contains(entry.Path))
            {
                var canonical = CanonicaliseDefinitionFile(bytes, location, diagnostics);
                if (canonical is not null)
                {
                    output[entry.Path] = canonical;
                }
            }
            else
            {
                output[entry.Path] = PackagePath.ExtensionOf(entry.Path) == ".txt" ? CanonicaliseText(bytes) : bytes;
            }
        }

        if (diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            return Failed(diagnostics);
        }

        var files = output.Select(f => new IntegrityFile(f.Key, f.Value.LongLength, Sha256Hex.Of(f.Value))).ToList();
        var rebuilt = ManifestWriter.WithComputedDigest(manifest with { Integrity = manifest.Integrity with { Files = files } });
        output[PackageDiscovery.ManifestFileName] = ManifestWriter.ToCanonicalBytes(rebuilt);

        var changed = new List<string>();
        foreach (var (path, bytes) in output)
        {
            var existing = entries.Any(e => e.Path == path) ? source.ReadFile(path, long.MaxValue) : null;
            if (existing is null || !existing.AsSpan().SequenceEqual(bytes))
            {
                changed.Add(path);
            }
        }

        return new CanonicalisationResult(output, changed, diagnostics);
    }

    private static CanonicalisationResult Failed(List<Diagnostic> diagnostics) =>
        new(new Dictionary<string, byte[]>(), [], diagnostics);

    // A new package may not have an integrity object yet. The tool computes it, so a stub that only satisfies the typed reader is added.
    private static ContentJsonObject WithIntegrityStub(ContentJsonObject manifest) =>
        manifest.Get("integrity") is not null
            ? manifest
            : new ContentJsonObject(manifest.Members.Append(new KeyValuePair<string, ContentJsonValue>("integrity", new ContentJsonObject(
            [
                new("algorithm", new ContentJsonString(PackageIntegrity.Algorithm)),
                new("files", new ContentJsonArray([])),
                new("package_digest", new ContentJsonString(new string('0', 64))),
            ]))));

    // Same resolution of definition entry points as the loader: a directory entry (trailing '/') matches the .json files below it.
    private static HashSet<string> DefinitionFiles(PackageManifest manifest, IReadOnlyList<PackageFileEntry> entries)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entryPoint in manifest.EntryPoints.Definitions)
        {
            foreach (var entry in entries.Where(e => e.Path != PackageDiscovery.ManifestFileName && PackagePath.ExtensionOf(e.Path) == ".json"))
            {
                if (entryPoint.EndsWith('/') ? entry.Path.StartsWith(entryPoint, StringComparison.Ordinal) : entry.Path == entryPoint)
                {
                    result.Add(entry.Path);
                }
            }
        }

        return result;
    }

    private byte[]? CanonicaliseDefinitionFile(byte[] bytes, DiagnosticLocation location, List<Diagnostic> diagnostics)
    {
        var read = ContentJsonReader.Read(bytes, _limits, location);
        if (read.Error is not null)
        {
            diagnostics.Add(read.Error);
            return null;
        }

        if (read.Root is not ContentJsonObject root)
        {
            diagnostics.Add(Diagnostic.Create(DiagnosticCodes.SchemaViolation, "A definition file must be a JSON object { \"definitions\": [...] }.", location));
            return null;
        }

        var outcome = _schemas.Validate(SchemaIds.Definitions, bytes);
        if (!outcome.IsValid)
        {
            diagnostics.AddRange(SchemaDiagnostics.From(outcome, location));
            return null;
        }

        var numberFindings = _numbers.CheckDefinitionFile(root, SchemaIds.Definitions, location);
        if (numberFindings.Count > 0)
        {
            diagnostics.AddRange(numberFindings);
            return null;
        }

        // Exact times are printed as Stockholm local time with the offset in force. An invalid value is reported, never corrected, and no output is produced.
        var timeFindings = new List<Diagnostic>();
        var normalised = _times.Rewrite(root, SchemaIds.Definitions, location, timeFindings);
        if (timeFindings.Count > 0)
        {
            diagnostics.AddRange(timeFindings);
            return null;
        }

        try
        {
            return CanonicalJsonPrinter.Print(normalised, _order.ForDefinitionFile(SchemaIds.Definitions));
        }
        catch (InvalidOperationException exception)
        {
            diagnostics.Add(Diagnostic.Create(DiagnosticCodes.SchemaViolation, $"The canonical order of an array cannot be determined: {exception.Message}", location));
            return null;
        }
    }

    private static byte[] CanonicaliseText(byte[] bytes)
    {
        // Only CRLF becomes LF (canonical form, contracts rule 7). Encoding, BOM and normalisation problems are reported by the loader, not repaired.
        // Strict decoding: malformed UTF-8 is never replaced by U+FFFD. The bytes stay as they are and the loader reports SFC-FILE-001 (M01 post-gate review, 2026-12-30).
        string text;
        try
        {
            text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return bytes;
        }

        return text.Contains('\r', StringComparison.Ordinal)
            ? new UTF8Encoding(false).GetBytes(text.Replace("\r\n", "\n", StringComparison.Ordinal))
            : bytes;
    }

    private bool TryRead(IPackageSource source, string path, DiagnosticLocation location, List<Diagnostic> diagnostics, out ContentJsonValue? root)
    {
        root = null;
        var bytes = ReadBounded(source, path, diagnostics, location);
        if (bytes is null)
        {
            return false;
        }

        var read = ContentJsonReader.Read(bytes, _limits, location);
        if (read.Error is not null)
        {
            diagnostics.Add(read.Error);
            return false;
        }

        root = read.Root;
        return true;
    }

    private byte[]? ReadBounded(IPackageSource source, string path, List<Diagnostic> diagnostics, DiagnosticLocation location)
    {
        var cap = PackagePath.ExtensionOf(path) == ".txt" ? _limits.MaxTextResourceBytes : _limits.MaxDocumentBytes;
        try
        {
            return source.ReadFile(path, cap);
        }
        catch (PackageFileTooLargeException exception)
        {
            diagnostics.Add(Diagnostic.Create(DiagnosticCodes.FileLimitExceeded, $"File '{path}' has {exception.Length} bytes, more than the limit of {exception.MaxBytes} bytes.", location));
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            diagnostics.Add(Diagnostic.Create(DiagnosticCodes.FileMissingOrUnlisted, $"File '{path}' could not be read: {exception.Message}", location));
            return null;
        }
    }
}
