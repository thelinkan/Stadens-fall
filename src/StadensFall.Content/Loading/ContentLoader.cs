using System.Text;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;

namespace StadensFall.Content.Loading;

/// <summary>
/// Loads one package through an <see cref="IPackageSource"/> (content contracts sections 1, 2, 4 and 5; requirements R17.1 to R17.3, R17.6, R17.7, R21.7).
/// The loader runs the file/package, schema and manifest-level dependency checks of section 2.4 and returns typed data. Reference, historical and
/// scenario validation belong to the validator of task 2.9, and dependency resolution across packages to <see cref="DependencyResolver"/>.
/// It never evaluates content: definitions are data, with no scripting host, no file access outside the package and no process execution (R21.1, R21.2).
/// </summary>
public sealed class ContentLoader
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly EngineProfile _engine;
    private readonly ISchemaValidator _schemas;
    private readonly ValidationProfile _profile;
    private readonly ContentJsonLimits _limits;
    private readonly SchemaOrder _order;
    private readonly SchemaNumbers _numbers;

    /// <param name="time">
    /// The civil-time rules (Owner decision 2026-12-30, contracts 7.4). Mandatory: the format check <c>SFC-FILE-007</c> always expects exact times in their canonical
    /// spelling, so there is no weaker loading mode.
    /// </param>
    /// <param name="catalogue">
    /// The schemas whose <c>x-sf-array</c> and <c>x-sf-type</c> annotations drive the canonical order and the integer and decimal token checks.
    /// Default: the embedded schemas of content schema version 1, the same documents that <paramref name="schemas"/> validates against.
    /// </param>
    /// <exception cref="ArgumentNullException">An argument that is required is null.</exception>
    public ContentLoader(
        EngineProfile engine,
        ISchemaValidator schemas,
        ICivilTimeRules time,
        ContentJsonLimits? limits = null,
        ValidationProfile profile = ValidationProfile.Development,
        SchemaCatalogue? catalogue = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(schemas);
        ArgumentNullException.ThrowIfNull(time);
        _engine = engine;
        _schemas = schemas;
        _profile = profile;
        _limits = limits ?? ContentJsonLimits.Default;
        _order = new SchemaOrder(catalogue ?? SchemaCatalogue.FromEmbedded(1));
        _numbers = new SchemaNumbers(_order);
        _times = new ExactTimeCanonicaliser(_order, time);
    }

    // The format check (SFC-FILE-007) expects exact times in their canonical spelling (contracts 5.2 rule 7).
    private readonly ExactTimeCanonicaliser _times;

    public PackageLoadResult Load(IPackageSource source)
    {
        var diagnostics = new DiagnosticCollector();
        var run = new Run(this, source, diagnostics);
        var package = run.Execute();
        var sorted = diagnostics.ToSortedList();
        return new PackageLoadResult(sorted.Any(d => d.Severity == DiagnosticSeverity.Error) ? null : package, sorted, new Dictionary<string, int>(diagnostics.Dropped));
    }

    private sealed class Run(ContentLoader loader, IPackageSource source, DiagnosticCollector diagnostics)
    {
        private readonly ContentJsonLimits _limits = loader._limits;
        private string? _packageId;
        private int? _revision;

        // The bytes of every .json and .txt file whose SHA-256 matched the manifest (see CheckIntegrity). Interpretation uses these and never reads the source again.
        private readonly Dictionary<string, byte[]> _verifiedBytes = new(StringComparer.Ordinal);

        private DiagnosticLocation Where(string? file = null, string? pointer = null, string? entityId = null) =>
            new(_packageId, _revision, file, pointer, entityId);

        private void Report(string code, string message, string? file = null, string? pointer = null, IReadOnlyList<RelatedLocation>? related = null, string? hint = null) =>
            diagnostics.Add(Diagnostic.Create(code, message, Where(file, pointer), related, hint));

        public LoadedPackage? Execute()
        {
            var entries = source.ListFiles();
            if (entries.Count > _limits.MaxFilesPerPackage)
            {
                Report(DiagnosticCodes.FileLimitExceeded, $"The package has {entries.Count} files, more than the limit MaxFilesPerPackage = {_limits.MaxFilesPerPackage}.");
                return null;
            }

            var files = CheckFileList(entries);
            if (!files.ContainsKey(PackageDiscovery.ManifestFileName))
            {
                Report(DiagnosticCodes.FileMissingManifestOrNestedRoot, $"The package has no {PackageDiscovery.ManifestFileName} at its root.");
                return null;
            }

            var manifestRoot = ReadManifest(files[PackageDiscovery.ManifestFileName], out var manifestBytes);
            if (manifestRoot is null)
            {
                return null;
            }

            var (manifest, manifestDiagnostics) = ManifestReader.Read(manifestRoot, Where(PackageDiscovery.ManifestFileName));
            diagnostics.AddRange(manifestDiagnostics);
            if (manifest is null)
            {
                return null;
            }

            _packageId = manifest.PackageId.Value;
            _revision = manifest.Revision;

            CheckFormat(PackageDiscovery.ManifestFileName, manifestBytes!, loader._order.ForSchema(SchemaIds.Manifest), manifestRoot);
            CheckCompatibility(manifest);
            var entryPoints = CheckEntryPoints(manifest, files);
            var hashes = CheckIntegrity(manifest, manifestRoot, files);
            var documents = LoadDefinitions(files, entryPoints.DefinitionFiles, hashes);
            var resources = LoadResources(files, entryPoints.ResourceFiles, hashes);
            CheckDefinitionRules(manifest, documents);
            return new LoadedPackage(manifest, documents, resources, source);
        }

        // ---- file list (contracts section 1 rules 1, 4 and 7) -------------------------------------------------

        private Dictionary<string, PackageFileEntry> CheckFileList(IReadOnlyList<PackageFileEntry> entries)
        {
            var accepted = new Dictionary<string, PackageFileEntry>(StringComparer.Ordinal);
            var foldedFiles = new Dictionary<string, string>(StringComparer.Ordinal);
            var foldedDirectories = new Dictionary<string, string>(StringComparer.Ordinal);

            // Sorted, so that which of two colliding paths is reported first never depends on the listing order of the source.
            foreach (var entry in entries.OrderBy(e => e.Path, StringComparer.Ordinal))
            {
                if (entry.IsLink)
                {
                    Report(DiagnosticCodes.FileLink, $"'{entry.Path}' is a symbolic link or reparse point. Links are never followed.", entry.Path);
                    continue;
                }

                var problem = PackagePath.Validate(entry.Path, _limits)
                    ?? (PackagePath.HasAllowedExtension(entry.Path) ? null : $"the extension '{PackagePath.ExtensionOf(entry.Path)}' is not allowed (allowed: {string.Join(", ", PackagePath.AllowedExtensions)})");
                if (problem is not null)
                {
                    Report(DiagnosticCodes.FileUnsafePath, $"Path '{entry.Path}' is not allowed: {problem}.", entry.Path);
                    continue;
                }

                var collision = FindCollision(entry.Path, foldedFiles, foldedDirectories);
                if (collision is not null)
                {
                    Report(
                        DiagnosticCodes.FileUnsafePath,
                        $"Paths '{collision.Other}' and '{entry.Path}' collide: {collision.Reason}. A package must behave identically on Windows and Linux.",
                        entry.Path,
                        related: [new RelatedLocation("conflicts_with", Where(collision.Other))]);
                    continue;
                }

                foldedFiles[PackagePath.CaseFold(entry.Path)] = entry.Path;
                foreach (var directory in PackagePath.DirectoriesOf(entry.Path))
                {
                    foldedDirectories.TryAdd(PackagePath.CaseFold(directory), directory);
                }

                accepted[entry.Path] = entry;
            }

            return accepted;
        }

        private sealed record PathCollision(string Other, string Reason);

        // Two paths collide when a case-insensitive file system could not hold both (contracts rule 7): two files, a file and a directory
        // (at any depth), or two directories whose names differ only by case. NFC and NFD spellings of one name cannot both reach this point,
        // because a path that is not NFC is rejected by PackagePath.Validate.
        private static PathCollision? FindCollision(string path, Dictionary<string, string> foldedFiles, Dictionary<string, string> foldedDirectories)
        {
            var fold = PackagePath.CaseFold(path);
            if (foldedFiles.TryGetValue(fold, out var sameFile))
            {
                return new PathCollision(sameFile, "they differ only by case");
            }

            if (foldedDirectories.TryGetValue(fold, out var directory))
            {
                return new PathCollision(directory, "a file and a directory have the same name, ignoring case");
            }

            foreach (var parent in PackagePath.DirectoriesOf(path))
            {
                var parentFold = PackagePath.CaseFold(parent);
                if (foldedFiles.TryGetValue(parentFold, out var file))
                {
                    return new PathCollision(file, $"'{parent}' is a directory here and a file there, ignoring case");
                }

                if (foldedDirectories.TryGetValue(parentFold, out var other) && !string.Equals(other, parent, StringComparison.Ordinal))
                {
                    return new PathCollision(other, $"the directories '{other}' and '{parent}' differ only by case");
                }
            }

            return null;
        }
        // ---- manifest ------------------------------------------------------------------------------------------

        private ContentJsonObject? ReadManifest(PackageFileEntry entry, out byte[]? bytes)
        {
            bytes = ReadBounded(entry, _limits.MaxDocumentBytes);
            if (bytes is null)
            {
                return null;
            }

            var read = ContentJsonReader.Read(bytes, _limits, Where(entry.Path));
            if (read.Error is not null)
            {
                diagnostics.Add(read.Error);
                return null;
            }

            if (read.Root is not ContentJsonObject root)
            {
                Report(DiagnosticCodes.SchemaViolation, "The manifest must be a JSON object.", entry.Path, "");
                return null;
            }

            if (root.Get("schema_version") is ContentJsonNumber { IsIntegerToken: true } version && !IsSupportedSchemaVersion(loader._engine.SupportedSchemaVersions, version.AsInt64()))
            {
                Report(
                    DiagnosticCodes.SchemaUnsupportedVersion,
                    $"schema_version {version.Token} is not supported. Supported: {string.Join(", ", loader._engine.SupportedSchemaVersions.Order())}. There is no 'greater or equal' rule and the loader never migrates content.",
                    entry.Path,
                    "/schema_version");
                return null;
            }

            return SchemaChecked(bytes, SchemaIds.Manifest, entry.Path) ? root : null;
        }

        // Compared as a 64-bit number: a schema_version outside the int range is simply not supported (SFC-SCHEMA-002) and must never throw before schema validation.
        private static bool IsSupportedSchemaVersion(IReadOnlySet<int> supported, long version) =>
            version is >= int.MinValue and <= int.MaxValue && supported.Contains((int)version);

        private bool SchemaChecked(byte[] bytes, string schemaId, string file)
        {
            var outcome = loader._schemas.Validate(schemaId, bytes);
            diagnostics.AddRange(SchemaDiagnostics.From(outcome, Where(file)));
            return outcome.IsValid;
        }
        // ---- engine and capability compatibility (contracts 2.4, 4.4) ------------------------------------------

        private void CheckCompatibility(PackageManifest manifest)
        {
            if (!manifest.Engine.Accepts(loader._engine.Version))
            {
                var range = manifest.Engine.MaxVersionExclusive is { } max ? $"[{manifest.Engine.MinVersion}, {max})" : $"[{manifest.Engine.MinVersion}, ...)";
                Report(DiagnosticCodes.DepEngineVersion, $"The package needs an engine in {range}, and this engine is {loader._engine.Version}.", PackageDiscovery.ManifestFileName, "/engine");
            }

            for (var i = 0; i < manifest.RequiredCapabilities.Count; i++)
            {
                var capability = manifest.RequiredCapabilities[i];
                if (!loader._engine.Capabilities.Supports(capability.Id, capability.Version))
                {
                    var known = loader._engine.Capabilities.VersionsOf(capability.Id);
                    Report(
                        DiagnosticCodes.DepUnsupportedCapability,
                        $"The engine does not support capability '{capability.Id}' at version {capability.Version} (supported versions: {(known.Count == 0 ? "none" : string.Join(", ", known))}). A mechanic is never omitted silently (R17.3).",
                        PackageDiscovery.ManifestFileName,
                        $"/required_capabilities/{IndexOf(manifest, capability)}");
                }
            }
        }

        private static int IndexOf(PackageManifest manifest, CapabilityRequirement capability) =>
            manifest.RequiredCapabilities.ToList().FindIndex(c => c.Id == capability.Id);

        // ---- entry points ----------------------------------------------------------------------------------------

        private sealed record EntryPointFiles(IReadOnlyDictionary<string, string> DefinitionFiles, IReadOnlySet<string> ResourceFiles);

        private EntryPointFiles CheckEntryPoints(PackageManifest manifest, Dictionary<string, PackageFileEntry> files)
        {
            var definitionFiles = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < manifest.EntryPoints.Definitions.Count; i++)
            {
                var entry = manifest.EntryPoints.Definitions[i];
                var pointer = $"/entry_points/definitions/{i}";
                var problem = PackagePath.Validate(entry, _limits, allowTrailingSlash: true);
                if (problem is not null)
                {
                    Report(DiagnosticCodes.FileUnsafePath, $"Entry point '{entry}' is not allowed: {problem}.", PackageDiscovery.ManifestFileName, pointer);
                    continue;
                }

                IEnumerable<string> matches = entry.EndsWith('/')
                    ? files.Keys.Where(f => f.StartsWith(entry, StringComparison.Ordinal) && PackagePath.ExtensionOf(f) == ".json")
                    : files.ContainsKey(entry) ? [entry] : [];
                var found = matches.ToList();
                if (found.Count == 0)
                {
                    Report(DiagnosticCodes.FileMissingOrUnlisted, $"Entry point '{entry}' matches no definition file (*.json).", PackageDiscovery.ManifestFileName, pointer);
                    continue;
                }

                foreach (var file in found.Where(f => f != PackageDiscovery.ManifestFileName))
                {
                    if (PackagePath.ExtensionOf(file) != ".json")
                    {
                        Report(DiagnosticCodes.FileUnsafePath, $"Definition entry point '{file}' is not a .json file.", PackageDiscovery.ManifestFileName, pointer);
                        continue;
                    }

                    definitionFiles.TryAdd(file, entry);
                }
            }

            var resourceFiles = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < manifest.EntryPoints.Resources.Count; i++)
            {
                var entry = manifest.EntryPoints.Resources[i];
                var pointer = $"/entry_points/resources/{i}";
                var problem = PackagePath.Validate(entry, _limits, allowTrailingSlash: true);
                if (problem is not null)
                {
                    Report(DiagnosticCodes.FileUnsafePath, $"Entry point '{entry}' is not allowed: {problem}.", PackageDiscovery.ManifestFileName, pointer);
                    continue;
                }

                var prefix = entry.EndsWith('/') ? entry : entry + "/";
                var found = files.Keys.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).ToList();
                if (found.Count == 0)
                {
                    Report(DiagnosticCodes.FileMissingOrUnlisted, $"Resource entry point '{entry}' matches no file.", PackageDiscovery.ManifestFileName, pointer);
                    continue;
                }

                foreach (var file in found)
                {
                    resourceFiles.Add(file);
                }
            }

            return new EntryPointFiles(definitionFiles, resourceFiles);
        }

        // ---- integrity (contracts 4.5) ---------------------------------------------------------------------------

        private Dictionary<string, string> CheckIntegrity(PackageManifest manifest, ContentJsonObject manifestRoot, Dictionary<string, PackageFileEntry> files)
        {
            var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            var listed = new Dictionary<string, IntegrityFile>(StringComparer.Ordinal);
            for (var i = 0; i < manifest.Integrity.Files.Count; i++)
            {
                var item = manifest.Integrity.Files[i];
                var pointer = $"/integrity/files/{i}";
                var problem = PackagePath.Validate(item.Path, _limits);
                if (problem is not null)
                {
                    Report(DiagnosticCodes.FileUnsafePath, $"Integrity path '{item.Path}' is not allowed: {problem}.", PackageDiscovery.ManifestFileName, pointer + "/path");
                }
                else if (item.Path == PackageDiscovery.ManifestFileName)
                {
                    Report(DiagnosticCodes.FileMissingOrUnlisted, "manifest.json must not be listed in integrity.files (it is covered by package_digest).", PackageDiscovery.ManifestFileName, pointer + "/path");
                }
                else if (!listed.TryAdd(item.Path, item))
                {
                    Report(DiagnosticCodes.FileMissingOrUnlisted, $"'{item.Path}' is listed more than once.", PackageDiscovery.ManifestFileName, pointer + "/path");
                }
            }

            foreach (var (path, entry) in files.Where(f => f.Key != PackageDiscovery.ManifestFileName).OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                if (!listed.TryGetValue(path, out var item))
                {
                    Report(DiagnosticCodes.FileMissingOrUnlisted, $"File '{path}' is in the package but is not listed in integrity.files.", path);
                    continue;
                }

                if (entry.Length != item.Bytes)
                {
                    Report(DiagnosticCodes.FileIntegrityMismatch, $"File '{path}' has {entry.Length} bytes, the manifest says {item.Bytes}.", path);
                    continue;
                }

                var cap = PackagePath.ExtensionOf(path) == ".txt" ? _limits.MaxTextResourceBytes : _limits.MaxDocumentBytes;
                var bytes = ReadBounded(entry, cap);
                if (bytes is null)
                {
                    continue;
                }

                var hash = Sha256Hex.Of(bytes);
                if (!string.Equals(hash, item.Sha256, StringComparison.Ordinal))
                {
                    Report(DiagnosticCodes.FileIntegrityMismatch, $"File '{path}' has SHA-256 {hash}, the manifest says {item.Sha256}.", path);
                    continue;
                }

                hashes[path] = hash;

                // The bytes that were just verified are the only bytes that are interpreted: definitions and text resources are never read a second time, so a source that
                // changes between the check and the use cannot substitute other content (M01 post-gate review, 2026-12-30).
                if (PackagePath.ExtensionOf(path) is ".json" or ".txt")
                {
                    _verifiedBytes[path] = bytes;
                }
            }

            foreach (var path in listed.Keys.Where(p => !files.ContainsKey(p)).Order(StringComparer.Ordinal))
            {
                Report(DiagnosticCodes.FileMissingOrUnlisted, $"File '{path}' is listed in integrity.files but is missing from the package.", path);
            }

            var digest = ManifestWriter.ComputeDigest(manifestRoot);
            if (!string.Equals(digest, manifest.Integrity.PackageDigest, StringComparison.Ordinal))
            {
                Report(DiagnosticCodes.FileIntegrityMismatch, $"package_digest is {manifest.Integrity.PackageDigest}, the canonical manifest hashes to {digest}.", PackageDiscovery.ManifestFileName, "/integrity/package_digest");
            }

            return hashes;
        }

        // ---- definitions (contracts section 1 rule 6) -------------------------------------------------------------

        private List<DefinitionDocument> LoadDefinitions(Dictionary<string, PackageFileEntry> files, IReadOnlyDictionary<string, string> definitionFiles, Dictionary<string, string> verified)
        {
            var documents = new List<DefinitionDocument>();
            foreach (var (path, entryPoint) in definitionFiles.OrderBy(d => d.Key, StringComparer.Ordinal))
            {
                if (!verified.ContainsKey(path))
                {
                    continue; // missing or corrupt: already reported by the integrity check
                }

                if (!_verifiedBytes.TryGetValue(path, out var bytes))
                {
                    continue;
                }

                var read = ContentJsonReader.Read(bytes, _limits, Where(path));
                if (read.Error is not null)
                {
                    diagnostics.Add(read.Error);
                    continue;
                }

                var root = read.Root as ContentJsonObject;
                if (root is null)
                {
                    Report(DiagnosticCodes.SchemaViolation, "A definition file must be a JSON object { \"definitions\": [...] }.", path, "");
                    continue;
                }

                if (!SchemaChecked(bytes, SchemaIds.Definitions, path))
                {
                    continue;
                }

                if (!KindSchemasChecked(root, path))
                {
                    continue;
                }

                var numberFindings = loader._numbers.CheckDefinitionFile(root, SchemaIds.Definitions, Where(path));
                if (numberFindings.Count > 0)
                {
                    diagnostics.AddRange(numberFindings);
                    continue;
                }

                // A file with an invalid exact time is reported by the annotation check of the validator, so it is compared as written here.
                var timeFindings = new List<Diagnostic>();
                var rewritten = loader._times.Rewrite(root, SchemaIds.Definitions, Where(path), timeFindings);
                var expected = timeFindings.Count == 0 ? rewritten : root;

                CheckFormat(path, bytes, loader._order.ForDefinitionFile(SchemaIds.Definitions), expected);
                documents.Add(new DefinitionDocument(path, entryPoint, ReadDefinitions(root, path)));
            }

            return documents;
        }

        // The kind-specific schema of each definition (contracts section 6), when the schema validator holds one. A kind without a schema is
        // described by the envelope only. Violations point into the definition: /definitions/<index>/<member>.
        private bool KindSchemasChecked(ContentJsonObject root, string file)
        {
            var valid = true;
            var items = root.GetArray("definitions")!.Items;
            for (var i = 0; i < items.Count; i++)
            {
                var body = (ContentJsonObject)items[i];
                var schemaId = SchemaIds.ForKind(body.GetString("kind")!);
                if (!loader._schemas.HasSchema(schemaId))
                {
                    continue;
                }

                var outcome = loader._schemas.Validate(schemaId, CanonicalJsonPrinter.Print(body));
                // A missing required reference is SFC-REF-001 (contracts 3.2), reported once: the schema violation for the same member is not repeated.
                var missingReferences = outcome.Violations.Where(v => v.Keyword == "required" && loader._order.IsReferenceMember(schemaId, v.Pointer)).ToList();
                foreach (var missing in missingReferences)
                {
                    var member = missing.Pointer[(missing.Pointer.LastIndexOf('/') + 1)..].Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
                    diagnostics.Add(Diagnostic.Create(
                        DiagnosticCodes.RefMissing,
                        $"The required reference '{member}' of {body.GetString("kind")} '{body.GetString("id")}' is missing.",
                        Where(file, $"/definitions/{i}{missing.Pointer}", body.GetString("id"))));
                }

                var remaining = outcome.Violations.Except(missingReferences).ToList();
                var prefixed = new SchemaValidationOutcome(remaining.Select(v => v with { Pointer = $"/definitions/{i}{v.Pointer}" }).ToList());
                diagnostics.AddRange(SchemaDiagnostics.From(prefixed, Where(file, entityId: body.GetString("id"))));
                valid &= outcome.IsValid;
            }

            return valid;
        }

        private List<LoadedDefinition> ReadDefinitions(ContentJsonObject root, string file)
        {
            var result = new List<LoadedDefinition>();
            var items = root.GetArray("definitions")!.Items;
            for (var i = 0; i < items.Count; i++)
            {
                var body = (ContentJsonObject)items[i];
                var pointer = $"/definitions/{i}";
                var idText = body.GetString("id");
                var parse = AuthoredId.Parse(idText);
                if (!parse.IsSuccess)
                {
                    var generated = parse.Failure.Reason == IdentifierFailureReason.GeneratedIdentity;
                    Report(
                        generated ? DiagnosticCodes.RefGeneratedIdentity : DiagnosticCodes.SchemaInvalidIdentifier,
                        generated ? $"Generated identity '{idText}' is not valid in authored content." : $"Invalid identifier '{idText}': {parse.Failure.Message}",
                        file,
                        pointer + "/id");
                    continue;
                }

                result.Add(new LoadedDefinition(body.GetString("kind")!, parse.Value, file, i, body));
            }

            return result;
        }

        // ---- text resources (contracts rule 7) ---------------------------------------------------------------------

        private List<ResourceFile> LoadResources(Dictionary<string, PackageFileEntry> files, IReadOnlySet<string> resourceFiles, Dictionary<string, string> verified)
        {
            var resources = new List<ResourceFile>();
            foreach (var path in resourceFiles.Order(StringComparer.Ordinal))
            {
                if (!verified.TryGetValue(path, out var hash))
                {
                    continue;
                }

                if (PackagePath.ExtensionOf(path) == ".txt")
                {
                    if (!_verifiedBytes.TryGetValue(path, out var bytes) || !CheckTextResource(path, bytes))
                    {
                        continue;
                    }
                }

                resources.Add(new ResourceFile(path, files[path].Length, hash));
            }

            return resources;
        }

        private bool CheckTextResource(string path, byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                Report(DiagnosticCodes.FileBadEncoding, "A text resource must be UTF-8 without a byte order mark.", path);
                return false;
            }

            string text;
            try
            {
                text = StrictUtf8.GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                Report(DiagnosticCodes.FileBadEncoding, "A text resource must be valid UTF-8.", path);
                return false;
            }

            if (!ContentJsonReader.IsValidUnicode(text) || !text.IsNormalized(NormalizationForm.FormC))
            {
                Report(DiagnosticCodes.FileNotNfc, "A text resource must be valid Unicode in normalisation form NFC.", path);
                return false;
            }

            if (text.Contains('\r', StringComparison.Ordinal))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.FileNotCanonical,
                    FormatSeverity(),
                    "A text resource uses CRLF line endings. Canonical form is LF (accepted on input).",
                    Where(path)));
            }

            return true;
        }

        // ---- package-level definition rules (contracts 2.4) ---------------------------------------------------------

        private void CheckDefinitionRules(PackageManifest manifest, IReadOnlyList<DefinitionDocument> documents)
        {
            var all = documents.SelectMany(d => d.Definitions).ToList();
            foreach (var group in all.GroupBy(d => d.Id.Value, StringComparer.Ordinal).Where(g => g.Count() > 1))
            {
                var ordered = group.OrderBy(d => d.File, StringComparer.Ordinal).ThenBy(d => d.Index).ToList();
                diagnostics.Add(Diagnostic.Create(
                    DiagnosticCodes.RefDuplicateDefinition,
                    $"Identifier '{group.Key}' is defined {ordered.Count} times in this package, with no merge rule.",
                    Where(ordered[0].File, ordered[0].Pointer, group.Key),
                    ordered.Skip(1).Select(d => new RelatedLocation("conflicts_with", Where(d.File, d.Pointer, group.Key))).ToList()));
            }

            if (manifest.PackageType == PackageType.Mystery)
            {
                RequireExactlyOne(all, "mystery", "A mystery package must define exactly one definition of kind 'mystery'.", DiagnosticCodes.SchemaViolation);
            }
            else if (manifest.PackageType == PackageType.Campaign)
            {
                var count = all.Count(d => d.Kind == "campaign_sequence");
                if (count > 1)
                {
                    var second = all.Where(d => d.Kind == "campaign_sequence").OrderBy(d => d.File, StringComparer.Ordinal).ThenBy(d => d.Index).ElementAt(1);
                    Report(DiagnosticCodes.HistInvalidSequence, "A campaign package defines a second campaign_sequence.", second.File, second.Pointer);
                }
                else
                {
                    RequireExactlyOne(all, "campaign_sequence", "A campaign package must define exactly one definition of kind 'campaign_sequence'.", DiagnosticCodes.SchemaViolation);
                }
            }
        }

        private void RequireExactlyOne(List<LoadedDefinition> all, string kind, string message, string code)
        {
            var matching = all.Where(d => d.Kind == kind).OrderBy(d => d.File, StringComparer.Ordinal).ThenBy(d => d.Index).ToList();
            if (matching.Count == 1)
            {
                return;
            }

            Report(
                code,
                $"{message} Found {matching.Count}.",
                matching.Count > 1 ? matching[1].File : PackageDiscovery.ManifestFileName,
                matching.Count > 1 ? matching[1].Pointer : "/entry_points/definitions",
                matching.Skip(2).Select(d => new RelatedLocation("also_defined_at", Where(d.File, d.Pointer, d.Id.Value))).ToList());
        }

        // ---- helpers ----------------------------------------------------------------------------------------------

        private DiagnosticSeverity FormatSeverity() => loader._profile == ValidationProfile.Release ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning;

        private void CheckFormat(string file, byte[] bytes, ArrayOrderLocator order, ContentJsonValue root)
        {
            byte[] canonical;
            try
            {
                canonical = CanonicalJsonPrinter.Print(root, order);
            }
            catch (InvalidOperationException exception)
            {
                // A set array whose elements lack the sort member: the schema of the kind does not hold for this file.
                Report(DiagnosticCodes.SchemaViolation, $"The canonical order of an array cannot be determined: {exception.Message}", file);
                return;
            }

            if (!canonical.AsSpan().SequenceEqual(bytes))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.FileNotCanonical,
                    FormatSeverity(),
                    $"'{file}' is valid but not byte-identical to its canonical print (contracts 5.3).",
                    Where(file),
                    hint: "Rewrite the file with the canonical printer."));
            }
        }

        private byte[]? ReadBounded(PackageFileEntry entry, long maxBytes)
        {
            try
            {
                return source.ReadFile(entry.Path, maxBytes);
            }
            catch (PackageFileTooLargeException exception)
            {
                Report(DiagnosticCodes.FileLimitExceeded, $"File '{entry.Path}' has {exception.Length} bytes, more than the limit of {exception.MaxBytes} bytes.", entry.Path);
                return null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                Report(DiagnosticCodes.FileMissingOrUnlisted, $"File '{entry.Path}' could not be read: {exception.Message}", entry.Path);
                return null;
            }
        }
    }
}
