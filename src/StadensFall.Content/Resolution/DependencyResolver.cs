using StadensFall.Content.Diagnostics;
using StadensFall.Content.Manifest;
using StadensFall.Core.Identity;

namespace StadensFall.Content.Resolution;

/// <summary>The result of resolving a content set: packages in dependency order (dependencies first, ties by package id, ordinal) and diagnostics.</summary>
public sealed class DependencyResolution
{
    private readonly IReadOnlyDictionary<string, HashSet<string>> _closure;

    internal DependencyResolution(
        IReadOnlyList<PackageManifest> packages,
        IReadOnlyList<Diagnostic> diagnostics,
        IReadOnlyDictionary<string, HashSet<string>> closure,
        IReadOnlyDictionary<string, int>? dropped = null)
    {
        Packages = packages;
        Diagnostics = diagnostics;
        _closure = closure;
        Dropped = dropped ?? new Dictionary<string, int>();
    }

    /// <summary>Diagnostics of this layer that were not kept because of the per-code cap (contracts 9.3).</summary>
    public IReadOnlyDictionary<string, int> Dropped { get; }

    public IReadOnlyList<PackageManifest> Packages { get; }

    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public bool Succeeded => Diagnostics.All(d => d.Severity != DiagnosticSeverity.Error);

    /// <summary>True when <paramref name="package"/> depends on <paramref name="dependency"/> directly or through other chosen packages.</summary>
    public bool DependsOn(AuthoredId package, AuthoredId dependency) => _closure.TryGetValue(package.Value, out var set) && set.Contains(dependency.Value);
}

/// <summary>
/// Resolution of a content set from the installed manifests (content contracts sections 2.4 and 4.3, requirement R17.4). Each package id resolves to exactly
/// one revision: the highest installed revision that satisfies every constraint placed on it by the packages in the closure. A revision <c>r</c>
/// satisfies <c>min_revision m</c> (and <c>max_revision</c>) when <c>r &gt;= m</c>, <c>r &lt;= max</c> and <c>r.backward_compatible_since &lt;= m</c>:
/// a newer revision is never assumed to be compatible. The result does not depend on the order of the input or on discovery order.
/// </summary>
public static class DependencyResolver
{
    private const int MaxIterations = 32;

    public static DependencyResolution Resolve(IEnumerable<PackageManifest> installed, IEnumerable<AuthoredId> roots)
    {
        var diagnostics = new DiagnosticCollector();
        var byId = Index(installed, diagnostics);
        var rootIds = roots.Select(r => r.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

        var chosen = new Dictionary<string, PackageManifest>(StringComparer.Ordinal);
        var stable = false;
        for (var iteration = 0; iteration < MaxIterations && !stable; iteration++)
        {
            var included = Closure(rootIds, chosen, byId);
            var next = new Dictionary<string, PackageManifest>(StringComparer.Ordinal);
            var nextConstraints = ConstraintsOf(included, chosen, byId);
            foreach (var id in included.Order(StringComparer.Ordinal))
            {
                nextConstraints.TryGetValue(id, out var list);
                var pick = Pick(byId.GetValueOrDefault(id), list ?? []);
                if (pick is not null)
                {
                    next[id] = pick;
                }
            }

            stable = SameChoice(chosen, next) && SameClosure(included, Closure(rootIds, next, byId));
            chosen = next;
        }

        if (!stable)
        {
            diagnostics.Add(Diagnostic.Create(
                DiagnosticCodes.DepConflictingConstraints,
                $"Dependency resolution did not stabilise after {MaxIterations} iterations. Packages: {string.Join(", ", rootIds)}."));
        }

        var finalIncluded = Closure(rootIds, chosen, byId);
        ReportUnresolved(finalIncluded, chosen, byId, ConstraintsOf(finalIncluded, chosen, byId), rootIds, diagnostics);
        var order = Order(chosen, finalIncluded, byId, diagnostics);
        var closure = TransitiveClosure(chosen);
        if (!stable)
        {
            // The choice oscillates, so the packages left in `chosen` depend on where the iteration stopped. Nothing from it is offered as a resolution (contracts 4.3).
            order = [];
            closure = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        }

        return new DependencyResolution(order, diagnostics.ToSortedList(), closure, new Dictionary<string, int>(diagnostics.Dropped));
    }

    /// <summary>True when the installed revision satisfies the constraint (contracts 4.3).</summary>
    public static bool Satisfies(PackageManifest candidate, int minRevision, int? maxRevision) =>
        candidate.Revision >= minRevision
        && (maxRevision is null || candidate.Revision <= maxRevision.Value)
        && candidate.BackwardCompatibleSince <= minRevision;

    private sealed record Constraint(PackageManifest Requirer, int DependencyIndex, PackageDependency Dependency);

    private static Dictionary<string, List<PackageManifest>> Index(IEnumerable<PackageManifest> installed, DiagnosticCollector diagnostics)
    {
        var result = new Dictionary<string, List<PackageManifest>>(StringComparer.Ordinal);
        foreach (var group in installed.GroupBy(m => (Id: m.PackageId.Value, m.Revision)).OrderBy(g => g.Key.Id, StringComparer.Ordinal).ThenBy(g => g.Key.Revision))
        {
            var variants = group.OrderBy(m => m.Integrity.PackageDigest, StringComparer.Ordinal).ToList();
            var distinctDigests = variants.Select(m => m.Integrity.PackageDigest).Distinct(StringComparer.Ordinal).ToList();
            if (variants.Count > 1)
            {
                var where = new DiagnosticLocation(group.Key.Id, group.Key.Revision, PackageManifestFile);
                diagnostics.Add(Diagnostic.Create(
                    distinctDigests.Count > 1 ? DiagnosticCodes.DepDigestMismatch : DiagnosticCodes.RefDuplicateDefinition,
                    distinctDigests.Count > 1
                        ? $"Package '{group.Key.Id}' revision {group.Key.Revision} is installed with different digests ({string.Join(", ", distinctDigests)}). A revision is immutable."
                        : $"Package '{group.Key.Id}' revision {group.Key.Revision} is installed {variants.Count} times.",
                    where));
                if (distinctDigests.Count > 1)
                {
                    continue; // neither copy can be trusted: the package revision is unavailable
                }
            }

            if (!result.TryGetValue(group.Key.Id, out var list))
            {
                result[group.Key.Id] = list = [];
            }

            list.Add(variants[0]);
        }

        return result;
    }

    private const string PackageManifestFile = "manifest.json";

    private static HashSet<string> Closure(
        IReadOnlyList<string> roots,
        IReadOnlyDictionary<string, PackageManifest> chosen,
        IReadOnlyDictionary<string, List<PackageManifest>> byId)
    {
        var included = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>(roots);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!included.Add(id) || !chosen.TryGetValue(id, out var manifest))
            {
                continue;
            }

            foreach (var dependency in manifest.Dependencies)
            {
                if (!dependency.Optional || OptionalIsInstalled(dependency, byId))
                {
                    queue.Enqueue(dependency.Package.Value);
                }
            }
        }

        return included;
    }

    private static bool OptionalIsInstalled(PackageDependency dependency, IReadOnlyDictionary<string, List<PackageManifest>> byId) =>
        byId.TryGetValue(dependency.Package.Value, out var list) && list.Any(c => Satisfies(c, dependency.MinRevision, dependency.MaxRevision));

    private static Dictionary<string, List<Constraint>> ConstraintsOf(
        HashSet<string> included,
        IReadOnlyDictionary<string, PackageManifest> chosen,
        IReadOnlyDictionary<string, List<PackageManifest>> byId)
    {
        var result = new Dictionary<string, List<Constraint>>(StringComparer.Ordinal);
        foreach (var id in included.Order(StringComparer.Ordinal))
        {
            if (!chosen.TryGetValue(id, out var requirer))
            {
                continue;
            }

            for (var i = 0; i < requirer.Dependencies.Count; i++)
            {
                var dependency = requirer.Dependencies[i];
                if (dependency.Optional && !OptionalIsInstalled(dependency, byId))
                {
                    continue;
                }

                var target = dependency.Package.Value;
                if (!result.TryGetValue(target, out var list))
                {
                    result[target] = list = [];
                }

                list.Add(new Constraint(requirer, i, dependency));
            }
        }

        return result;
    }

    private static PackageManifest? Pick(List<PackageManifest>? candidates, List<Constraint> constraints) =>
        candidates?
            .Where(c => constraints.All(k => Satisfies(c, k.Dependency.MinRevision, k.Dependency.MaxRevision)))
            .MaxBy(c => c.Revision);

    private static bool SameChoice(IReadOnlyDictionary<string, PackageManifest> a, IReadOnlyDictionary<string, PackageManifest> b) =>
        a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var other) && other.Revision == p.Value.Revision);

    private static bool SameClosure(HashSet<string> a, HashSet<string> b) => a.SetEquals(b);

    private static void ReportUnresolved(
        HashSet<string> included,
        Dictionary<string, PackageManifest> chosen,
        Dictionary<string, List<PackageManifest>> byId,
        Dictionary<string, List<Constraint>> constraints,
        IReadOnlyList<string> rootIds,
        DiagnosticCollector diagnostics)
    {
        foreach (var id in included.Order(StringComparer.Ordinal).Where(i => !chosen.ContainsKey(i)))
        {
            constraints.TryGetValue(id, out var list);
            list ??= [];
            var requirers = list.OrderBy(k => k.Requirer.PackageId.Value, StringComparer.Ordinal).ToList();
            var first = requirers.FirstOrDefault();
            var subject = first is null
                ? new DiagnosticLocation(id)
                : new DiagnosticLocation(first.Requirer.PackageId.Value, first.Requirer.Revision, PackageManifestFile, $"/dependencies/{first.DependencyIndex}");
            var related = requirers.Skip(1)
                .Select(k => new RelatedLocation("also_required_by", new DiagnosticLocation(k.Requirer.PackageId.Value, k.Requirer.Revision, PackageManifestFile, $"/dependencies/{k.DependencyIndex}")))
                .ToList();
            var describe = string.Join("; ", requirers.Select(k => $"{k.Requirer.PackageId} r{k.Requirer.Revision} needs {Range(k.Dependency)}"));

            if (!byId.TryGetValue(id, out var installed) || installed.Count == 0)
            {
                diagnostics.Add(Diagnostic.Create(
                    DiagnosticCodes.DepMissing,
                    rootIds.Contains(id, StringComparer.Ordinal) && requirers.Count == 0
                        ? $"Package '{id}' is not installed."
                        : $"Required package '{id}' is not installed ({describe}).",
                    subject,
                    related));
                continue;
            }

            var revisions = string.Join(", ", installed.Select(m => $"r{m.Revision} (compatible since r{m.BackwardCompatibleSince})").Order(StringComparer.Ordinal));
            diagnostics.Add(Diagnostic.Create(
                requirers.Count > 1 ? DiagnosticCodes.DepConflictingConstraints : DiagnosticCodes.DepNoSatisfyingRevision,
                requirers.Count > 1
                    ? $"The constraints on package '{id}' conflict, no installed revision satisfies all of them: {describe}. Installed: {revisions}."
                    : $"No installed revision of package '{id}' satisfies the constraint ({describe}). Installed: {revisions}. A newer revision is accepted only if it declares compatibility.",
                subject,
                related));
        }
    }

    private static List<PackageManifest> Order(
        Dictionary<string, PackageManifest> chosen,
        HashSet<string> included,
        IReadOnlyDictionary<string, List<PackageManifest>> byId,
        DiagnosticCollector diagnostics)
    {
        var nodes = included.Where(chosen.ContainsKey).ToList();

        // An optional dependency that no installed revision satisfies is ignored (contracts 2.2), so it is no edge: it cannot make a cycle (task 2.17).
        var edges = nodes.ToDictionary(
            n => n,
            n => chosen[n].Dependencies.Where(d => !d.Optional || OptionalIsInstalled(d, byId)).Select(d => d.Package.Value).Where(nodes.Contains).Distinct(StringComparer.Ordinal).ToList(),
            StringComparer.Ordinal);

        var remaining = nodes.ToHashSet(StringComparer.Ordinal);
        var ordered = new List<PackageManifest>();
        while (remaining.Count > 0)
        {
            var ready = remaining.Where(n => edges[n].All(e => !remaining.Contains(e))).Order(StringComparer.Ordinal).ToList();
            if (ready.Count == 0)
            {
                var cyclic = FindCycleMembers(remaining, edges);
                diagnostics.Add(Diagnostic.Create(
                    DiagnosticCodes.DepCycle,
                    $"Dependency cycle among packages: {string.Join(" -> ", cyclic)} -> {cyclic[0]}.",
                    new DiagnosticLocation(chosen[cyclic[0]].PackageId.Value, chosen[cyclic[0]].Revision, PackageManifestFile, "/dependencies"),
                    cyclic.Skip(1).Select(c => new RelatedLocation("in_cycle", new DiagnosticLocation(c, chosen[c].Revision, PackageManifestFile, "/dependencies"))).ToList()));
                return [];
            }

            foreach (var id in ready)
            {
                ordered.Add(chosen[id]);
                remaining.Remove(id);
            }
        }

        return ordered;
    }

    // Walks from the smallest remaining id along the smallest remaining dependency until an id repeats, then returns that cycle starting at its smallest member.
    private static List<string> FindCycleMembers(HashSet<string> remaining, Dictionary<string, List<string>> edges)
    {
        var path = new List<string>();
        var current = remaining.Where(n => edges[n].Any(remaining.Contains)).Order(StringComparer.Ordinal).First();
        while (!path.Contains(current, StringComparer.Ordinal))
        {
            path.Add(current);
            current = edges[current].Where(remaining.Contains).Order(StringComparer.Ordinal).First();
        }

        var cycle = path.Skip(path.IndexOf(current)).ToList();
        var smallest = cycle.Min(StringComparer.Ordinal)!;
        var start = cycle.IndexOf(smallest);
        return [.. cycle.Skip(start), .. cycle.Take(start)];
    }

    // Follows only applied dependencies (task 2.17, Owner decision 8): a dependency whose target was actually chosen, and, for an optional one, whose chosen
    // revision satisfies it. A dependency that is missing, unresolved or an optional one that is not satisfied establishes no precedence (the same edges as Order).
    private static Dictionary<string, HashSet<string>> TransitiveClosure(Dictionary<string, PackageManifest> chosen)
    {
        static IEnumerable<string> Applied(PackageManifest manifest, Dictionary<string, PackageManifest> chosen) =>
            manifest.Dependencies
                .Where(d => chosen.TryGetValue(d.Package.Value, out var target) && (!d.Optional || Satisfies(target, d.MinRevision, d.MaxRevision)))
                .Select(d => d.Package.Value);

        var result = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var id in chosen.Keys)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var stack = new Stack<string>(Applied(chosen[id], chosen));
            while (stack.Count > 0)
            {
                var next = stack.Pop();
                if (seen.Add(next))
                {
                    foreach (var dependency in Applied(chosen[next], chosen))
                    {
                        stack.Push(dependency);
                    }
                }
            }

            result[id] = seen;
        }

        return result;
    }

    private static string Range(PackageDependency dependency) =>
        dependency.MaxRevision is { } max ? $"revision {dependency.MinRevision} to {max}" : $"revision >= {dependency.MinRevision}";
}
