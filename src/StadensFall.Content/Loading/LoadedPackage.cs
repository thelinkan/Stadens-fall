using System.Collections.Immutable;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Core.Identity;

namespace StadensFall.Content.Loading;

/// <summary>
/// One definition of a definition file: <c>kind</c>, authored <c>id</c> and the whole object, found at <c>/definitions/&lt;Index&gt;</c>.
/// Moving a definition between files never changes its identity (contracts section 1 rule 6, R17.7).
/// </summary>
public sealed record LoadedDefinition(string Kind, AuthoredId Id, string File, int Index, ContentJsonObject Body)
{
    public string Pointer => "/definitions/" + Index;
}

/// <summary>A parsed and schema-checked definition file and the entry point it was found under.</summary>
public sealed record DefinitionDocument(string File, string EntryPoint, IReadOnlyList<LoadedDefinition> Definitions);

/// <summary>A resource file that passed the checks of contracts rule 7 (the content is read on demand through the package source).</summary>
public sealed record ResourceFile(string Path, long Length, string Sha256);

/// <summary>A package that loaded without errors. Definitions are sorted by (id, file, index), so their order never depends on file order.</summary>
public sealed class LoadedPackage
{
    internal LoadedPackage(PackageManifest manifest, IReadOnlyList<DefinitionDocument> documents, IReadOnlyList<ResourceFile> resources, IPackageSource source)
    {
        // Immutable copies: a caller must not be able to cast an exposed collection back to a list and change the verified, sorted content
        // (M01 post-gate review, 2026-12-30).
        Manifest = manifest;
        Documents = documents.Select(d => d with { Definitions = d.Definitions.ToImmutableArray() }).ToImmutableArray();
        Resources = resources.ToImmutableArray();
        Source = source;
        Definitions = Documents.SelectMany(d => d.Definitions)
            .OrderBy(d => d.Id.Value, StringComparer.Ordinal)
            .ThenBy(d => d.File, StringComparer.Ordinal)
            .ThenBy(d => d.Index)
            .ToImmutableArray();
    }

    public PackageManifest Manifest { get; }

    public IReadOnlyList<DefinitionDocument> Documents { get; }

    public IReadOnlyList<LoadedDefinition> Definitions { get; }

    public IReadOnlyList<ResourceFile> Resources { get; }

    public IPackageSource Source { get; }
}

/// <summary>The outcome of loading a package. <see cref="Package"/> is null when any error was reported.</summary>
public sealed class PackageLoadResult
{
    internal PackageLoadResult(LoadedPackage? package, IReadOnlyList<Diagnostic> diagnostics, IReadOnlyDictionary<string, int>? dropped = null)
    {
        Package = package;
        Diagnostics = diagnostics;
        Dropped = dropped ?? new Dictionary<string, int>();
    }

    /// <summary>Diagnostics of this load that were not kept because of the per-code cap (contracts 9.3).</summary>
    public IReadOnlyDictionary<string, int> Dropped { get; }

    public LoadedPackage? Package { get; }

    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public bool Succeeded => Package is not null;
}
