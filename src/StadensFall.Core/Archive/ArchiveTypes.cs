using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.Archive;

// The data types of the Police_Archive boundary (task 2.23, requirements R28, design section 7). Nothing here is a relevance label, a rank or a score: an entry has the
// same shape whether or not it helps a Case (design section 7, "Relevant and irrelevant matches appear without relevance flags").
//
// PROVISIONAL (reported to the Owner with task 2.23): the design sketch names WorldDateRule, SpoilerValidationRef, PermissionView and ArchiveQuery without defining them.
// They are given the smallest technical shape that the contract needs, with no new gameplay rule. The archive search fields stay open (OD-27, decided at 7.6) and the
// archive permission model stays open (OD-12, R28.17).

/// <summary>Where an archive entry comes from (R28.2). Authored historical files and records of played Cases are different sources and are never mixed up.</summary>
public enum ArchiveSource
{
    /// <summary>An authored historical police file, part of a content package.</summary>
    AuthoredHistoricalFile,

    /// <summary>A preserved record or recorded outcome of an earlier played Case of the current career timeline.</summary>
    PlayedCaseRecord,
}

/// <summary>
/// The archive identity of an entry (design section 7). It keeps its source, so an authored file and a played record never share an identity, and it is what an
/// acquired archive record keeps as its original identity (R28.3, R28.16).
/// </summary>
public sealed record ArchiveEntryId
{
    public ArchiveEntryId(ArchiveSource source, string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        if (!Enum.IsDefined(source))
        {
            throw new ArgumentOutOfRangeException(nameof(source), source, "Unknown archive source.");
        }

        Source = source;
        Value = value;
    }

    public ArchiveSource Source { get; }

    public string Value { get; }

    /// <summary>The identity of an authored historical file.</summary>
    public static ArchiveEntryId Authored(AuthoredId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return new(ArchiveSource.AuthoredHistoricalFile, id.Value);
    }

    public override string ToString() => $"{Source}:{Value}";
}

/// <summary>
/// One spoiler validation result (R28.7): the content revision, identified by its <see cref="AuthoredHistoricalFile.ContentDigest"/>, that was validated against the
/// protected facts of one earlier Case.
/// </summary>
[NotForPlayerProjection]
public sealed record ValidatedRevision(AuthoredId Case, string ContentDigest);

/// <summary>
/// The spoiler validation results of a file (R28.7), <b>bound to the content revision</b> (Owner decision 1, 2026-12-30): each result names the Case and the digest of the
/// content that was validated, so a revised file never keeps a validation of an earlier revision, and a Case flag without a revision never admits a file. The validator that
/// produces these results is a later task (8.4); it must verify the specific content revision against the permitted Case's protected facts. The archive only reads the
/// result, so an earlier Case is never admitted on a permission alone. PROVISIONAL shape until that validator exists.
/// </summary>
[NotForPlayerProjection]
public sealed record SpoilerValidationRef
{
    public SpoilerValidationRef(IEnumerable<ValidatedRevision> validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var list = validated.ToList();
        if (list.Any(v => v is null || v.Case is null || string.IsNullOrEmpty(v.ContentDigest)))
        {
            throw new ArgumentException("A validated revision names a Case and a content digest.", nameof(validated));
        }

        Validated = [.. list.Distinct().OrderBy(v => v.Case.Value, StringComparer.Ordinal).ThenBy(v => v.ContentDigest, StringComparer.Ordinal)];
    }

    /// <summary>No validation was run: no earlier Case can be admitted.</summary>
    public static SpoilerValidationRef None { get; } = new([]);

    public ImmutableArray<ValidatedRevision> Validated { get; }

    /// <summary>True only when this exact content revision was validated for <paramref name="mystery"/>.</summary>
    public bool Passed(AuthoredId mystery, string contentDigest) => Validated.Contains(new ValidatedRevision(mystery, contentDigest));
}

/// <summary>
/// The explicit availability rule of an authored historical file (R28.6, R28.7, R28.10, design section 7). A file with neither <see cref="VisibleFrom"/> nor a permitted
/// earlier Case is never available: its fictional date and the installation of its package never make it searchable (R28.6).
/// </summary>
[NotForPlayerProjection]
public sealed record ArchiveAvailability
{
    public ArchiveAvailability(WorldInstant? visibleFrom, IEnumerable<AuthoredId>? earlierCasesPermitted, SpoilerValidationRef? validation)
    {
        VisibleFrom = visibleFrom;
        EarlierCasesPermitted = [.. (earlierCasesPermitted ?? []).Distinct().OrderBy(c => c.Value, StringComparer.Ordinal)];
        Validation = validation ?? SpoilerValidationRef.None;
    }

    /// <summary>A file that is never available.</summary>
    public static ArchiveAvailability Never { get; } = new(null, [], null);

    /// <summary>
    /// The date rule (the design's <c>WorldDateRule</c>, provisional shape): the file is available to a Case that starts at or after this instant and, in such a Case, from
    /// this instant on (R28.10, R28.13). <c>null</c> means that the file has no such rule.
    /// </summary>
    public WorldInstant? VisibleFrom { get; }

    /// <summary>
    /// Earlier Cases for which the file explicitly permits availability (R28.7). Admission by this permission overrides <b>only</b> the <see cref="VisibleFrom"/> date. It never
    /// bypasses any other applicable date restriction, and never the access that the Player must hold at the moment of each call (Owner decision 1, 2026-12-30).
    /// </summary>
    public ImmutableArray<AuthoredId> EarlierCasesPermitted { get; }

    public SpoilerValidationRef Validation { get; }
}

/// <summary>
/// An authored historical police file (design section 7). Not a playable Mystery, not part of the campaign sequence, and without a solution: it may be partial and its
/// recorded conclusions may be mistaken. It carries no relevance. Its <see cref="Digest"/> identifies the exact content, so a correction is another revision and never
/// replaces the one that a Content_Lock recorded (R28.8, R28.9).
/// </summary>
[NotForPlayerProjection]
public sealed record AuthoredHistoricalFile
{
    public AuthoredHistoricalFile(
        AuthoredId id,
        string title,
        string text,
        ArchiveAvailability availability,
        AuthoredId? requiredAccess = null,
        string? contextText = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(availability);
        Id = id;
        Title = title;
        Text = text;
        Availability = availability;
        RequiredAccess = requiredAccess;
        ContextText = contextText;
        ContentDigest = ComputeContentDigest(id, title, text, contextText);
        Digest = ComputeDigest();
    }

    public AuthoredId Id { get; }

    public string Title { get; }

    /// <summary>The content of the file as one text. Documents of an archived investigation (design section 7) are a later extension.</summary>
    public string Text { get; }

    public ArchiveAvailability Availability { get; }

    /// <summary>The access that the Player must hold to see this file (R28.13, R28.15), or <c>null</c> when none is needed. The permission model itself is open (OD-12, R28.17).</summary>
    public AuthoredId? RequiredAccess { get; }

    /// <summary>Authored text that is copied into an acquired record made from this file. It must contain only what the Player may legitimately know.</summary>
    public string? ContextText { get; }

    /// <summary>
    /// SHA-256 of the content that a spoiler validation concerns (identifier, title, text and authored context), as 64 lowercase hexadecimal characters. It excludes the
    /// availability rules and the access, so a validation cannot be part of what it validates. A <see cref="SpoilerValidationRef"/> names this digest.
    /// </summary>
    public string ContentDigest { get; }

    /// <summary>SHA-256 of a canonical, unambiguous encoding of every field, as 64 lowercase hexadecimal characters.</summary>
    public string Digest { get; }

    /// <summary>The content digest that a file with these fields has. Lets a validator (and a test) name the revision before the file with its validation exists.</summary>
    public static string ComputeContentDigest(AuthoredId id, string title, string text, string? contextText)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(text);
        var content = new StringBuilder();
        void Field(string? value) => content.Append(value is null ? "-" : value.Length.ToString(CultureInfo.InvariantCulture) + ":" + value).Append('\n');
        Field(id.Value);
        Field(title);
        Field(text);
        Field(contextText);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content.ToString())));
    }

    public ArchiveEntryId EntryId => ArchiveEntryId.Authored(Id);

    private string ComputeDigest()
    {
        var text = new StringBuilder();
        void Field(string? value) => text.Append(value is null ? "-" : value.Length.ToString(CultureInfo.InvariantCulture) + ":" + value).Append('\n');
        Field(Id.Value);
        Field(Title);
        Field(Text);
        Field(RequiredAccess?.Value);
        Field(ContextText);
        Field(Availability.VisibleFrom?.Milliseconds.ToString(CultureInfo.InvariantCulture));
        foreach (var c in Availability.EarlierCasesPermitted)
        {
            Field("e" + c.Value);
        }

        foreach (var v in Availability.Validation.Validated)
        {
            Field("v" + v.Case.Value);
            Field(v.ContentDigest);
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
}

/// <summary>
/// The identifier of a revision of the career timeline (R28.5). Restoring an earlier career state restores its revision, and records of a later revision are then absent.
/// </summary>
public readonly record struct TimelineRevision(long Value);

/// <summary>
/// A preserved record or recorded outcome of an earlier played Case (R28.2, R28.4, design section 7). It contains only what the Player preserved or what was recorded as the
/// outcome: no protected truth, no unacquired item and no solution-only material. The transition that creates it (task 4.17) builds it from acquired records and recorded
/// outcomes only. It belongs to exactly one timeline revision.
/// </summary>
[NotForPlayerProjection]
public sealed record PlayedCaseRecord
{
    public PlayedCaseRecord(
        string key,
        TimelineRevision timeline,
        AuthoredId playedCase,
        string title,
        string text,
        WorldInstant recordedAt,
        AuthoredId? requiredAccess = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(playedCase);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(text);
        Key = key;
        Timeline = timeline;
        PlayedCase = playedCase;
        Title = title;
        Text = text;
        RecordedAt = recordedAt;
        RequiredAccess = requiredAccess;
    }

    public string Key { get; }

    public TimelineRevision Timeline { get; }

    /// <summary>The Case that was played (a reference to the played case identity). No record exists for an outcome that never occurred.</summary>
    public AuthoredId PlayedCase { get; }

    public string Title { get; }

    public string Text { get; }

    /// <summary>When the record came into existence. It is not visible before this world time (R28.13).</summary>
    public WorldInstant RecordedAt { get; }

    public AuthoredId? RequiredAccess { get; }

    public ArchiveEntryId EntryId => new(ArchiveSource.PlayedCaseRecord, PlayedCase.Value + "#" + Key);
}

/// <summary>
/// The played-case records of one career timeline revision (R28.5). A record of another revision cannot be part of it, so an archive asked about this timeline never returns
/// a record from another one.
/// </summary>
[NotForPlayerProjection]
public sealed record CareerTimeline
{
    public CareerTimeline(TimelineRevision revision, IEnumerable<PlayedCaseRecord>? records = null)
    {
        var list = (records ?? []).ToList();
        if (list.Any(r => r is null || r.Timeline != revision))
        {
            throw new ArgumentException("A timeline contains only records of its own revision.", nameof(records));
        }

        if (list.Select(r => r.EntryId).Distinct().Count() != list.Count)
        {
            throw new ArgumentException("A played-case record occurs twice in a timeline.", nameof(records));
        }

        Revision = revision;
        Records = [.. list.OrderBy(r => r.EntryId.Value, StringComparer.Ordinal)];
    }

    public TimelineRevision Revision { get; }

    public ImmutableArray<PlayedCaseRecord> Records { get; }
}

/// <summary>
/// The Player's present permissions as far as the archive needs them (design section 7, R28.13, R28.17): the set of accesses held right now. It is an immutable snapshot that
/// the caller builds for each call, so a permission that is gained or lost can only affect later calls. The permission model that fills it is open (OD-12, OD-27).
/// </summary>
[NotForPlayerProjection]
public sealed class PermissionView
{
    private readonly HashSet<AuthoredId> _held;

    public PermissionView(IEnumerable<AuthoredId>? held)
    {
        _held = [.. held ?? []];
    }

    /// <summary>No permission is held.</summary>
    public static PermissionView None { get; } = new([]);

    public bool Has(AuthoredId access)
    {
        ArgumentNullException.ThrowIfNull(access);
        return _held.Contains(access);
    }
}

/// <summary>
/// A search request. PROVISIONAL: the search fields are open (OD-27, decided at 7.6). The only technical field is a text that is matched, ignoring case, against the title of
/// an entry that the caller is already permitted to see. <c>null</c> or an empty text matches every permitted entry.
/// </summary>
public sealed record ArchiveQuery(string? Text = null);

/// <summary>One match of a search. It carries no relevance, rank or score and no more than the identity, the source and the title (R28.1).</summary>
public sealed record ArchiveHit(ArchiveEntryId Id, string Title);

/// <summary>
/// The result of a search: exactly the matching entries that the Player may see at the moment of the call (R28.1, R28.15). It contains no count and no placeholder for entries
/// that are not permitted. The order is by identity and carries no meaning.
/// </summary>
public sealed record ArchiveSearchResult(IReadOnlyList<ArchiveHit> Hits)
{
    /// <summary>The matching entries, as a copy (a later change of the caller's list cannot change the result).</summary>
    public IReadOnlyList<ArchiveHit> Hits { get; } = ImmutableArray.CreateRange(Hits);

    public static ArchiveSearchResult Empty { get; } = new([]);

    /// <summary>Two results are equal when they contain the same hits in the same order.</summary>
    public bool Equals(ArchiveSearchResult? other) => other is not null && Hits.SequenceEqual(other.Hits);

    public override int GetHashCode() => Hits.Aggregate(0, (hash, hit) => HashCode.Combine(hash, hit));
}

/// <summary>
/// A view of an opened archive entry (R28.3). Opening is not acquiring: this value is only what the Player reads. It is created by the archive only (the constructor is
/// internal), and only an explicit acquisition of it creates an acquired record that keeps <see cref="Id"/> as its archive identity.
/// </summary>
public sealed record ArchiveDocument
{
    internal ArchiveDocument(ArchiveEntryId id, string title, string text, string? contextText)
    {
        Id = id;
        Title = title;
        Text = text;
        ContextText = contextText;
    }

    public ArchiveEntryId Id { get; }

    public string Title { get; }

    public string Text { get; }

    /// <summary>Authored text that goes into an acquired record made from this document, or <c>null</c>.</summary>
    public string? ContextText { get; }
}
