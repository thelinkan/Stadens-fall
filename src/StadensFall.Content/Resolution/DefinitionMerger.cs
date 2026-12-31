using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Core.Identity;

namespace StadensFall.Content.Resolution;

/// <summary>Result of applying a typed merge rule to a base definition and one extension.</summary>
public sealed record MergeOutcome(ContentJsonObject? Body, IReadOnlyList<Diagnostic> Diagnostics)
{
    public static MergeOutcome Ok(ContentJsonObject body) => new(body, []);

    public static MergeOutcome Failed(params Diagnostic[] diagnostics) => new(null, diagnostics);
}

/// <summary>
/// A typed merge rule for one definition kind (content contracts 2.4, requirement R17.5; design section 13: dated changes to the town are typed
/// definition extensions with declared merge rules, never a last-file-wins override). A rule is code of the engine, registered by the mechanic
/// that owns the kind. No rule exists at M01, because no kind is mergeable yet.
/// </summary>
public interface IDefinitionMergeRule
{
    string Kind { get; }

    /// <summary>Merges <paramref name="extension"/> into the already resolved <paramref name="current"/> body. Must be a pure function of its inputs.</summary>
    MergeOutcome Merge(string id, ContentJsonObject current, LoadedDefinition extension);
}

public sealed class MergeRuleRegistry
{
    private readonly Dictionary<string, IDefinitionMergeRule> _rules = new(StringComparer.Ordinal);

    public MergeRuleRegistry Register(IDefinitionMergeRule rule)
    {
        if (!_rules.TryAdd(rule.Kind, rule))
        {
            throw new InvalidOperationException($"A merge rule for kind '{rule.Kind}' is already registered.");
        }

        return this;
    }

    public bool TryGet(string kind, out IDefinitionMergeRule rule) => _rules.TryGetValue(kind, out rule!);
}

/// <summary>Where one contribution to a resolved definition came from.</summary>
public sealed record DefinitionSource(string PackageId, int Revision, string File, string Pointer);

/// <summary>A definition of the resolved content set, with the contributions in the order they were applied.</summary>
public sealed record ResolvedDefinition(AuthoredId Id, string Kind, ContentJsonObject Body, IReadOnlyList<DefinitionSource> Sources);

/// <summary>
/// An identifier that is defined more than once without a merge that resolves it (<c>SFC-REF-004</c>). It has no <see cref="ResolvedDefinition"/>, because no
/// definition is authoritative, but it is retained so that a reference to it is reported as ambiguous (<c>SFC-REF-003</c>), not as missing.
/// </summary>
public sealed record ContestedIdentifier(string Id, IReadOnlyList<DefinitionSource> Sources);

public sealed class ResolvedContentSet
{
    internal ResolvedContentSet(
        IReadOnlyList<ResolvedDefinition> definitions,
        IReadOnlyList<ContestedIdentifier> contested,
        IReadOnlyList<Diagnostic> diagnostics,
        IReadOnlyDictionary<string, int>? dropped = null)
    {
        Definitions = definitions;
        Contested = contested;
        Diagnostics = diagnostics;
        Dropped = dropped ?? new Dictionary<string, int>();
    }

    /// <summary>Diagnostics of this layer that were not kept because of the per-code cap (contracts 9.3).</summary>
    public IReadOnlyDictionary<string, int> Dropped { get; }

    /// <summary>Identifiers with more than one definition and no merge, sorted by identifier (ordinal), each with its definitions sorted by package, revision, file and pointer.</summary>
    public IReadOnlyList<ContestedIdentifier> Contested { get; }

    /// <summary>Sorted by identifier (ordinal). Never depends on file order, discovery order or package install order.</summary>
    public IReadOnlyList<ResolvedDefinition> Definitions { get; }

    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public bool Succeeded => Diagnostics.All(d => d.Severity != DiagnosticSeverity.Error);
}

/// <summary>
/// Builds the resolved definition set of a dependency resolution. Competing definitions of one identifier are merged only when (1) a typed rule exists
/// for the kind and (2) the packages are ordered by declared dependencies: each later package depends, directly or through other packages, on the
/// one before. Otherwise the result is <c>SFC-REF-004</c> naming every definition involved. File order, discovery order and install order never matter.
/// </summary>
public static class DefinitionMerger
{
    public static ResolvedContentSet Merge(DependencyResolution resolution, IEnumerable<LoadedPackage> loaded, MergeRuleRegistry rules)
    {
        var diagnostics = new DiagnosticCollector();
        var byPackage = loaded.ToDictionary(p => p.Manifest.PackageId.Value, StringComparer.Ordinal);
        var contributions = new Dictionary<string, List<(LoadedPackage Package, LoadedDefinition Definition)>>(StringComparer.Ordinal);
        foreach (var manifest in resolution.Packages)
        {
            if (!byPackage.TryGetValue(manifest.PackageId.Value, out var package) || package.Manifest.Revision != manifest.Revision)
            {
                diagnostics.Add(Diagnostic.Create(
                    DiagnosticCodes.DepMissing,
                    $"Package '{manifest.PackageId}' revision {manifest.Revision} was resolved but is not loaded.",
                    new DiagnosticLocation(manifest.PackageId.Value, manifest.Revision)));
                continue;
            }

            foreach (var definition in package.Definitions)
            {
                if (!contributions.TryGetValue(definition.Id.Value, out var list))
                {
                    contributions[definition.Id.Value] = list = [];
                }

                list.Add((package, definition));
            }
        }

        var result = new List<ResolvedDefinition>();
        var contested = new List<ContestedIdentifier>();
        foreach (var (id, list) in contributions.OrderBy(c => c.Key, StringComparer.Ordinal))
        {
            var merged = MergeGroup(id, list, resolution, rules, diagnostics, contested);
            if (merged is not null)
            {
                result.Add(merged);
            }
        }

        return new ResolvedContentSet(result, contested, diagnostics.ToSortedList(), new Dictionary<string, int>(diagnostics.Dropped));
    }

    private static ResolvedDefinition? MergeGroup(
        string id,
        List<(LoadedPackage Package, LoadedDefinition Definition)> list,
        DependencyResolution resolution,
        MergeRuleRegistry rules,
        DiagnosticCollector diagnostics,
        List<ContestedIdentifier> contested)
    {
        var first = list[0];
        var sources = list.Select(c => new DefinitionSource(c.Package.Manifest.PackageId.Value, c.Package.Manifest.Revision, c.Definition.File, c.Definition.Pointer)).ToList();
        if (list.Count == 1)
        {
            return new ResolvedDefinition(first.Definition.Id, first.Definition.Kind, first.Definition.Body, sources);
        }

        DiagnosticLocation At(DefinitionSource s) => new(s.PackageId, s.Revision, s.File, s.Pointer, id);
        void Conflict(string message)
        {
            diagnostics.Add(Diagnostic.Create(
                DiagnosticCodes.RefDuplicateDefinition,
                message,
                At(sources[0]),
                sources.Skip(1).Select(s => new RelatedLocation("conflicts_with", At(s))).ToList()));

            // Retained for SFC-REF-003. Sorted, so that the order of installation, discovery and files never shows in a finding.
            contested.Add(new ContestedIdentifier(
                id,
                [.. sources.OrderBy(s => s.PackageId, StringComparer.Ordinal).ThenBy(s => s.Revision).ThenBy(s => s.File, StringComparer.Ordinal).ThenBy(s => s.Pointer, StringComparer.Ordinal)]));
        }

        if (list.Select(c => c.Definition.Kind).Distinct(StringComparer.Ordinal).Count() > 1)
        {
            Conflict($"Identifier '{id}' is used for definitions of different kinds ({string.Join(", ", list.Select(c => c.Definition.Kind).Distinct().Order(StringComparer.Ordinal))}).");
            return null;
        }

        if (!rules.TryGet(first.Definition.Kind, out var rule))
        {
            Conflict($"Identifier '{id}' is defined {list.Count} times and no typed merge rule exists for kind '{first.Definition.Kind}'. Last-file-wins is never used.");
            return null;
        }

        for (var i = 1; i < list.Count; i++)
        {
            var earlier = list[i - 1].Package.Manifest;
            var later = list[i].Package.Manifest;
            if (earlier.PackageId.Value == later.PackageId.Value || !resolution.DependsOn(later.PackageId, earlier.PackageId))
            {
                Conflict($"Definitions of '{id}' in '{earlier.PackageId}' and '{later.PackageId}' are not ordered by a declared dependency, so no merge order exists.");
                return null;
            }
        }

        var body = first.Definition.Body;
        for (var i = 1; i < list.Count; i++)
        {
            var outcome = rule.Merge(id, body, list[i].Definition);
            foreach (var diagnostic in outcome.Diagnostics)
            {
                diagnostics.Add(diagnostic);
            }

            if (outcome.Body is null)
            {
                return null;
            }

            body = outcome.Body;
        }

        return new ResolvedDefinition(first.Definition.Id, first.Definition.Kind, body, sources);
    }
}
