using StadensFall.Content.Diagnostics;
using StadensFall.Content.Packaging;
using StadensFall.Content.Validation;
using StadensFall.Core.Identity;
using StadensFall.Core.World;

namespace StadensFall.Content.Locking;

/// <summary>The outcome of creating a Content_Lock: the lock, or the diagnostics that prevented it. There is never a partial lock.</summary>
public sealed class ContentLockResult
{
    internal ContentLockResult(ContentLock? contentLock, IReadOnlyList<Diagnostic> diagnostics)
    {
        Lock = contentLock;
        Diagnostics = diagnostics;
    }

    public ContentLock? Lock { get; }

    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public bool Succeeded => Lock is not null;
}

/// <summary>
/// What the lock of one Case is made of (Owner decisions 1, 3 and 4 of round 2 of task 2.18): the active mystery and its package, the campaign package that sequences it,
/// and any further roots that the Case selects explicitly. The lock holds these and their dependency closure, and nothing else.
/// </summary>
/// <param name="Mystery">The active mystery.</param>
/// <param name="MysteryPackage">The package that defines it.</param>
/// <param name="CampaignPackage">The campaign package whose sequence has an entry for the mystery.</param>
public sealed record ContentLockRequest(AuthoredId Mystery, AuthoredId MysteryPackage, AuthoredId CampaignPackage)
{
    /// <summary>The exact campaign revision to lock (for example the revision a career holds or has just adopted). When <c>null</c>, the highest installed revision.</summary>
    public int? CampaignRevision { get; init; }

    /// <summary>The exact revision of the mystery package to lock. When <c>null</c>, the highest installed revision that the campaign entry supports and that resolution accepts.</summary>
    public int? MysteryRevision { get; init; }

    /// <summary>Further packages that the Case selects explicitly (for example a town package), each locked with its dependency closure.</summary>
    public IReadOnlyList<AuthoredId> AdditionalRoots { get; init; } = [];
}

/// <summary>
/// Creates a <see cref="ContentLock"/> (requirement R22.1, contracts 4.6, task 2.18). Creation is <b>closure-scoped</b> (Owner decision 3 of round 2): it selects the campaign
/// revision, the active mystery's package revision (only among the revisions that the campaign entry supports) and the explicitly selected roots, resolves their dependency
/// closure by contracts 4.3, records the exact revisions and the applied dependency edges, and then validates exactly the selected closure with
/// <see cref="ContentValidator.ValidateLocked"/>, so creation and later use apply the same checks with the same isolation. An invalid package outside the closure never
/// prevents creation. Invalid content inside it does: a package of the closure that does not load, a closure that does not resolve (including one that does not stabilise,
/// <c>SFC-DEP-003</c>), a campaign without an entry for the mystery, an invalid active mystery or any error of the locked validation. The lock is created only from the usable
/// packages of that validation, never from candidates (Property 29). The global, all-or-nothing validation of the installed set is <see cref="ContentValidator.Validate"/>
/// and is unchanged.
/// </summary>
public static class ContentLockFactory
{
    /// <param name="validator">The validator, whose civil-time rules give the temporal policy and TZDB versions that the lock records (contracts 7.9).</param>
    /// <param name="installed">Every installed package source.</param>
    /// <param name="request">The case roots.</param>
    /// <param name="generatorVersion">Opaque until task 4.9. <c>null</c> records that no generator is defined.</param>
    /// <param name="inputs">Opaque until task 4.9.</param>
    /// <param name="archiveEntries">The resolved archive set of the Case (task 2.23), produced by <c>ArchiveSetResolver.Resolve</c> in Core for the mystery of <paramref name="request"/>; a set for another Case throws <see cref="ArgumentException"/>. <c>null</c> records an empty set.</param>
    public static ContentLockResult Create(
        ContentValidator validator,
        IEnumerable<IPackageSource> installed,
        ContentLockRequest request,
        string? generatorVersion = null,
        IEnumerable<GenerationInput>? inputs = null,
        ResolvedArchiveSet? archiveEntries = null)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(installed);
        ArgumentNullException.ThrowIfNull(request);

        // The mystery of the request is the Case identity of the lock (Owner decision 7, 2026-12-30). A set that was resolved for another Case is refused before anything is created.
        if (archiveEntries is not null && archiveEntries.ForCase != request.Mystery)
        {
            throw new ArgumentException($"The archive set was resolved for '{archiveEntries.ForCase}', not for the mystery '{request.Mystery}' of the lock.", nameof(archiveEntries));
        }

        return validator.CreateLock(installed, request, generatorVersion, inputs, archiveEntries);
    }
}
