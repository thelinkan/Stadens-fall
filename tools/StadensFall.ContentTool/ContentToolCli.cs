using StadensFall.Content.Diagnostics;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;

namespace StadensFall.ContentTool;

/// <summary>
/// The command line of the content authoring tool. <c>pack &lt;package-directory&gt;</c> rewrites the package to canonical form and recomputes
/// <c>integrity</c> (exit 0, or 1 when the package cannot be made canonical). <c>check &lt;package-directory&gt;</c> changes nothing and exits 1 when
/// <c>pack</c> would change a file (the package is not canonical, or its integrity data is stale), or when it cannot be made canonical.
/// Exit code 2 is a usage error. All logic is <see cref="PackageCanonicaliser"/>. This class only reads and writes files.
/// </summary>
public static class ContentToolCli
{
    public const string Usage = "usage: StadensFall.ContentTool (pack|check) <package-directory>";

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length != 2 || args[0] is not ("pack" or "check"))
        {
            error.WriteLine(Usage);
            return 2;
        }

        var write = args[0] == "pack";
        if (!Directory.Exists(args[1]))
        {
            error.WriteLine($"Package directory '{args[1]}' does not exist.");
            return 2;
        }

        var root = Path.GetFullPath(args[1]);
        var result = new PackageCanonicaliser(new CorvusSchemaValidator(SchemaCatalogue.FromEmbedded(1)))
            .Canonicalise(new DirectoryPackageSource(root));
        foreach (var diagnostic in result.Diagnostics)
        {
            error.WriteLine($"{diagnostic.Code} {diagnostic.Severity} {diagnostic.Subject.File}{diagnostic.Subject.Pointer}: {diagnostic.Message}");
        }

        if (!result.Succeeded)
        {
            error.WriteLine("The package cannot be made canonical. Nothing was written.");
            return 1;
        }

        if (!write)
        {
            foreach (var path in result.ChangedPaths)
            {
                output.WriteLine($"not canonical: {path}");
            }

            output.WriteLine(result.ChangedPaths.Count == 0 ? "check: the package is canonical." : $"check: {result.ChangedPaths.Count} file(s) would change. Run pack.");
            return result.ChangedPaths.Count == 0 ? 0 : 1;
        }

        foreach (var path in result.ChangedPaths)
        {
            var full = Path.GetFullPath(Path.Combine(root, path));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, result.Files[path]);
            output.WriteLine($"wrote: {path}");
        }

        output.WriteLine($"pack: {result.ChangedPaths.Count} file(s) written, {result.Files.Count} in the package.");
        return 0;
    }
}
