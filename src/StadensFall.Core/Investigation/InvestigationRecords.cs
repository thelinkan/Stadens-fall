using System.Collections.Immutable;
using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.Investigation;

/// <summary>What a photograph, copy or secured item captured, as text (design section 6). It is stored, never rebuilt from later source state (R25.4).</summary>
public sealed record RecordPayload
{
    /// <param name="capturedText">What was captured, as text.</param>
    /// <param name="area">The authored capture area of a partial photograph, or null for a whole capture.</param>
    /// <param name="preservedAreas">
    /// The capture areas that the record preserved, fixed when the record was made (task 3.12, Owner decision 2027-01-01). Null means that the coverage was not recorded: a partial capture then
    /// preserves exactly its <paramref name="area"/>, and a whole capture preserves no named area that can be shown (fail closed). A partial capture cannot claim another coverage than its own area.
    /// </param>
    public RecordPayload(string capturedText, CaptureAreaId? area = null, IEnumerable<CaptureAreaId>? preservedAreas = null)
    {
        ArgumentNullException.ThrowIfNull(capturedText);
        ImmutableArray<CaptureAreaId> preserved;
        if (preservedAreas is not null)
        {
            preserved = [.. preservedAreas.Distinct().OrderBy(a => a.ToString(), StringComparer.Ordinal)];
        }
        else
        {
            preserved = area is null ? [] : [area];
        }

        if (area is not null && !(preserved.Length == 1 && preserved[0].Equals(area)))
        {
            throw new ArgumentException("A capture of one area preserves exactly that area.", nameof(preservedAreas));
        }

        CapturedText = capturedText;
        Area = area;
        PreservedAreas = preserved;
    }

    public string CapturedText { get; }

    /// <summary>The authored capture area that a partial photograph covered, or null when the whole source content was captured.</summary>
    public CaptureAreaId? Area { get; }

    /// <summary>
    /// The capture areas that this record actually preserved, in a fixed order, as they were when it was acquired (task 3.12, Owner decision 2027-01-01, contracts 3.13). A capture of one area
    /// preserves that area. A whole capture preserves exactly the areas that the source had with content valid at the acquisition instant. It is immutable data of the record: it is never derived
    /// from the current source, and no comparison of text is ever used to decide it. Internal: it is not part of any Player projection.
    /// </summary>
    public ImmutableArray<CaptureAreaId> PreservedAreas { get; }

    public bool Equals(RecordPayload? other) =>
        other is not null && CapturedText == other.CapturedText && Equals(Area, other.Area) && PreservedAreas.SequenceEqual(other.PreservedAreas);

    public override int GetHashCode() => HashCode.Combine(CapturedText, Area, PreservedAreas.Length);
}

/// <summary>
/// Preserved material with its provenance (R25.1): the original source, where it was, when it was acquired, who acquired it and how
/// (the relationship to the original). It is immutable. A later change, move or loss of the original never changes it (R25.3).
/// It carries no relevance, interpretation or evaluation (R7.1, R9.6).
/// </summary>
public sealed record AcquiredRecord
{
    public AcquiredRecord(
        RecordId id,
        AcquisitionMethod method,
        EntityId? originalSource,
        EntityId locatedAt,
        WorldInstant acquiredAt,
        Reference<PersonKind> acquiredBy,
        RecordPayload payload,
        string? contextText = null,
        ArchiveEntryId? archiveEntry = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(locatedAt);
        ArgumentNullException.ThrowIfNull(acquiredBy);
        ArgumentNullException.ThrowIfNull(payload);
        if (!Enum.IsDefined(method))
        {
            throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown acquisition method.");
        }

        Id = id;
        Method = method;
        OriginalSource = originalSource;
        LocatedAt = locatedAt;
        AcquiredAt = acquiredAt;
        AcquiredBy = acquiredBy;
        Payload = payload;
        ContextText = contextText;
        ArchiveEntry = archiveEntry;
    }

    /// <summary>
    /// The original archive identity when the record was made from a police archive entry (R28.3, R28.16), otherwise <c>null</c>. It is part of the immutable snapshot, so it
    /// stays after the entry is no longer permitted, corrected or gone.
    /// </summary>
    public ArchiveEntryId? ArchiveEntry { get; }

    public RecordId Id { get; }

    /// <summary>The relationship to the original: a photograph of it, a copy of it, or the secured original itself.</summary>
    public AcquisitionMethod Method { get; }

    public EntityId? OriginalSource { get; }

    /// <summary>Where the source was when it was acquired. The source may later move.</summary>
    public EntityId LocatedAt { get; }

    public WorldInstant AcquiredAt { get; }

    public Reference<PersonKind> AcquiredBy { get; }

    public RecordPayload Payload { get; }

    /// <summary>
    /// Optional authored description of the discovery context (for example "i en byrålåda i köket"), copied from the source when the record was made
    /// (R25.1). It is part of the immutable snapshot. Authors must write only what the Player may legitimately know at the place and time.
    /// </summary>
    public string? ContextText { get; }
}

/// <summary>A note the Player wrote. It is never an <see cref="AcquiredRecord"/> and links only to records, never to unpreserved sources (R24.5, R27.2).</summary>
public sealed record PlayerNote
{
    public PlayerNote(NoteId id, string text, IEnumerable<RecordId> links)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(links);
        Id = id;
        Text = text;
        Links = [.. links.Distinct()];
    }

    public NoteId Id { get; }

    public string Text { get; }

    public ImmutableArray<RecordId> Links { get; }
}

/// <summary>What was shown to a character: an acquired record or a statement. Only the act is stored, never an interpretation (R9.6).</summary>
public abstract record PresentedItem
{
    private protected PresentedItem()
    {
    }

    public sealed record Record(RecordId Id) : PresentedItem;

    public sealed record OfStatement(StatementId Id) : PresentedItem;
}

/// <summary>The fact that an item was presented to a character at a world time. It changes no objective fact and no statement (R9.2, R9.4, R9.9).</summary>
public sealed record Presentation(long Sequence, PresentedItem Item, Reference<PersonKind> To, WorldInstant At);
