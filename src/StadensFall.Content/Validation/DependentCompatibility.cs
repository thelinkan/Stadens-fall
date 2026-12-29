using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Resolution;

namespace StadensFall.Content.Validation;

/// <summary>
/// The second half of the verification of a compatibility promise (contracts 4.3, task 2.9): a published dependent that the declared dependency range admits
/// must still validate against the newer revision that it admits. The evaluation is independent of the resolver's selection. For every installed revision D of
/// a package and every dependency of D on a package P, every installed revision r of P with <c>r &gt; min_revision</c> that satisfies the declared range
/// (<see cref="DependencyResolver.Satisfies"/>: within <c>max_revision</c>, and r promises compatibility with <c>min_revision</c> through
/// <c>backward_compatible_since</c>) is a claim, and D is validated against r. A revision that the declared range excludes, or that makes no promise, makes
/// no claim and is not evaluated: the declared ranges are respected. The following are <b>not</b> reasons to skip the claim, so an incompatible dependent
/// cannot pass because the resolver did not select it or r:
/// <list type="bullet">
/// <item>D was not chosen (an older revision of its package).</item>
/// <item>r was not chosen (a still newer revision exists).</item>
/// <item>D has another dependency that no installed revision satisfies. That dependency is left out of the trial closure.</item>
/// </list>
/// Only the pair in which both D and r were chosen is skipped, because the reference layer already checked it. A finding is reported only when it is new
/// relative to the same dependent validated against the oldest installed revision that its range admits (the baseline), so that an existing defect of D is
/// not blamed on r. Each finding is <c>SFC-DEP-009</c> and names both packages and revisions.
/// </summary>
internal static class DependentCompatibility
{
    public static void Check(
        IReadOnlyList<LoadedPackage> loaded,
        IReadOnlyList<LoadedPackage> chosen,
        AnnotationChecker annotations,
        MergeRuleRegistry mergeRules,
        int capPerCode,
        DiagnosticCollector sink)
    {
        foreach (var dependent in loaded)
        {
            foreach (var dependency in dependent.Manifest.Dependencies)
            {
                var admitted = loaded
                    .Where(p => p.Manifest.PackageId == dependency.Package
                        && p.Manifest.Revision > dependency.MinRevision
                        && DependencyResolver.Satisfies(p.Manifest, dependency.MinRevision, dependency.MaxRevision))
                    .OrderBy(p => p.Manifest.Revision)
                    .ToList();
                foreach (var target in admitted)
                {
                    if (chosen.Contains(dependent) && chosen.Contains(target))
                    {
                        continue;
                    }

                    var failures = Trial(loaded, dependent, dependency, target, annotations, mergeRules, capPerCode);
                    if (failures is null || failures.Count == 0)
                    {
                        continue;
                    }

                    var baseline = loaded
                        .Where(p => p.Manifest.PackageId == dependency.Package && p.Manifest.Revision < target.Manifest.Revision
                            && DependencyResolver.Satisfies(p.Manifest, dependency.MinRevision, dependency.MaxRevision))
                        .OrderBy(p => p.Manifest.Revision)
                        .FirstOrDefault();
                    var existing = baseline is null
                        ? []
                        : (Trial(loaded, dependent, dependency, baseline, annotations, mergeRules, capPerCode) ?? []).Select(Key).ToHashSet(StringComparer.Ordinal);

                    foreach (var failure in failures.Where(f => !existing.Contains(Key(f))))
                    {
                        sink.Add(Diagnostic.Create(
                            DiagnosticCodes.DepCompatibilityNotVerified,
                            $"Package '{dependent.Manifest.PackageId}' revision {dependent.Manifest.Revision} depends on '{target.Manifest.PackageId}' (revision {Range(dependency)}), and revision {target.Manifest.Revision} of '{target.Manifest.PackageId}' declares compatibility since revision {target.Manifest.BackwardCompatibleSince}, so the dependent accepts it. It no longer validates against it: {failure.Message}",
                            failure.Subject,
                            [new RelatedLocation("accepted_revision", new DiagnosticLocation(target.Manifest.PackageId.Value, target.Manifest.Revision, "manifest.json", "/backward_compatible_since"))],
                            "A revision that declares backward compatibility must keep what its published dependents use (contracts 4.3)."));
                    }
                }
            }
        }
    }

    private static string Key(Diagnostic d) => $"{d.Code}|{d.Subject.PackageId}|{d.Subject.Revision}|{d.Subject.File}|{d.Subject.Pointer}";

    private static string Range(PackageDependency dependency) =>
        dependency.MaxRevision is { } max ? $"{dependency.MinRevision} to {max}" : $">= {dependency.MinRevision}";

    // Validates the dependent against exactly one revision of the dependency's package. Null when no trial closure exists, for example when the target
    // revision's own dependencies cannot be satisfied or the packages form a cycle: that revision cannot be used by anything, and the loader reports it.
    private static List<Diagnostic>? Trial(
        IReadOnlyList<LoadedPackage> loaded,
        LoadedPackage dependent,
        PackageDependency dependency,
        LoadedPackage target,
        AnnotationChecker annotations,
        MergeRuleRegistry mergeRules,
        int capPerCode)
    {
        // The dependent as the trial sees it: only the dependencies that some installed revision can satisfy, so that an unrelated unsatisfiable
        // dependency does not exclude it from the trial.
        var satisfiable = dependent.Manifest.Dependencies
            .Where(d => d.Package == dependency.Package
                || loaded.Any(p => p.Manifest.PackageId == d.Package && DependencyResolver.Satisfies(p.Manifest, d.MinRevision, d.MaxRevision)))
            .ToList();
        var asTrial = dependent.Manifest with { Dependencies = satisfiable };

        var manifests = loaded.Select(p => p.Manifest)
            .Where(m => m.PackageId != dependent.Manifest.PackageId)
            .Where(m => m.PackageId != dependency.Package || m.Revision == target.Manifest.Revision)
            .Append(asTrial)
            .ToList();
        var resolution = DependencyResolver.Resolve(manifests, [dependent.Manifest.PackageId]);
        if (!resolution.Succeeded)
        {
            return null;
        }

        var closure = loaded
            .Where(p => resolution.Packages.Any(m => m.PackageId == p.Manifest.PackageId && m.Revision == p.Manifest.Revision))
            .DistinctBy(p => (p.Manifest.PackageId.Value, p.Manifest.Revision))
            .ToList();
        var content = DefinitionMerger.Merge(resolution, closure, mergeRules);
        var trial = new DiagnosticCollector(capPerCode);
        annotations.Check(dependent, new ReferenceContext(content, resolution), trial);
        // A revision that defines an identifier that the dependent's closure already defines makes the dependent's references to it ambiguous
        // (SFC-REF-003), which is as much a break of the promise as a missing or retyped target.
        return [.. trial.ToSortedList().Where(d => d.Code is DiagnosticCodes.RefMissing or DiagnosticCodes.RefWrongKind or DiagnosticCodes.RefAmbiguous)];
    }
}
