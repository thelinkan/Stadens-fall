using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.Core.World;

namespace StadensFall.Core.Archive;

/// <summary>
/// The Police_Archive retrieval boundary (requirements R28.1 to R28.17, design section 7). It is read-only. Every call computes the set of entries that the Player may
/// see at that moment, from the <see cref="ContentLock"/>, the career timeline, the current world time and the Player's present permissions. Only then is anything
/// matched or opened (filter before retrieval, R28.1). Nothing is cached between calls (R28.15), and an entry that is not permitted contributes nothing: no content, no
/// title, no count and no placeholder (R28.15).
/// </summary>
public interface IPoliceArchive
{
    /// <summary>Searches the permitted entries. The same input always gives the same result, and a change of time, permissions, lock or timeline affects only later calls.</summary>
    ArchiveSearchResult Search(ArchiveQuery query, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions);

    /// <summary>
    /// Opens a permitted entry as a view. An entry that does not exist, is not available in this Case or timeline, or is not authorised gives the same <c>null</c>, so a refusal
    /// reveals nothing. Opening acquires nothing (R28.3).
    /// </summary>
    ArchiveDocument? Open(ArchiveEntryId id, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions);
}

/// <summary>
/// Gives the content of an authored historical file by identifier <b>and digest</b>. A file is found only at the exact revision that a lock recorded: there is no accessor for
/// "the newest installed file", so a correction installed later cannot replace a locked file (R28.8, R28.9).
/// </summary>
public interface IArchiveContentSource
{
    AuthoredHistoricalFile? Find(AuthoredId id, string digest);
}

/// <summary>The locked entries whose exact content is not available. The archive does not open for a lock in this state (no substitution, as for package revisions, task 2.19).</summary>
public sealed class LockedArchiveContentMissingException : InvalidOperationException
{
    public LockedArchiveContentMissingException(IReadOnlyList<LockedArchiveEntry> missing)
        : base("Locked archive content is not installed: " + string.Join(", ", missing.Select(m => $"{m.Entry}@{m.Digest[..12]}")))
    {
        Missing = missing;
    }

    public IReadOnlyList<LockedArchiveEntry> Missing { get; }
}

/// <summary>
/// The Police_Archive over a content source (the in-memory <see cref="ArchiveContentStore"/> at M01). The archive holds no state of its own besides the source, which is
/// read per call.
/// </summary>
public sealed class PoliceArchive : IPoliceArchive
{
    private readonly IArchiveContentSource _content;

    public PoliceArchive(IArchiveContentSource content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _content = content;
    }

    /// <summary>
    /// The entries of the lock whose exact revision is not available from the content source. A host checks this when it opens a Case, so a missing locked revision is found
    /// there, as a missing locked package is. Search and open throw for such a lock.
    /// </summary>
    public IReadOnlyList<LockedArchiveEntry> MissingEntries(ContentLock contentLock)
    {
        ArgumentNullException.ThrowIfNull(contentLock);
        return [.. contentLock.ArchiveEntries.Where(e => _content.Find(e.Entry, e.Digest) is null)];
    }

    public ArchiveSearchResult Search(ArchiveQuery query, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions)
    {
        ArgumentNullException.ThrowIfNull(query);
        var permitted = Permitted(contentLock, timeline, now, permissions);
        var text = query.Text;
        var hits = permitted
            .Where(p => string.IsNullOrEmpty(text) || p.Title.Contains(text, StringComparison.OrdinalIgnoreCase))
            .Select(p => new ArchiveHit(p.Id, p.Title))
            .ToList();
        return new ArchiveSearchResult(hits);
    }

    public ArchiveDocument? Open(ArchiveEntryId id, ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions)
    {
        ArgumentNullException.ThrowIfNull(id);
        var found = Permitted(contentLock, timeline, now, permissions).FirstOrDefault(p => p.Id.Equals(id));
        return found is null ? null : new ArchiveDocument(found.Id, found.Title, found.Text, found.ContextText);
    }

    private sealed record Candidate(ArchiveEntryId Id, string Title, string Text, string? ContextText);

    /// <summary>
    /// The permitted set of one call (R28.1, R28.13): case visibility (the entry is in the locked set, or in the timeline), date visibility at <paramref name="now"/>, and access
    /// authorisation by <paramref name="permissions"/>. Computed from the inputs of the call only.
    /// </summary>
    private List<Candidate> Permitted(ContentLock contentLock, CareerTimeline timeline, WorldInstant now, PermissionView permissions)
    {
        ArgumentNullException.ThrowIfNull(contentLock);
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(permissions);

        var files = new List<(LockedArchiveEntry Locked, AuthoredHistoricalFile File)>();
        var missing = new List<LockedArchiveEntry>();
        foreach (var locked in contentLock.ArchiveEntries)
        {
            var file = _content.Find(locked.Entry, locked.Digest);
            if (file is null)
            {
                missing.Add(locked);
            }
            else
            {
                files.Add((locked, file));
            }
        }

        if (missing.Count > 0)
        {
            throw new LockedArchiveContentMissingException(missing);
        }

        var result = new List<Candidate>();
        foreach (var (locked, file) in files)
        {
            if (DateVisible(locked.Admission, file, now) && Authorised(file.RequiredAccess, permissions))
            {
                result.Add(new Candidate(file.EntryId, file.Title, file.Text, file.ContextText));
            }
        }

        foreach (var record in timeline.Records)
        {
            if (record.Timeline == timeline.Revision && record.RecordedAt <= now && Authorised(record.RequiredAccess, permissions))
            {
                result.Add(new Candidate(record.EntryId, record.Title, record.Text, null));
            }
        }

        return [.. result.OrderBy(c => c.Id.Source).ThenBy(c => c.Id.Value, StringComparer.Ordinal)];
    }

    /// <summary>
    /// The date visibility of an authored file at <paramref name="now"/> (R28.13). An explicit earlier-Case admission overrides <b>only</b> the <see cref="ArchiveAvailability.VisibleFrom"/>
    /// date (Owner decision 1, 2026-12-30). Every other date restriction that applies to the file is evaluated for both admission bases, and access is evaluated separately by the
    /// caller, per call. Do not widen the <see cref="ArchiveAdmission.EarlierCasePermission"/> branch.
    /// </summary>
    private static bool DateVisible(ArchiveAdmission admission, AuthoredHistoricalFile file, WorldInstant now)
    {
        var visibleFromMet = admission switch
        {
            ArchiveAdmission.LaterCaseRule => file.Availability.VisibleFrom is { } visibleFrom && now >= visibleFrom,
            ArchiveAdmission.EarlierCasePermission => true, // overrides the VisibleFrom date only
            _ => false,
        };

        return visibleFromMet && OtherDateRestrictionsMet(file, now);
    }

    /// <summary>
    /// The date restrictions of an authored file other than <see cref="ArchiveAvailability.VisibleFrom"/>. The current model has none (the file's fictional date is not a
    /// restriction, R28.6; a played-case record's <c>RecordedAt</c> belongs to the other source and is applied in <see cref="Permitted"/>). A future per-file date restriction is
    /// added here, so that it applies to every admission basis and cannot be bypassed by an earlier-Case permission.
    /// </summary>
    private static bool OtherDateRestrictionsMet(AuthoredHistoricalFile file, WorldInstant now) => true;

    private static bool Authorised(AuthoredId? required, PermissionView permissions) => required is null || permissions.Has(required);
}

/// <summary>
/// Resolves the archive set of a Case (design section 7, R28.6, R28.7, R28.10). A file enters the set only through an explicit rule: its date rule is met by the start of
/// the Case (<see cref="ArchiveAdmission.LaterCaseRule"/>), or it explicitly permits this earlier Case and its spoiler validation passed for it
/// (<see cref="ArchiveAdmission.EarlierCasePermission"/>). A file with neither is never admitted, whatever its fictional date or its package.
/// </summary>
public static class ArchiveSetResolver
{
    /// <summary>
    /// The result names the Case it was resolved for. <see cref="ContentLock.Create"/> accepts it only for the lock's own <see cref="LockedMystery"/>, which is the authoritative
    /// Case identity, so a set that was resolved for another Case is rejected there (Owner decision 7, 2026-12-30).
    /// </summary>
    public static ResolvedArchiveSet Resolve(IEnumerable<AuthoredHistoricalFile> files, AuthoredId caseMystery, WorldInstant caseStart)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(caseMystery);
        var set = new List<LockedArchiveEntry>();
        foreach (var file in files)
        {
            ArgumentNullException.ThrowIfNull(file);
            var availability = file.Availability;
            if (availability.VisibleFrom is { } visibleFrom && caseStart >= visibleFrom)
            {
                set.Add(new LockedArchiveEntry(file.Id, file.Digest, ArchiveAdmission.LaterCaseRule));
            }
            else if (availability.EarlierCasesPermitted.Contains(caseMystery) && availability.Validation.Passed(caseMystery, file.ContentDigest))
            {
                set.Add(new LockedArchiveEntry(file.Id, file.Digest, ArchiveAdmission.EarlierCasePermission));
            }
        }

        if (set.Select(e => e.Entry).Distinct().Count() != set.Count)
        {
            throw new ArgumentException("A file is offered twice. Resolve the current revision of each file only.", nameof(files));
        }

        return new ResolvedArchiveSet(caseMystery, set);
    }
}

/// <summary>
/// The in-memory installed archive content of M01 (the archive fixture, content-addressed). Installing a corrected file adds another revision and never replaces or removes the
/// one that a lock recorded, so <see cref="IArchiveContentSource.Find"/> by digest answers the same before and after. <see cref="Current"/> is what a new Case resolves from.
/// Removing the revision that a lock recorded, or the whole file, makes the lock report it as missing (<see cref="PoliceArchive.MissingEntries"/>): it is never served another revision.
/// Not thread-safe. The real, package-based source is task 7.6.
/// </summary>
public sealed class ArchiveContentStore : IArchiveContentSource
{
    private readonly List<AuthoredHistoricalFile> _installed = [];

    /// <summary>
    /// Installs a file. A file with a new digest is another revision of its identifier and becomes the current one. Installing a revision again makes it the most recent
    /// installation (and so the current one).
    /// </summary>
    public void Install(AuthoredHistoricalFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        _installed.RemoveAll(f => f.Id == file.Id && f.Digest == file.Digest);
        _installed.Add(file);
    }

    /// <summary>Removes every revision of a file. Returns false when no revision was installed.</summary>
    public bool Remove(AuthoredId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _installed.RemoveAll(f => f.Id == id) > 0;
    }

    /// <summary>Removes one exact revision of a file. Returns false when it was not installed.</summary>
    public bool RemoveRevision(AuthoredId id, string digest)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _installed.RemoveAll(f => f.Id == id && f.Digest == digest) > 0;
    }

    /// <summary>The current (most recently installed) revision of every installed file, in the order of those installations.</summary>
    public IReadOnlyList<AuthoredHistoricalFile> Current =>
        [.. _installed.Where((f, i) => !_installed.Skip(i + 1).Any(later => later.Id == f.Id))];

    public AuthoredHistoricalFile? Find(AuthoredId id, string digest)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _installed.FirstOrDefault(f => f.Id == id && f.Digest == digest);
    }
}
