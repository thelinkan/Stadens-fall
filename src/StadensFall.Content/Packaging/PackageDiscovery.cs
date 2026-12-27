using StadensFall.Content.Diagnostics;

namespace StadensFall.Content.Packaging;

/// <summary>A package root found below a content directory: its relative directory and a source rooted there.</summary>
public sealed record DiscoveredPackage(string Directory, IPackageSource Source);

/// <summary>
/// Discovery of package roots (content contracts section 1, rules 1 to 3). A package root is a directory that holds a file named exactly
/// <c>manifest.json</c>. Directory names carry no meaning. A <c>manifest.json</c> below another package root is <c>SFC-FILE-010</c>.
/// The result never depends on enumeration order.
/// </summary>
public static class PackageDiscovery
{
    public const string ManifestFileName = "manifest.json";

    public static (IReadOnlyList<DiscoveredPackage> Packages, IReadOnlyList<Diagnostic> Diagnostics) Discover(IPackageSource contentRoot)
    {
        var directories = contentRoot.ListFiles()
            .Where(e => !e.IsLink && (e.Path == ManifestFileName || e.Path.EndsWith("/" + ManifestFileName, StringComparison.Ordinal)))
            .Select(e => e.Path.Length == ManifestFileName.Length ? string.Empty : e.Path[..^(ManifestFileName.Length + 1)])
            .Order(StringComparer.Ordinal)
            .ToList();

        var packages = new List<DiscoveredPackage>();
        var diagnostics = new List<Diagnostic>();
        var roots = new List<string>();
        foreach (var directory in directories)
        {
            var currentRoot = roots.Find(root => IsInside(directory, root));
            if (currentRoot is not null)
            {
                diagnostics.Add(Diagnostic.Create(
                    DiagnosticCodes.FileMissingManifestOrNestedRoot,
                    $"'{directory}/{ManifestFileName}' is below the package root '{currentRoot}'. Package roots must not be nested.",
                    new DiagnosticLocation(File: directory + "/" + ManifestFileName),
                    [new RelatedLocation("nested_in", new DiagnosticLocation(File: currentRoot.Length == 0 ? ManifestFileName : currentRoot + "/" + ManifestFileName))]));
                continue;
            }

            roots.Add(directory);
            packages.Add(new DiscoveredPackage(directory, directory.Length == 0 ? contentRoot : new SubTreePackageSource(contentRoot, directory)));
        }

        return (packages, diagnostics);
    }

    private static bool IsInside(string directory, string root) =>
        root.Length == 0 || directory.StartsWith(root + "/", StringComparison.Ordinal);
}
