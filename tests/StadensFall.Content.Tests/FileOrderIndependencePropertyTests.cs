using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CsCheck;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Resolution;
using StadensFall.Content.Schema;
using StadensFall.Content.Validation;
using StadensFall.Core.Identity;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// Feature: stadens-fall, Property 5: Content resolution is independent of file order (task 2.12, content contracts 1 rules 1 to 3 and 6, 3.6, 4.3, 9.3; R17.5, R17.7).
/// <para>
/// A generated content directory is a set of real packages: the scenario fixtures (catalogue, town and mystery package, with the generated people, entries and
/// overlays of Property 3), up to four generated extension and catalogue packages (dependencies, optional dependencies, a resource file, several kinds, competing
/// definitions of one identifier) and, in two of three samples, injected defects (a duplicate identifier in one package, a missing dependency, a dependency cycle,
/// an unknown kind, a broken reference, a second mystery, a duplicate identifier across packages without a merge rule, an unsupported capability). Every sample is
/// rewritten into other layouts and then loaded, resolved, merged and validated by the real <see cref="ContentLoader"/>, <see cref="PackageDiscovery"/>,
/// <see cref="DependencyResolver"/>, <see cref="DefinitionMerger"/> and <see cref="ContentValidator"/>. The base layout is the canonical form of the sample.
/// </para>
/// <list type="number">
/// <item><b>Listing and install order, exact.</b> A source that lists its files in a random order (a new order on every call), and the loaded packages, manifests and roots
/// handed to the resolver and the merger in a random order, give the same result. The comparison is exact: every diagnostic with every member, in the same order (contracts
/// 9.3), the chosen packages and their order, the resolved definitions with bodies and the file and pointer of every contribution, the contested identifiers, and the loaded packages.</item>
/// <item><b>Package directories, exact.</b> The package roots are renamed and so discovered in another order (contracts 1 rule 1: directory names carry no meaning). The
/// package-relative files are unchanged, so the comparison is exact again.</item>
/// <item><b>Layout, normalised.</b> Definitions are moved between files, files are split and merged, files and sub-directories are renamed, definitions are reordered inside
/// files (so also untidy files with shuffled members and unsorted definitions), resource files are renamed, and the package directories are renamed, all inside the
/// entry point that held the definition (a definition of <c>protected/</c> stays below <c>protected/</c>, because contracts 3.8 gives that location a meaning). Integrity
/// data is recomputed. The result is compared through a normalised projection, see <see cref="Normaliser"/>.</item>
/// </list>
/// <para>
/// <b>Normalised projection.</b> The only members that may legitimately change when a definition moves are the file of a location (a definition file becomes
/// <c>&lt;definition file&gt;</c>, a resource <c>&lt;resource&gt;</c>, <c>manifest.json</c> stays), the index at the start of a JSON pointer into a definition file
/// (<c>/definitions/3/x</c> becomes <c>/definitions/*/x</c>, the rest of the pointer is compared), every path of the layout that occurs in a message or hint, the order of
/// the diagnostics (which contracts 9.3 derives from file and pointer), the order of the related locations of one diagnostic, the file and index of a loaded definition,
/// the resource paths and the manifest digest (it covers the file list). Everything else is compared exactly: code, severity, layer, message, package, revision, entity, the
/// rest of the pointer, the chosen revisions and their order, every resolved body and the packages that contributed to it in application order, the contested identifiers.
/// A diagnostic list of every variant is also checked to be sorted by (package, revision, file, pointer, code), and none is capped. In the untidy variant the format warning
/// <c>SFC-FILE-007</c> (one per file that is not canonical) is removed from both sides, because the number of files that are not canonical changes with the layout.
/// </para>
/// <para>
/// Competing definitions (R17.5): the second property generates two packages that define one identifier with and without a declared dependency (direct and through a
/// third package), with and without a typed merge rule, and with different kinds. The oracle is stated independently of the code: a merge happens exactly when a rule
/// for the kind exists, the kinds agree and the later package depends on the earlier one, and then in dependency order whatever the file, directory and package-id order;
/// otherwise the identifier is contested (<c>SFC-REF-004</c>) and none of the definitions wins. The third property permutes the installed manifests and the roots
/// given to <see cref="DependencyResolver"/> (revisions, ranges, compatibility declarations, optional dependencies, cycles, missing and conflicting dependencies, digest conflicts).
/// </para>
/// </summary>
public sealed class FileOrderIndependencePropertyTests
{
    private const string Manifest = "manifest.json";

    // ==== tools that hold state per thread (CsCheck runs iterations in parallel) ================================================================================

    /// <summary>A typed merge rule that appends the <c>chain</c> of the extension: the result shows the order in which the contributions were applied.</summary>
    private sealed class ChainRule(string kind) : IDefinitionMergeRule
    {
        public string Kind { get; } = kind;

        public MergeOutcome Merge(string id, ContentJsonObject current, LoadedDefinition extension) =>
            MergeOutcome.Ok(new ContentJsonObject(
                current.Members.Where(m => m.Key != "chain").Append(new KeyValuePair<string, ContentJsonValue>("chain", new ContentJsonString(current.GetString("chain") + ">" + extension.Body.GetString("chain"))))));
    }

    private sealed class Tools
    {
        private readonly ContentValidator _plain;
        private readonly ContentValidator _ruled;

        public SchemaCatalogue Catalogue { get; } = SchemaCatalogue.FromEmbedded(1);

        public ArrayOrderLocator Locator { get; }

        public ContentLoader Loader { get; }

        public MergeRuleRegistry NoRules { get; } = new();

        public MergeRuleRegistry Rules { get; } = new MergeRuleRegistry().Register(new ChainRule("building"));

        public Tools()
        {
            Locator = new SchemaOrder(Catalogue).ForDefinitionFile(SchemaIds.Definitions);
            var engine = TestSupport.Engine(c => c.Register(FixtureValidation.InterviewCapability, 1));
            var schemas = new CorvusSchemaValidator(Catalogue);
            Loader = new ContentLoader(engine, schemas, NodaTimeCivilTimeRules.Instance, profile: ValidationProfile.Development, catalogue: Catalogue);
            _plain = new ContentValidator(engine, schemas, NodaTimeCivilTimeRules.Instance, ValidationProfile.Development, Catalogue, NoRules, behaviours: FixtureValidation.Behaviours());
            _ruled = new ContentValidator(engine, schemas, NodaTimeCivilTimeRules.Instance, ValidationProfile.Development, Catalogue, Rules, behaviours: FixtureValidation.Behaviours());
        }

        public ContentValidator Validator(bool rule) => rule ? _ruled : _plain;

        public MergeRuleRegistry RulesFor(bool rule) => rule ? Rules : NoRules;
    }

    private static readonly ThreadLocal<Tools> Shared = new(() => new Tools());

    private static Tools Tool => Shared.Value!;

    // ==== helpers ================================================================================================================================================

    private static void Shuffle<T>(IList<T> items, Random random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

    /// <summary>A source whose listing comes in a new random order on every call. The interface asks sources for a sorted list; the loader and discovery must not rely on it (contracts 1 rule 3).</summary>
    private sealed class ShuffledSource(IPackageSource inner, int seed) : IPackageSource
    {
        private readonly Random _random = new(seed);

        public IReadOnlyList<PackageFileEntry> ListFiles()
        {
            var list = inner.ListFiles().ToList();
            Shuffle(list, _random);
            return list;
        }

        public byte[] ReadFile(string path, long maxBytes) => inner.ReadFile(path, maxBytes);
    }

    // ==== normalised projection ==================================================================================================================================

    /// <summary>
    /// Projects diagnostics and locations to text. <c>Exact</c> keeps every member. <c>Moved</c> replaces what a layout change may legitimately change (see the class
    /// documentation): the file of a location, the index of a definition in a pointer, the file paths of the layout inside messages, the order of related locations.
    /// </summary>
    private sealed class Normaliser(bool moved, IEnumerable<string> layoutFiles)
    {
        private static readonly Regex DefinitionIndex = new("/definitions/[0-9]+", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private readonly string[] _files = [.. layoutFiles.Where(f => f != Manifest).OrderByDescending(f => f.Length).ThenBy(f => f, StringComparer.Ordinal)];

        public bool Moved { get; } = moved;

        public string File(string? file) =>
            file is null ? "-" : !Moved || file == Manifest ? file : file.EndsWith(".json", StringComparison.Ordinal) ? "<definition file>" : "<resource>";

        public string Pointer(string? pointer) => pointer is null ? "-" : !Moved ? pointer : DefinitionIndex.Replace(pointer, "/definitions/*");

        public string Text(string? text)
        {
            if (text is null)
            {
                return "-";
            }

            if (!Moved)
            {
                return text;
            }

            foreach (var file in _files)
            {
                text = text.Replace(file, "<file>", StringComparison.Ordinal);
            }

            return DefinitionIndex.Replace(text, "/definitions/*");
        }

        public string Location(DiagnosticLocation l) => $"{l.PackageId ?? "-"}@{l.Revision?.ToString(CultureInfo.InvariantCulture) ?? "-"}:{File(l.File)}:{Pointer(l.Pointer)}:{l.EntityId ?? "-"}";

        public string Source(DefinitionSource s) => Moved ? $"{s.PackageId}@{s.Revision}" : $"{s.PackageId}@{s.Revision}:{s.File}:{s.Pointer}";

        public string Show(Diagnostic d)
        {
            var related = d.Related.Select(r => r.Role + "=" + Location(r.Location)).ToList();
            if (Moved)
            {
                related.Sort(StringComparer.Ordinal);
            }

            return $"{d.Code}|{d.Severity}|{d.Layer}|{Text(d.Message)}|{Location(d.Subject)}|{Text(d.Hint)}|[{string.Join(";", related)}]";
        }

        public string[] ShowAll(IEnumerable<Diagnostic> diagnostics)
        {
            var lines = diagnostics.Select(Show).ToList();
            if (Moved)
            {
                lines.Sort(StringComparer.Ordinal);
            }

            return [.. lines];
        }

        public string Package(LoadedPackage p)
        {
            var definitions = p.Definitions.Select(d => $"{d.Kind}:{d.Id.Value}:{CanonicalJsonPrinter.PrintToString(d.Body)}" + (Moved ? string.Empty : $":{d.File}#{d.Index}"));
            var resources = Moved ? p.Resources.Count.ToString(CultureInfo.InvariantCulture) : string.Join(",", p.Resources.Select(r => $"{r.Path}:{r.Sha256}"));
            var digest = Moved ? "-" : p.Manifest.Integrity.PackageDigest;
            return $"{p.Manifest.PackageId.Value}@{p.Manifest.Revision}|{digest}|defs[{string.Join(";", definitions)}]|res[{resources}]";
        }
    }

    private sealed record Snapshot(string[] Diagnostics, string[] Packages, string[] Resolved, int Errors, int Merged, int Contested, IReadOnlySet<string> Codes)
    {
        public string[] DiagnosticsWithout(string? code) => code is null ? Diagnostics : [.. Diagnostics.Where(d => !d.StartsWith(code + "|", StringComparison.Ordinal))];
    }

    private static void AssertSorted(IReadOnlyList<Diagnostic> diagnostics)
    {
        for (var i = 1; i < diagnostics.Count; i++)
        {
            var a = diagnostics[i - 1];
            var b = diagnostics[i];
            var order = string.CompareOrdinal(a.Subject.PackageId ?? string.Empty, b.Subject.PackageId ?? string.Empty);
            order = order != 0 ? order : (a.Subject.Revision ?? 0).CompareTo(b.Subject.Revision ?? 0);
            order = order != 0 ? order : string.CompareOrdinal(a.Subject.File ?? string.Empty, b.Subject.File ?? string.Empty);
            order = order != 0 ? order : string.CompareOrdinal(a.Subject.Pointer ?? string.Empty, b.Subject.Pointer ?? string.Empty);
            order = order != 0 ? order : string.CompareOrdinal(a.Code, b.Code);
            Assert.True(order <= 0, $"Diagnostics are not sorted by (package, revision, file, pointer, code) at {i}: {a} / {b}");
        }
    }

    private static void Same(string what, string[] expected, string[] actual)
    {
        Assert.True(
            expected.SequenceEqual(actual, StringComparer.Ordinal),
            $"{what}\n--- expected\n{string.Join("\n", expected)}\n--- actual\n{string.Join("\n", actual)}");
    }

    private sealed record ResolvedView(string[] Lines, ResolvedContentSet Content, DependencyResolution Resolution, int Merged);

    /// <summary>The steps of the validator, written out: discovery, loading, dependency resolution of the installed set, dependency-ordered merge. Optionally with the inputs of the resolver and merger in a random order.</summary>
    private static ResolvedView ResolveView(Tools tools, IPackageSource root, bool rule, Normaliser n, Random? shuffle)
    {
        var (packages, _) = PackageDiscovery.Discover(root);
        var loaded = packages.Select(p => tools.Loader.Load(p.Source).Package).OfType<LoadedPackage>()
            .OrderBy(p => p.Manifest.PackageId.Value, StringComparer.Ordinal).ThenBy(p => p.Manifest.Revision).ToList();
        var roots = loaded.Select(p => p.Manifest.PackageId).DistinctBy(id => id.Value).ToList();
        var manifests = loaded.Select(p => p.Manifest).ToList();
        if (shuffle is not null)
        {
            Shuffle(loaded, shuffle);
            Shuffle(manifests, shuffle);
            Shuffle(roots, shuffle);
        }

        var resolution = DependencyResolver.Resolve(manifests, roots);
        var chosen = loaded.Where(p => resolution.Packages.Any(m => m.PackageId == p.Manifest.PackageId && m.Revision == p.Manifest.Revision)).ToList();
        var content = DefinitionMerger.Merge(resolution, chosen, tools.RulesFor(rule));

        var lines = new List<string> { "order|" + string.Join(",", resolution.Packages.Select(m => $"{m.PackageId.Value}@{m.Revision}")) };
        lines.AddRange(n.ShowAll(resolution.Diagnostics).Select(l => "resolution|" + l));
        var ids = resolution.Packages.Select(m => m.PackageId).ToList();
        lines.AddRange(ids.SelectMany(a => ids.Where(b => resolution.DependsOn(a, b)).Select(b => $"depends|{a.Value}->{b.Value}")).Order(StringComparer.Ordinal));
        lines.AddRange(content.Definitions.Select(d => $"definition|{d.Id.Value}|{d.Kind}|{CanonicalJsonPrinter.PrintToString(d.Body)}|{string.Join(",", d.Sources.Select(n.Source))}"));
        lines.AddRange(content.Contested.Select(c => $"contested|{c.Id}|{string.Join(",", c.Sources.Select(n.Source).Order(StringComparer.Ordinal))}"));
        lines.AddRange(n.ShowAll(content.Diagnostics).Select(l => "merge|" + l));
        return new ResolvedView([.. lines], content, resolution, content.Definitions.Count(d => d.Sources.Count > 1));
    }

    private static Snapshot Snap(Tools tools, IPackageSource root, bool rule, Normaliser n)
    {
        var result = tools.Validator(rule).ValidateContentRoot(root);
        Assert.Empty(result.DroppedPerCode);
        AssertSorted(result.Diagnostics);
        var view = ResolveView(tools, root, rule, n, null);
        return new Snapshot(
            n.ShowAll(result.Diagnostics),
            [.. result.Candidates.Select(n.Package)],
            view.Lines,
            result.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error),
            view.Merged,
            view.Content.Contested.Count,
            result.Diagnostics.Select(d => d.Code).ToHashSet(StringComparer.Ordinal));
    }

    private static void Same(string what, Snapshot expected, Snapshot actual, string? ignoredCode = null)
    {
        Same(what + ": diagnostics", expected.DiagnosticsWithout(ignoredCode), actual.DiagnosticsWithout(ignoredCode));
        Same(what + ": loaded packages", expected.Packages, actual.Packages);
        Same(what + ": resolved content", expected.Resolved, actual.Resolved);
    }

    // ==== rewriting the layout of a content directory ============================================================================================================

    private static readonly string[] DirectoryWords = ["a", "b", "menyer", "\u00f6st", "kv-1", "x_2", "personer", "orter"];

    private static readonly string[] FileWords = ["a", "b", "c", "delar", "\u00e5ngbryggeriet", "z-9", "ny", "gammal", "defs"];

    private static IReadOnlyList<string> PackageDirectories(IReadOnlyDictionary<string, byte[]> files) =>
        [.. files.Keys.Where(k => k.EndsWith("/" + Manifest, StringComparison.Ordinal)).Select(k => k[..^(Manifest.Length + 1)]).Order(StringComparer.Ordinal)];

    /// <summary>The package-relative paths of every file of every package (what the messages of a layout may mention).</summary>
    private static IEnumerable<string> RelativeFiles(FixtureSet set)
    {
        foreach (var directory in PackageDirectories(set.Files))
        {
            foreach (var key in set.Files.Keys.Where(k => k.StartsWith(directory + "/", StringComparison.Ordinal)))
            {
                yield return key[(directory.Length + 1)..];
            }
        }
    }

    private static List<string> DirectoryNames(int count, Random random)
    {
        var numbers = Enumerable.Range(1, 99).OrderBy(_ => random.Next()).Take(count).ToList();
        return [.. numbers.Select(n => random.Next(2) == 0 ? $"p{n}" : $"g{random.Next(1, 4)}/p{n}")];
    }

    private static string NewPath(string entry, string extension, Random random, HashSet<string> used)
    {
        while (true)
        {
            var depth = random.Next(0, 3);
            var segments = Enumerable.Range(0, depth).Select(_ => DirectoryWords[random.Next(DirectoryWords.Length)]).Append(FileWords[random.Next(FileWords.Length)] + extension);
            var path = entry + string.Join("/", segments);
            if (used.Add(path.ToLowerInvariant()))
            {
                return path;
            }

            // A directory and a file that share a name differ by their extension, so only equal paths collide. Make the name unique.
            var unique = entry + string.Join("/", segments.SkipLast(1).Append(FileWords[random.Next(FileWords.Length)] + random.Next(1000, 9999).ToString(CultureInfo.InvariantCulture) + extension));
            if (used.Add(unique.ToLowerInvariant()))
            {
                return unique;
            }
        }
    }

    private static JsonNode? ShuffleMembers(JsonNode? node, Random random)
    {
        switch (node)
        {
            case JsonObject o:
                var members = o.Select(kv => KeyValuePair.Create(kv.Key, ShuffleMembers(kv.Value, random))).ToList();
                Shuffle(members, random);
                var result = new JsonObject();
                foreach (var (name, value) in members)
                {
                    result[name] = value;
                }

                return result;
            case JsonArray a:
                return new JsonArray(a.Select(item => ShuffleMembers(item, random)).ToArray());
            default:
                return node?.DeepClone();
        }
    }

    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static byte[] WriteDefinitions(Tools tools, List<ContentJsonObject> definitions, bool untidy, Random random)
    {
        if (!untidy)
        {
            return CanonicalJsonPrinter.Print(new ContentJsonObject([new("definitions", new ContentJsonArray(definitions))]), tools.Locator);
        }

        // Valid, but not canonical: definitions in a random order, members in a random order, random whitespace. Arrays inside a definition are not touched.
        var nodes = definitions.Select(d => ShuffleMembers(JsonNode.Parse(CanonicalJsonPrinter.Print(d)), random)).ToList();
        Shuffle(nodes, random);
        var array = new JsonArray();
        foreach (var node in nodes)
        {
            array.Add(node);
        }

        return Utf8(new JsonObject { ["definitions"] = array }.ToJsonString(random.Next(2) == 0 ? Indented : Compact));
    }

    /// <summary>
    /// Rewrites every package of a content directory. Without <paramref name="relayout"/> every definition stays in its file (the files are only rewritten, canonically or
    /// untidily). With it, the definitions of each entry point are distributed over new files in new sub-directories, in a new order, and resource files get new names. Package directories
    /// are renamed on request. Entry points stay valid, and integrity data is recomputed by <see cref="FixtureSet.Build"/>.
    /// </summary>
    private static FixtureSet Rewrite(Tools tools, FixtureSet source, Random random, bool relayout, bool untidy, bool renameDirectories)
    {
        var files = source.Files;
        var directories = PackageDirectories(files);
        var targets = renameDirectories ? DirectoryNames(directories.Count, random) : [.. directories];
        var output = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        for (var d = 0; d < directories.Count; d++)
        {
            var prefix = directories[d] + "/";
            var target = targets[d] + "/";
            var own = files.Where(f => f.Key.StartsWith(prefix, StringComparison.Ordinal)).ToDictionary(f => f.Key[prefix.Length..], f => f.Value, StringComparer.Ordinal);
            var manifestRead = ContentJsonReader.Read(own[Manifest]);
            var (manifest, _) = ManifestReader.Read((ContentJsonObject)manifestRead.Root!);
            Assert.NotNull(manifest);
            output[target + Manifest] = own[Manifest];
            own.Remove(Manifest);
            var used = new HashSet<string>(StringComparer.Ordinal);

            foreach (var entry in manifest!.EntryPoints.Definitions.Where(e => e.EndsWith('/')))
            {
                var group = own.Keys.Where(p => p.StartsWith(entry, StringComparison.Ordinal) && p.EndsWith(".json", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList();
                var perFile = new Dictionary<string, List<ContentJsonObject>>(StringComparer.Ordinal);
                foreach (var path in group)
                {
                    var root = (ContentJsonObject)ContentJsonReader.Read(own[path]).Root!;
                    perFile[path] = [.. root.GetArray("definitions")!.Items.Cast<ContentJsonObject>()];
                    own.Remove(path);
                }

                if (group.Count == 0)
                {
                    continue;
                }

                Dictionary<string, List<ContentJsonObject>> placed;
                if (relayout)
                {
                    var all = perFile.Values.SelectMany(x => x).ToList();
                    Shuffle(all, random);
                    var count = Math.Max(1, Math.Min(all.Count, random.Next(1, 5)));
                    var paths = Enumerable.Range(0, count).Select(_ => NewPath(entry, ".json", random, used)).ToList();
                    placed = paths.ToDictionary(p => p, _ => new List<ContentJsonObject>(), StringComparer.Ordinal);
                    for (var i = 0; i < all.Count; i++)
                    {
                        placed[paths[i < count ? i : random.Next(count)]].Add(all[i]);
                    }
                }
                else
                {
                    placed = perFile;
                }

                foreach (var (path, definitions) in placed)
                {
                    output[target + path] = WriteDefinitions(tools, definitions, untidy, random);
                }
            }

            foreach (var entry in manifest.EntryPoints.Resources.Select(e => e.EndsWith('/') ? e : e + "/"))
            {
                foreach (var path in own.Keys.Where(p => p.StartsWith(entry, StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList())
                {
                    var newPath = relayout ? NewPath(entry, Path.GetExtension(path), random, used) : path;
                    output[target + newPath] = own[path];
                    own.Remove(path);
                }
            }

            foreach (var (path, bytes) in own)
            {
                output[target + path] = bytes;
            }
        }

        return FixtureSet.FromFiles(output);
    }

    /// <summary>Applies the manifest edits of a fixture set and returns plain files, so that later rewrites start from the files alone.</summary>
    private static FixtureSet Bake(FixtureSet set)
    {
        var built = set.Build();
        return FixtureSet.FromFiles(built.ListFiles().Select(e => KeyValuePair.Create(e.Path, built.ReadFile(e.Path, long.MaxValue))));
    }

    // ==== generated content =======================================================================================================================================

    internal sealed record ExtraDef(string Kind, string Id, string Chain);

    internal sealed record Extra(string Label, PackageType Type, (string Target, bool Optional)[] Dependencies, ExtraDef[] Definitions, bool Resource);

    internal sealed record Scenario(ReferenceIdentityPermissionPropertyTests.Graph Graph, Extra[] Extras, int Defects, bool Rule, int Seed);

    private static readonly string[] DefectNames =
    [
        "duplicate id in one package", "missing dependency", "dependency cycle", "unknown kind", "broken reference", "second mystery", "duplicate id across packages", "unsupported capability",
    ];

    private static readonly string[] BaseCandidates = ["test:pkg/town", "test:pkg/appearance"];

    private static readonly string[] ExtraKinds = ["building", "building", "building", "location", "business"];

    /// <summary>Extension and catalogue packages that depend on the fixtures and on each other (never in a cycle), with definitions that sometimes compete for one identifier.</summary>
    private static Extra[] DecodeExtras(int seed)
    {
        var random = new Random(seed);
        var count = random.Next(0, 5);
        var extras = new List<Extra>();
        for (var i = 0; i < count; i++)
        {
            var label = $"test:pkg/x{random.Next(10, 99)}-{i}";
            var candidates = BaseCandidates.Concat(extras.Select(e => e.Label)).ToList();
            var dependencies = candidates.Where(_ => random.Next(2) == 0).Select(c => (Target: c, Optional: random.Next(4) == 0)).ToArray();
            var definitions = Enumerable.Range(0, random.Next(1, 5)).Select(j =>
            {
                var kind = ExtraKinds[random.Next(ExtraKinds.Length)];
                return new ExtraDef(kind, $"test:{kind}/e{i}-{j}", $"x{i}.{j}");
            }).ToList();
            if (extras.Count > 0 && random.Next(3) == 0)
            {
                // A definition of the same identifier as one in another package, in the same kind or in another one.
                var other = extras[random.Next(extras.Count)];
                var target = other.Definitions[random.Next(other.Definitions.Length)];
                definitions.Add(new ExtraDef(random.Next(4) == 0 ? "location" : target.Kind, target.Id, $"x{i}.c"));
            }

            extras.Add(new Extra(label, random.Next(2) == 0 ? PackageType.TownExtension : PackageType.Catalogue, dependencies, [.. definitions], random.Next(3) == 0));
        }

        return [.. extras];
    }

    private static int DecodeDefects(int mode, int seed)
    {
        if (mode == 0)
        {
            return 0;
        }

        var random = new Random(seed);
        var flags = Enumerable.Range(0, DefectNames.Length).Where(_ => random.Next(4) == 0).Aggregate(0, (mask, bit) => mask | (1 << bit));
        return flags != 0 ? flags : 1 << random.Next(DefectNames.Length);
    }

    private static readonly Gen<Scenario> ScenarioGen =
        Gen.Select(ReferenceIdentityPermissionPropertyTests.GraphGen, Gen.Int, Gen.Int[0, 2], Gen.Int, Gen.Bool, Gen.Int, (graph, extraSeed, defectMode, defectSeed, rule, seed) =>
            new Scenario(graph, DecodeExtras(extraSeed), DecodeDefects(defectMode, defectSeed), rule, seed));

    // Packages that make the coverage of Property 5 independent of the random seed. Two packages define one building and the later one depends on the earlier one
    // (a typed merge happens), or two packages define one identifier as different kinds without a declared relation (the identifier is contested).
    private static readonly Extra[] FixedMergeExtras =
    [
        new("test:pkg/x10-fixed-a", PackageType.TownExtension, [], [new ExtraDef("building", "test:building/fixed-shared", "fixed.a")], false),
        new("test:pkg/x11-fixed-b", PackageType.TownExtension, [("test:pkg/x10-fixed-a", false)], [new ExtraDef("building", "test:building/fixed-shared", "fixed.b")], false),
    ];

    private static readonly Extra[] FixedContestedExtras =
    [
        new("test:pkg/x12-fixed-c", PackageType.TownExtension, [], [new ExtraDef("building", "test:building/fixed-contested", "fixed.c")], false),
        new("test:pkg/x13-fixed-d", PackageType.Catalogue, [], [new ExtraDef("location", "test:building/fixed-contested", "fixed.d")], false),
    ];

    private static Gen<Scenario> FixedCoverageGen(Extra[] extras, int defects) =>
        ScenarioGen.Select(s => s with { Extras = extras, Defects = defects, Rule = true });

    private static string Describe(Scenario s) =>
        ReferenceIdentityPermissionPropertyTests.Describe(s.Graph)
        + string.Join(string.Empty, s.Extras.Select(e => $"{e.Type} {e.Label} deps[{string.Join(", ", e.Dependencies.Select(d => d.Target + (d.Optional ? "?" : string.Empty)))}] defs[{string.Join(", ", e.Definitions.Select(d => d.Kind + " " + d.Id))}]{(e.Resource ? " +resource" : string.Empty)}\n"))
        + $"defects: {string.Join(", ", DefectNames.Where((_, i) => (s.Defects & (1 << i)) != 0))}; typed rule for building: {s.Rule}; seed {s.Seed}";

    private static void WriteExtra(FixtureSet set, int index, Extra extra)
    {
        var definitions = string.Join(",", extra.Definitions.Select(d => $"{{\"chain\":\"{d.Chain}\",\"id\":\"{d.Id}\",\"kind\":\"{d.Kind}\"}}"));
        var package = new TestPackage(extra.Label, extra.Type).WithRawDefinitions("{\"definitions\":[" + definitions + "]}");
        foreach (var (target, optional) in extra.Dependencies)
        {
            package.DependsOn(target, 1, optional: optional);
        }

        if (extra.Resource)
        {
            package.Resource("resources/notes.txt", "Anteckning om kvarteret.\n");
        }

        var (source, _) = package.Build();
        foreach (var entry in source.ListFiles())
        {
            set.Write($"extras/e{index}/{entry.Path}", new UTF8Encoding(false).GetString(source.ReadFile(entry.Path, long.MaxValue)));
        }
    }

    private static FixtureSet Compose(Scenario s)
    {
        var set = ReferenceIdentityPermissionPropertyTests.Render(s.Graph);
        for (var i = 0; i < s.Extras.Length; i++)
        {
            WriteExtra(set, i, s.Extras[i]);
        }

        bool Has(int bit) => (s.Defects & (1 << bit)) != 0;
        if (Has(0))
        {
            set.AddDefinition("case/definitions/relevance.json", """{"id":"test:prop/anna-was-home","kind":"proposition","visibility":"public","note":"kopia"}""");
        }

        if (Has(1))
        {
            set.EditManifest("town", m => m with { Dependencies = [.. m.Dependencies, new PackageDependency(TestSupport.Id("test:pkg/ghost"), 1, null, false)] });
        }

        if (Has(2))
        {
            set.EditManifest("appearance", m => m with { Dependencies = [.. m.Dependencies, new PackageDependency(TestSupport.Id("test:pkg/case-fixture"), 1, null, false)] });
        }

        if (Has(3))
        {
            set.AddDefinition("town/definitions/people.json", """{"id":"test:thing/bogus","kind":"bogus"}""");
        }

        if (Has(4))
        {
            set.EditDefinition("case/definitions/narrative.json", "test:pni/anna-alibi", d => d["person"] = "test:person/missing");
        }

        if (Has(5))
        {
            set.AddDefinition("case/definitions/mystery.json", """{"deadline":"2031-03-15T08:00:00+01:00","id":"test:mystery/second","kind":"mystery","start":"2031-03-01T08:00:00+01:00"}""");
        }

        if (Has(6))
        {
            set.AddDefinition("appearance/definitions/vocabulary.json", "{\"id\":\"test:person/anna\",\"kind\":\"person\"," + TestSupport.PersonMembersJson + "}");
        }

        if (Has(7))
        {
            set.EditManifest("case", m => m with { RequiredCapabilities = [.. m.RequiredCapabilities, new CapabilityRequirement("test.unsupported", 1)] });
        }

        return set;
    }

    // ==== 1. validator-level property ============================================================================================================================

    /// <summary>**Validates: Requirements R17.5, R17.7**</summary>
    [Fact]
    public void Property_5_resolution_and_validation_do_not_depend_on_listing_order_package_directories_or_file_layout()
    {
        // Feature: stadens-fall, Property 5: Content resolution is independent of file order
        var codes = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        var valid = 0;
        var merged = 0;
        var contested = 0;
        var samples = 0;

        Action<Scenario> check = s =>
            {
                var tools = Tool;
                var random = new Random(s.Seed);
                var canonical = Rewrite(tools, Bake(Compose(s)), random, relayout: false, untidy: false, renameDirectories: false);
                var source = canonical.Build();
                var exact = new Normaliser(false, []);
                var reference = Snap(tools, source, s.Rule, exact);
                Assert.DoesNotContain(DiagnosticCodes.FileNotCanonical, reference.Codes);

                Interlocked.Increment(ref samples);
                Interlocked.Add(ref valid, reference.Errors == 0 ? 1 : 0);
                Interlocked.Add(ref merged, reference.Merged);
                Interlocked.Add(ref contested, reference.Contested);
                foreach (var code in reference.Codes)
                {
                    codes.AddOrUpdate(code, 1, (_, n) => n + 1);
                }

                // 1a. The listing order of the source, discovery and the loader.
                for (var k = 0; k < 2; k++)
                {
                    Same("listing order", reference, Snap(tools, new ShuffledSource(source, random.Next()), s.Rule, exact));
                }

                // 1b. The order in which loaded packages, manifests and roots reach the resolver and the merger.
                Same("install order", reference.Resolved, ResolveView(tools, source, s.Rule, exact, random).Lines);

                // 2. Package directory names (and with them the discovery order): the package-relative files are unchanged.
                var renamed = Rewrite(tools, canonical, random, relayout: false, untidy: false, renameDirectories: true);
                Same("package directory names", reference, Snap(tools, new ShuffledSource(renamed.Build(), random.Next()), s.Rule, exact));

                // 3. Definitions moved between files, files split, merged and renamed, definitions reordered; normalised projection.
                var movedReference = Snap(tools, source, s.Rule, new Normaliser(true, RelativeFiles(canonical)));
                foreach (var untidy in new[] { false, true })
                {
                    var variant = Rewrite(tools, canonical, random, relayout: true, untidy, renameDirectories: random.Next(2) == 0);
                    var snap = Snap(tools, new ShuffledSource(variant.Build(), random.Next()), s.Rule, new Normaliser(true, RelativeFiles(variant)));
                    Same(untidy ? "moved definitions, untidy files" : "moved definitions, canonical files", movedReference, snap, untidy ? DiagnosticCodes.FileNotCanonical : null);
                }
            };

        // The randomised sample keeps its iteration count. The coverage counted below must not depend on the random seed, so the cases that the assertions
        // require are also always included as fixed scenarios (a typed merge of competing definitions, a contested identifier, each injected defect class).
        // The graph and the seed of the content around them stay random, so every one of these is still a random sample of the property. A failure prints the
        // seed of CsCheck and the scenario (print: Describe), which reproduces it.
        ScenarioGen.Sample(check, iter: 100, print: Describe);
        FixedCoverageGen(FixedMergeExtras, 0).Sample(check, iter: 3, print: Describe);
        FixedCoverageGen(FixedContestedExtras, 0).Sample(check, iter: 3, print: Describe);
        for (var bit = 0; bit < DefectNames.Length; bit++)
        {
            FixedCoverageGen([], 1 << bit).Sample(check, iter: 2, print: Describe);
        }

        // The generator reaches what the property is about, so a pass is not vacuous: valid and invalid content, merged and contested identifiers, and the injected defects.
        Assert.True(valid > 0 && valid < samples, $"valid {valid} of {samples}");
        Assert.True(merged > 0, "No typed merge of competing definitions was generated.");
        Assert.True(contested > 0, "No contested identifier was generated.");
        foreach (var code in new[]
        {
            DiagnosticCodes.RefDuplicateDefinition, DiagnosticCodes.DepMissing, DiagnosticCodes.DepCycle, DiagnosticCodes.SchemaViolation, DiagnosticCodes.RefMissing,
            DiagnosticCodes.DepUnsupportedCapability,
        })
        {
            Assert.True(codes.ContainsKey(code), $"{code} was never reported ({string.Join(", ", codes.Select(c => c.Key + "=" + c.Value))}).");
        }
    }

    // ==== 2. competing definitions: dependencies and typed rules decide, never file order ========================================================================

    private sealed record Competition(int Relation, bool Rule, bool Mismatch, int BaseSalt, int DependentSalt, int MiddleSalt, int Seed);

    private static string BaseLabel(Competition c) => $"test:pkg/p{c.BaseSalt}-base";

    private static string DependentLabel(Competition c) => $"test:pkg/p{c.DependentSalt}-dep";

    private static FixtureSet ComposeCompetition(Competition c)
    {
        var set = FixtureSet.FromFiles([]);
        string Definition(string kind, string id, string chain) => $"{{\"chain\":\"{chain}\",\"id\":\"{id}\",\"kind\":\"{kind}\"}}";
        void Write(int index, TestPackage package)
        {
            var (source, _) = package.Build();
            foreach (var entry in source.ListFiles())
            {
                set.Write($"packages/k{index}/{entry.Path}", new UTF8Encoding(false).GetString(source.ReadFile(entry.Path, long.MaxValue)));
            }
        }

        Write(0, new TestPackage(BaseLabel(c), PackageType.TownBase)
            .WithRawDefinitions("{\"definitions\":[" + Definition("building", "test:building/shared", "base") + "," + Definition("building", "test:building/only-base", "base") + "]}"));
        var middle = $"test:pkg/p{c.MiddleSalt}-mid";
        var dependent = new TestPackage(DependentLabel(c), PackageType.TownExtension)
            .WithRawDefinitions("{\"definitions\":[" + Definition(c.Mismatch ? "location" : "building", "test:building/shared", "dep") + "," + Definition("building", "test:building/only-dep", "dep") + "]}");
        switch (c.Relation)
        {
            case 0:
                dependent.DependsOn(BaseLabel(c), 1);
                break;
            case 1:
                Write(1, new TestPackage(middle, PackageType.Catalogue).DependsOn(BaseLabel(c), 1)
                    .WithRawDefinitions("{\"definitions\":[" + Definition("building", "test:building/only-mid", "mid") + "]}"));
                dependent.DependsOn(middle, 1);
                break;
            case 3:
                dependent.DependsOn(BaseLabel(c), 2, optional: true); // optional and unavailable (only revision 1 is installed): it establishes no precedence
                break;
            case 4:
                dependent.DependsOn(BaseLabel(c), 1, optional: true); // optional and resolved: it establishes precedence like a required dependency
                break;
            default:
                break; // no declared relation
        }

        Write(2, dependent);
        return set;
    }

    private static readonly Gen<Competition> CompetitionGen =
        Gen.Select(Gen.Int[0, 4], Gen.Bool, Gen.Bool, Gen.Int[10, 99], Gen.Int[10, 99], Gen.Int[10, 99], Gen.Int, (relation, rule, mismatch, a, b, m, seed) => new Competition(relation, rule, mismatch, a, b, m, seed));

    /// <summary>**Validates: Requirements R17.5, R17.7**</summary>
    [Fact]
    public void Property_5_competing_definitions_are_resolved_by_declared_dependencies_and_typed_rules_only()
    {
        // Feature: stadens-fall, Property 5: Content resolution is independent of file order
        var outcomes = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        CompetitionGen.Sample(
            c =>
            {
                var tools = Tool;
                var random = new Random(c.Seed);
                var canonical = Rewrite(tools, ComposeCompetition(c), random, relayout: false, untidy: false, renameDirectories: false);
                // Precedence comes only from dependencies that were actually resolved (required, or optional and satisfied by an installed revision): relations 0, 1 and 4.
                // Relation 2 (none) and relation 3 (an optional dependency that no installed revision satisfies) establish none (Owner decision 8, task 2.17).
                var ordered = c.Relation is 0 or 1 or 4;
                var expectMerge = c.Rule && !c.Mismatch && ordered;
                outcomes.AddOrUpdate(
                    expectMerge ? (c.Relation == 4 ? "merged through an optional dependency" : "merged")
                    : c.Mismatch ? "different kinds"
                    : c.Rule ? (c.Relation == 3 ? "unordered, optional dependency unavailable" : "unordered")
                    : "no rule",
                    1,
                    (_, n) => n + 1);

                void Check(string what, IPackageSource root, Normaliser n, Snapshot? against)
                {
                    var view = ResolveView(tools, root, c.Rule, n, new Random(c.Seed));
                    var shared = view.Content.Definitions.SingleOrDefault(d => d.Id.Value == "test:building/shared");
                    if (expectMerge)
                    {
                        // Dependency order whatever the file, directory and package-id order: the base contributes first.
                        Assert.True(shared is not null, what + ": the merge did not happen.\n" + string.Join("\n", view.Lines));
                        Assert.Equal("base>dep", shared!.Body.GetString("chain"));
                        Assert.Equal([BaseLabel(c), DependentLabel(c)], shared.Sources.Select(s => s.PackageId));
                        Assert.Empty(view.Content.Diagnostics);
                        Assert.Empty(view.Content.Contested);
                    }
                    else
                    {
                        // Never last-file-wins, never alphabetical, never the first package that was found: nothing wins.
                        Assert.True(shared is null, what + ": a definition was chosen without a declared dependency and typed rule.\n" + string.Join("\n", view.Lines));
                        var diagnostic = Assert.Single(view.Content.Diagnostics);
                        Assert.Equal(DiagnosticCodes.RefDuplicateDefinition, diagnostic.Code);
                        var contested = Assert.Single(view.Content.Contested);
                        Assert.Equal("test:building/shared", contested.Id);
                        Assert.Equal(new[] { BaseLabel(c), DependentLabel(c) }.Order(StringComparer.Ordinal), contested.Sources.Select(s => s.PackageId));
                        Assert.Equal(c.Mismatch, diagnostic.Message.Contains("different kinds", StringComparison.Ordinal));
                    }

                    // Every other identifier is untouched by the competition.
                    Assert.Contains(view.Content.Definitions, d => d.Id.Value == "test:building/only-base");
                    Assert.Contains(view.Content.Definitions, d => d.Id.Value == "test:building/only-dep");
                    if (against is not null)
                    {
                        Same(what, against.Resolved, view.Lines);
                    }
                }

                var source = canonical.Build();
                var exact = new Normaliser(false, []);
                var reference = Snap(tools, source, c.Rule, exact);
                Check("base layout", source, exact, null);
                Assert.Equal(expectMerge, !reference.Codes.Contains(DiagnosticCodes.RefDuplicateDefinition));

                Check("listing order", new ShuffledSource(source, random.Next()), exact, reference);
                var renamed = Rewrite(tools, canonical, random, relayout: false, untidy: false, renameDirectories: true);
                Check("package directory names", renamed.Build(), exact, reference);

                var movedReference = Snap(tools, source, c.Rule, new Normaliser(true, RelativeFiles(canonical)));
                foreach (var untidy in new[] { false, true })
                {
                    var variant = Rewrite(tools, canonical, random, relayout: true, untidy, renameDirectories: random.Next(2) == 0);
                    var norm = new Normaliser(true, RelativeFiles(variant));
                    Check("moved definitions", new ShuffledSource(variant.Build(), random.Next()), norm, movedReference);
                    Same("moved definitions, validator", movedReference, Snap(tools, variant.Build(), c.Rule, norm), untidy ? DiagnosticCodes.FileNotCanonical : null);
                }
            },
            iter: 200,
            print: c => c.ToString());

        Assert.Equal(
            ["different kinds", "merged", "merged through an optional dependency", "no rule", "unordered", "unordered, optional dependency unavailable"],
            outcomes.Keys.Order(StringComparer.Ordinal));
    }

    // ==== regression: the cap per code (contracts 9.3) must not depend on discovery order ========================================================================

    /// <summary>
    /// Contracts 9.3: the output is independent of discovery and file order, and the number reported per code is capped. Found by the analysis of Property 5 (the generated content
    /// stays below the cap): the first 100 diagnostics of a code that <em>arrived</em> were kept, so with two packages that together exceed the cap, the package directory names (and
    /// with them the discovery order) decided which diagnostics were reported. The cap now keeps the first diagnostics in the order of contracts 9.3, whatever the arrival order.
    /// </summary>
    /// <remarks>**Validates: Requirements R17.7**</remarks>
    [Fact]
    public void The_cap_per_code_keeps_the_same_diagnostics_whatever_the_discovery_order()
    {
        string Generated(int package, int index) => $"{{\"id\":\"gen:{package:x32}:{index + 1}\",\"kind\":\"building\"}}";
        FixtureSet Content(string firstDirectory, string secondDirectory)
        {
            var set = FixtureSet.FromFiles([]);
            foreach (var (directory, label, package) in new[] { (firstDirectory, "test:pkg/a", 1), (secondDirectory, "test:pkg/b", 2) })
            {
                var definitions = string.Join(",", Enumerable.Range(0, 60).Select(i => Generated(package, i)));
                var (source, _) = new TestPackage(label).WithRawDefinitions("{\"definitions\":[" + definitions + "]}").Build();
                foreach (var entry in source.ListFiles())
                {
                    set.Write($"{directory}/{entry.Path}", new UTF8Encoding(false).GetString(source.ReadFile(entry.Path, long.MaxValue)));
                }
            }

            return set;
        }

        var tools = Tool;
        var exact = new Normaliser(false, []);
        var results = new[] { Content("k1", "k2"), Content("k2", "k1") }.Select(set => tools.Validator(false).ValidateContentRoot(set.Build())).ToList();
        Assert.Equal(20, results[0].DroppedPerCode[DiagnosticCodes.RefGeneratedIdentity]);
        // Count accuracy in every discovery order (Owner-approved contracts 9.3): kept + dropped is the number produced, and dropped is produced minus 100.
        foreach (var result in results)
        {
            Assert.Equal(120, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.RefGeneratedIdentity) + result.DroppedPerCode[DiagnosticCodes.RefGeneratedIdentity]);
            Assert.Equal(100, result.Diagnostics.Count(d => d.Code == DiagnosticCodes.RefGeneratedIdentity));
        }

        Assert.Equal(results[0].DroppedPerCode.OrderBy(d => d.Key).ToList(), results[1].DroppedPerCode.OrderBy(d => d.Key).ToList());
        Same("cap per code", exact.ShowAll(results[0].Diagnostics), exact.ShowAll(results[1].Diagnostics));
        Assert.Equal(100, results[0].Diagnostics.Count(d => d.Code == DiagnosticCodes.RefGeneratedIdentity));
        // The kept diagnostics are the first 100 in the order of contracts 9.3: all 60 of package a, then 40 of package b.
        Assert.Equal(60, results[0].Diagnostics.Count(d => d.Code == DiagnosticCodes.RefGeneratedIdentity && d.Subject.PackageId == "test:pkg/a"));
    }

    /// <summary>
    /// Count accuracy of the cap (contracts 9.3, Owner-approved 2026-12-29), in many arrival orders: for each code the collector keeps the first 100 in the sort order, the dropped count is
    /// the number produced minus 100, and kept plus dropped equals the number produced (a code below the cap drops nothing).
    /// </summary>
    /// <remarks>**Validates: Requirements R17.7**</remarks>
    [Fact]
    public void The_cap_keeps_the_first_in_sort_order_and_counts_every_dropped_diagnostic_in_any_arrival_order()
    {
        var produced = new List<Diagnostic>();
        foreach (var (code, count) in new[] { (DiagnosticCodes.RefGeneratedIdentity, 137), (DiagnosticCodes.RefMissing, 250), (DiagnosticCodes.RefDuplicateDefinition, 100), (DiagnosticCodes.DepMissing, 7) })
        {
            for (var i = 0; i < count; i++)
            {
                produced.Add(Diagnostic.Create(code, $"m{i}", new DiagnosticLocation($"p{i % 5}", 1, $"definitions/f{i % 7}.json", $"/definitions/{i}/x")));
            }
        }

        var expected = produced.GroupBy(d => d.Code).SelectMany(g => DiagnosticCollector.Sort(g).Take(100)).ToList();
        var expectedSorted = DiagnosticCollector.Sort(expected);
        for (var seed = 0; seed < 25; seed++)
        {
            var shuffled = produced.ToList();
            var random = new Random(seed);
            for (var i = shuffled.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }

            var collector = new DiagnosticCollector();
            collector.AddRange(shuffled);
            var kept = collector.ToSortedList();
            Assert.Equal(expectedSorted, kept);
            foreach (var group in produced.GroupBy(d => d.Code))
            {
                var dropped = collector.Dropped.GetValueOrDefault(group.Key);
                Assert.Equal(Math.Max(0, group.Count() - 100), dropped);
                Assert.Equal(group.Count(), kept.Count(d => d.Code == group.Key) + dropped);
            }

            Assert.Equal(produced.Count, kept.Count + collector.Dropped.Values.Sum());
        }
    }

    // ==== 3. dependency resolution under permuted manifests ======================================================================================================

    private static PackageManifest M(string id, int revision, int compatibleSince, IEnumerable<PackageDependency> dependencies, string digest) =>
        new(TestSupport.Id(id), PackageType.TownExtension, revision, compatibleSince, 1, new EngineCompatibility(new EngineVersion(0, 1, 0), null), [], [.. dependencies], new EntryPoints(["definitions/"], []), new PackageIntegrity([], digest), null);

    private static (List<PackageManifest> Installed, List<AuthoredId> Roots) DecodeInstalled(int seed)
    {
        var random = new Random(seed);
        var count = random.Next(2, 7);
        var installed = new List<PackageManifest>();
        for (var p = 0; p < count; p++)
        {
            var id = $"test:pkg/r{p}";
            for (var revision = 1; revision <= 4; revision++)
            {
                if (random.Next(5) < 2)
                {
                    continue;
                }

                var dependencies = Enumerable.Range(0, random.Next(0, 4)).Select(_ =>
                {
                    var target = random.Next(count + 1); // count = a package that is not installed
                    var min = random.Next(1, 4);
                    return new PackageDependency(TestSupport.Id($"test:pkg/r{target}"), min, random.Next(3) == 0 ? random.Next(min, 5) : null, random.Next(4) == 0);
                }).ToList();
                var manifest = M(id, revision, random.Next(1, revision + 1), dependencies, new string((char)('a' + (revision % 6)), 64));
                installed.Add(manifest);
                if (random.Next(10) == 0)
                {
                    installed.Add(manifest with { Integrity = new PackageIntegrity([], new string('f', 64)) }); // same revision, other digest (SFC-DEP-007)
                }
                else if (random.Next(10) == 0)
                {
                    installed.Add(manifest); // the same package installed twice
                }
            }
        }

        var roots = Enumerable.Range(0, count + 1).Where(_ => random.Next(2) == 0).Select(p => TestSupport.Id($"test:pkg/r{p}")).ToList();
        if (roots.Count == 0)
        {
            roots.Add(TestSupport.Id("test:pkg/r0"));
        }

        return (installed, roots);
    }

    private static string[] Project(DependencyResolution resolution, IEnumerable<AuthoredId> ids)
    {
        var normaliser = new Normaliser(false, []);
        var lines = new List<string> { "packages|" + string.Join(",", resolution.Packages.Select(m => $"{m.PackageId.Value}@{m.Revision}")) };
        lines.AddRange(normaliser.ShowAll(resolution.Diagnostics).Select(l => "diagnostic|" + l));
        var all = ids.ToList();
        lines.AddRange(all.SelectMany(a => all.Where(b => resolution.DependsOn(a, b)).Select(b => $"depends|{a.Value}->{b.Value}")));
        return [.. lines];
    }

    /// <summary>**Validates: Requirements R17.5, R17.7**</summary>
    [Fact]
    public void Property_5_dependency_resolution_is_independent_of_the_order_of_manifests_and_roots()
    {
        // Feature: stadens-fall, Property 5: Content resolution is independent of file order
        var codes = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        var succeeded = 0;

        void Check(List<PackageManifest> installed, List<AuthoredId> roots, int shuffle)
        {
            var ids = Enumerable.Range(0, 8).Select(p => TestSupport.Id($"test:pkg/r{p}")).ToList();
            var reference = DependencyResolver.Resolve(installed, roots);
            var expected = Project(reference, ids);
            AssertSorted(reference.Diagnostics);
            Interlocked.Add(ref succeeded, reference.Succeeded && reference.Packages.Count > 1 ? 1 : 0);
            foreach (var code in reference.Diagnostics.Select(d => d.Code))
            {
                codes.AddOrUpdate(code, 1, (_, n) => n + 1);
            }

            var random = new Random(shuffle);
            for (var k = 0; k < 6; k++)
            {
                var manifests = installed.ToList();
                var rootList = roots.ToList();
                Shuffle(manifests, random);
                Shuffle(rootList, random);
                if (k == 5)
                {
                    manifests.Reverse();
                    rootList.Reverse();
                }

                Same("resolution under a permutation of manifests and roots", expected, Project(DependencyResolver.Resolve(manifests, rootList), ids));
            }
        }

        // A resolvable set with several packages is rare in this generator (3 of 500 random samples when measured on 2026-12-30), so a purely random run could lack one and the
        // coverage assertions below would fail without any defect. The mandatory coverage therefore comes from explicit, deterministic scenarios that are checked first (a resolvable
        // chain and a resolvable diamond with several revisions, a missing package, no satisfying revision, a cycle). The 500 random samples are additional coverage, unchanged.
        static PackageDependency Needs(string id, int min = 1, int? max = null, bool optional = false) => new(TestSupport.Id($"test:pkg/{id}"), min, max, optional);

        static List<AuthoredId> Roots(params string[] ids) => [.. ids.Select(i => TestSupport.Id($"test:pkg/{i}"))];

        var chain = new List<PackageManifest>
        {
            M("test:pkg/r0", 1, 1, [Needs("r1")], new string('a', 64)),
            M("test:pkg/r1", 1, 1, [Needs("r2")], new string('a', 64)),
            M("test:pkg/r1", 2, 1, [Needs("r2", 2)], new string('b', 64)),
            M("test:pkg/r2", 1, 1, [], new string('a', 64)),
            M("test:pkg/r2", 2, 1, [], new string('b', 64)),
        };
        var diamond = new List<PackageManifest>
        {
            M("test:pkg/r0", 1, 1, [Needs("r1"), Needs("r2"), Needs("r4", optional: true)], new string('a', 64)),
            M("test:pkg/r1", 1, 1, [Needs("r3")], new string('a', 64)),
            M("test:pkg/r2", 1, 1, [Needs("r3", 2)], new string('a', 64)),
            M("test:pkg/r3", 1, 1, [], new string('a', 64)),
            M("test:pkg/r3", 2, 1, [], new string('b', 64)),
        };
        var missing = new List<PackageManifest> { M("test:pkg/r0", 1, 1, [Needs("r5")], new string('a', 64)) };
        var noRevision = new List<PackageManifest>
        {
            M("test:pkg/r0", 1, 1, [Needs("r1", 3)], new string('a', 64)),
            M("test:pkg/r1", 1, 1, [], new string('a', 64)),
            M("test:pkg/r1", 2, 1, [], new string('b', 64)),
        };
        var cycle = new List<PackageManifest>
        {
            M("test:pkg/r0", 1, 1, [Needs("r1")], new string('a', 64)),
            M("test:pkg/r1", 1, 1, [Needs("r0")], new string('a', 64)),
        };
        Check(chain, Roots("r0"), 1);
        Check(diamond, Roots("r0"), 2);
        Check(missing, Roots("r0"), 3);
        Check(noRevision, Roots("r0"), 4);
        Check(cycle, Roots("r0"), 5);
        Assert.True(succeeded >= 2, "The explicit scenarios contain no resolvable set with several packages.");
        foreach (var code in new[] { DiagnosticCodes.DepMissing, DiagnosticCodes.DepNoSatisfyingRevision, DiagnosticCodes.DepCycle })
        {
            Assert.True(codes.ContainsKey(code), $"The explicit scenarios never produced {code} ({string.Join(", ", codes.Select(c => c.Key + "=" + c.Value))}).");
        }

        Gen.Select(Gen.Int, Gen.Int).Sample(
            t =>
            {
                var (installed, roots) = DecodeInstalled(t.Item1);
                Check(installed, roots, t.Item2);
            },
            iter: 500,
            print: t => string.Join("\n", DecodeInstalled(t.Item1).Installed.Select(m => $"{m.PackageId.Value}@{m.Revision} since {m.BackwardCompatibleSince} digest {m.Integrity.PackageDigest[..1]} -> {string.Join(", ", m.Dependencies.Select(d => $"{d.Package.Value}[{d.MinRevision}..{d.MaxRevision}]{(d.Optional ? "?" : string.Empty)}"))}"))
                + "\nroots: " + string.Join(", ", DecodeInstalled(t.Item1).Roots.Select(r => r.Value)));

        Assert.True(succeeded > 0, "No resolvable set with several packages was generated.");
        foreach (var code in new[] { DiagnosticCodes.DepMissing, DiagnosticCodes.DepNoSatisfyingRevision, DiagnosticCodes.DepCycle })
        {
            Assert.True(codes.ContainsKey(code), $"{code} was never generated ({string.Join(", ", codes.Select(c => c.Key + "=" + c.Value))}).");
        }
    }

    // ==== 4. the directory source ================================================================================================================================

    /// <summary>**Validates: Requirements R17.5, R17.7**</summary>
    [Fact]
    public void Property_5_a_content_directory_on_disk_resolves_like_the_same_files_in_memory()
    {
        // Feature: stadens-fall, Property 5: Content resolution is independent of file order
        ScenarioGen.Sample(
            s =>
            {
                var tools = Tool;
                var random = new Random(s.Seed);
                var canonical = Rewrite(tools, Bake(Compose(s)), random, relayout: false, untidy: false, renameDirectories: false);
                var variant = Rewrite(tools, canonical, random, relayout: true, untidy: false, renameDirectories: true);
                var memory = variant.Build();
                var directory = Path.Combine(Path.GetTempPath(), "stadensfall-order-" + Guid.NewGuid().ToString("N"));
                try
                {
                    foreach (var entry in memory.ListFiles())
                    {
                        var path = Path.Combine(directory, entry.Path.Replace('/', Path.DirectorySeparatorChar));
                        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                        File.WriteAllBytes(path, memory.ReadFile(entry.Path, long.MaxValue));
                    }

                    var norm = new Normaliser(false, []);
                    Same("directory source", Snap(tools, memory, s.Rule, norm), Snap(tools, new DirectoryPackageSource(directory), s.Rule, norm));
                }
                finally
                {
                    Directory.Delete(directory, recursive: true);
                }
            },
            iter: 12,
            print: Describe);
    }
}
