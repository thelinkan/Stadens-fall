using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Resolution;
using StadensFall.Core.Identity;
using StadensFall.Core.World;

namespace StadensFall.Content.Locking;

/// <summary>
/// The only way a consumer resolves content during a Case (requirements R22.2 and R52.1, design D6). Every answer comes from the exact revisions of one
/// <see cref="ContentLock"/>: there is no accessor for "the newest installed revision", and content installed, corrected or removed after the lock was taken
/// has no effect. An instance exists only for a lock whose exact closure was validated (<c>ContentValidator.ValidateLocked</c>).
/// </summary>
public interface IContentResolver
{
    /// <summary>The lock that every answer is resolved against.</summary>
    ContentLock Lock { get; }

    /// <summary>The validated packages of the lock in dependency order (dependencies first), at their locked revisions.</summary>
    IReadOnlyList<LoadedPackage> Packages { get; }

    /// <summary>The package at its locked revision, or <c>null</c> when the lock does not contain the package. Never another revision.</summary>
    LoadedPackage? Package(AuthoredId id);

    /// <summary>The definition of an identifier merged over the locked packages (contracts 2.4), or <c>null</c> when the locked content does not define it.</summary>
    ResolvedDefinition? Definition(AuthoredId id);

    /// <summary>The historical availability of the locked content (contracts 14). Built by <see cref="WorldView.Build"/> from the lock, the same path as every other availability query.</summary>
    WorldView World { get; }

    /// <summary>The resolved archive set recorded in the lock. The Police_Archive boundary (task 2.23) reads it from the lock and nowhere else.</summary>
    IReadOnlyList<LockedArchiveEntry> ArchiveEntries { get; }
}

internal sealed class LockedContentResolver : IContentResolver
{
    private readonly Dictionary<string, LoadedPackage> _packages;
    private readonly Dictionary<string, ResolvedDefinition> _definitions;

    public LockedContentResolver(ContentLock contentLock, IReadOnlyList<LoadedPackage> packages, ResolvedContentSet content, WorldView world)
    {
        Lock = contentLock;
        Packages = packages;
        World = world;
        _packages = packages.ToDictionary(p => p.Manifest.PackageId.Value, StringComparer.Ordinal);
        _definitions = content.Definitions.ToDictionary(d => d.Id.Value, StringComparer.Ordinal);
    }

    public ContentLock Lock { get; }

    public IReadOnlyList<LoadedPackage> Packages { get; }

    public WorldView World { get; }

    public IReadOnlyList<LockedArchiveEntry> ArchiveEntries => Lock.ArchiveEntries;

    public LoadedPackage? Package(AuthoredId id) => _packages.GetValueOrDefault(id.Value);

    public ResolvedDefinition? Definition(AuthoredId id) => _definitions.GetValueOrDefault(id.Value);
}

/// <summary>
/// The result of validating and opening a Content_Lock (<c>ContentValidator.ValidateLocked</c>). <see cref="Resolver"/> exists only when the exact locked closure
/// validated without an error: all or nothing for the locked set (contracts 6).
/// </summary>
public sealed class LockedContentResult
{
    internal LockedContentResult(IContentResolver? resolver, IReadOnlyList<Diagnostic> diagnostics, IReadOnlyList<Diagnostic> correctionNotices)
    {
        Resolver = resolver;
        Diagnostics = diagnostics;
        CorrectionNotices = correctionNotices;
    }

    /// <summary>The resolver of the lock, or <c>null</c> when the locked set is not usable.</summary>
    public IContentResolver? Resolver { get; }

    /// <summary>
    /// Every finding about the locked set: a locked revision that is not installed (<c>SFC-DEP-008</c>, never replaced), an installed revision with another digest
    /// (<c>SFC-DEP-007</c>), the errors of an installed locked revision that does not load, and the diagnostics of validating exactly the locked closure. It never
    /// contains a finding about installed content outside the lock.
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>
    /// Findings about installed corrections of locked content (<c>SFC-HIST-007</c>, R20.6): a newer revision that declares itself compatible with a locked mystery revision
    /// and changes a locked deadline. They do not make the lock unusable: the locked revision and its deadline are kept and the correction is not applied.
    /// </summary>
    public IReadOnlyList<Diagnostic> CorrectionNotices { get; }

    public bool Succeeded => Resolver is not null;
}
