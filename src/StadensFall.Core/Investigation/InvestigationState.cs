using System.Collections.Immutable;
using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.Investigation;

public enum AcquireOutcome
{
    Acquired,
    UnknownSource,
    SourceNotAccessible,
    MethodNotOffered,
    AlreadySecured,

    /// <summary>No content is valid at the present world time, so nothing could be captured.</summary>
    NothingToCapture,

    /// <summary>The source has no capture area with that identifier. Reported to the Player like a source that cannot be read, so a hidden area is not revealed.</summary>
    UnknownArea,

    DuplicateRecordId,
}

public sealed record AcquireResult(AcquireOutcome Outcome, AcquiredRecord? Record = null)
{
    public bool IsAcquired => Outcome == AcquireOutcome.Acquired;
}

public enum NoteOutcome
{
    Done,
    EmptyText,
    UnknownRecord,
    UnknownNote,
    DuplicateNoteId,
}

/// <summary>
/// The investigation layers that the Player builds up: sources in the world, <see cref="AcquiredRecord"/>s, <see cref="PlayerNote"/>s and the
/// presentation log (design section 6, D3, D5). Each operation checks every rule before it changes anything, so a refused
/// operation leaves the state unchanged (R16.3). Records are append-only and immutable. No operation edits or removes one, and no
/// note operation touches a record (R27.2, R27.3). Reading a source changes nothing (R24.1).
/// </summary>
public sealed class InvestigationState
{
    private readonly Dictionary<EntityId, Source> _sources = [];
    private readonly List<AcquiredRecord> _records = [];
    private readonly List<PlayerNote> _notes = [];
    private readonly List<Presentation> _presentations = [];

    public InvestigationState(IEnumerable<Source> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        foreach (var source in sources)
        {
            ArgumentNullException.ThrowIfNull(source);
            if (!_sources.TryAdd(source.Id, source))
            {
                throw new ArgumentException($"Source {source.Id} is defined twice.", nameof(sources));
            }
        }
    }

    public IReadOnlyList<Source> Sources => _sources.Values.OrderBy(s => s.Id.ToString(), StringComparer.Ordinal).ToList();

    /// <summary>The records in the order they were acquired.</summary>
    public IReadOnlyList<AcquiredRecord> Records => _records.AsReadOnly();

    /// <summary>The notes in the order they were first written.</summary>
    public IReadOnlyList<PlayerNote> Notes => _notes.AsReadOnly();

    public IReadOnlyList<Presentation> Presentations => _presentations.AsReadOnly();

    public Source? FindSource(EntityId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _sources.GetValueOrDefault(id);
    }

    public AcquiredRecord? FindRecord(RecordId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _records.FirstOrDefault(r => r.Id.Equals(id));
    }

    /// <summary>
    /// The text a reader sees at world time <paramref name="now"/>, or null when the source is unknown, not accessible, or has no content
    /// valid now (the three are not told apart to the caller). Reading never changes the state (R24.1, R24.4). A scheduled future value is not read.
    /// </summary>
    public string? Read(EntityId source, WorldInstant now)
    {
        var found = FindSource(source);
        if (found is null || found.State != SourceState.Accessible)
        {
            return null;
        }

        return found.Content.AsOf(now).TryGetValue(out var text) ? text : null;
    }

    /// <summary>
    /// Preserves a source (R24.1, R25.1). <paramref name="newId"/> is called only when the acquisition is allowed, so a refused one allocates nothing.
    /// The payload is the content valid at <paramref name="now"/>, copied as text. Securing also moves the custody of the source to the
    /// station, and the physical item keeps its state and location (design section 6). The photograph and the secured item are separate records (R25.5).
    /// <para>
    /// A photograph may name an authored <see cref="CaptureArea"/> (R24.3): the record then holds exactly that area's content valid at <paramref name="now"/>,
    /// with the area identifier, and nothing else of the source. An area that does not exist and an area with no content valid now are both refused
    /// (<see cref="AcquireOutcome.UnknownArea"/>, <see cref="AcquireOutcome.NothingToCapture"/>) and reach the Player as the same <c>NotAvailable</c>
    /// as an unreadable source, so a hidden or not yet visible area is never revealed. An area is meaningful only for a photograph. A photograph without an
    /// area captures the whole content, unless the source does not allow that.
    /// </para>
    /// </summary>
    public AcquireResult Acquire(
        EntityId source,
        AcquisitionMethod method,
        Reference<PersonKind> by,
        WorldInstant now,
        Func<RecordId> newId,
        CaptureAreaId? area = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(by);
        ArgumentNullException.ThrowIfNull(newId);
        if (!Enum.IsDefined(method))
        {
            throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown acquisition method.");
        }

        var found = FindSource(source);
        if (found is null)
        {
            return new(AcquireOutcome.UnknownSource);
        }

        if (found.State != SourceState.Accessible)
        {
            return new(AcquireOutcome.SourceNotAccessible);
        }

        if (!found.Offers(method))
        {
            return new(AcquireOutcome.MethodNotOffered);
        }

        if (method == AcquisitionMethod.Secure && found.Custody != Custody.InSitu)
        {
            return new(AcquireOutcome.AlreadySecured);
        }

        if ((area is not null && method != AcquisitionMethod.Photograph)
            || (area is null && method == AcquisitionMethod.Photograph && !found.AllowsWholeCapture))
        {
            return new(AcquireOutcome.MethodNotOffered);
        }

        History<string> captured = found.Content;
        if (area is not null)
        {
            var capture = found.FindArea(area);
            if (capture is null)
            {
                return new(AcquireOutcome.UnknownArea);
            }

            captured = capture.Content;
        }

        if (!captured.AsOf(now).TryGetValue(out var text))
        {
            return new(AcquireOutcome.NothingToCapture);
        }

        var id = newId();
        if (_records.Any(r => r.Id.Equals(id)))
        {
            return new(AcquireOutcome.DuplicateRecordId);
        }

        // The capture coverage is fixed now, from the source as it is at this instant (task 3.12, Owner decision 2027-01-01): one area for a partial capture, otherwise exactly the areas that
        // have content valid at the acquisition instant. It is never read again from the source, so an area added or removed later changes nothing about this record.
        var preserved = area is not null
            ? [area]
            : found.CaptureAreas.Where(a => a.Content.AsOf(now).TryGetValue(out _)).Select(a => a.Id).ToImmutableArray();
        var record = new AcquiredRecord(id, method, found.Id, found.LocatedAt, now, by, new RecordPayload(text, area, preserved), found.ContextText);
        _records.Add(record);
        if (method == AcquisitionMethod.Secure)
        {
            _sources[found.Id] = found.WithCustody(Custody.SecuredAtStation);
        }

        return new(AcquireOutcome.Acquired, record);
    }

    /// <summary>
    /// Explicitly acquires an opened police archive document as an authorised copy (R28.3, R28.16, ID 9.4). The record keeps the original archive identity and the document
    /// text and authored context as they were when it was opened, and is a self-contained snapshot: a later change of permission, content or timeline never changes it. The
    /// caller (the command handler) has opened <paramref name="document"/> through the archive at the present time under the present permissions. It is not an acquisition of
    /// a <see cref="Source"/>, so it has no original source. <paramref name="locatedAt"/> is where the Player consulted the archive (spatial checks are task 7.1).
    /// <paramref name="newId"/> is called only when the acquisition is allowed.
    /// </summary>
    public AcquireResult AcquireArchiveDocument(ArchiveDocument document, EntityId locatedAt, Reference<PersonKind> by, WorldInstant now, Func<RecordId> newId)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(locatedAt);
        ArgumentNullException.ThrowIfNull(by);
        ArgumentNullException.ThrowIfNull(newId);
        var id = newId();
        if (_records.Any(r => r.Id.Equals(id)))
        {
            return new(AcquireOutcome.DuplicateRecordId);
        }

        var record = new AcquiredRecord(id, AcquisitionMethod.Copy, null, locatedAt, now, by, new RecordPayload(document.Text), document.ContextText, document.Id);
        _records.Add(record);
        return new(AcquireOutcome.Acquired, record);
    }

    public NoteOutcome AddNote(NoteId id, string text, IEnumerable<RecordId> links)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(links);
        var linked = links.ToList();
        if (string.IsNullOrWhiteSpace(text))
        {
            return NoteOutcome.EmptyText;
        }

        if (_notes.Any(n => n.Id.Equals(id)))
        {
            return NoteOutcome.DuplicateNoteId;
        }

        if (linked.Any(l => FindRecord(l) is null))
        {
            return NoteOutcome.UnknownRecord;
        }

        _notes.Add(new PlayerNote(id, text, linked));
        return NoteOutcome.Done;
    }

    /// <summary>Replaces the text and links of a note. It never touches an <see cref="AcquiredRecord"/> (R27.3).</summary>
    public NoteOutcome EditNote(NoteId id, string text, IEnumerable<RecordId> links)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(links);
        var linked = links.ToList();
        var index = _notes.FindIndex(n => n.Id.Equals(id));
        if (index < 0)
        {
            return NoteOutcome.UnknownNote;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return NoteOutcome.EmptyText;
        }

        if (linked.Any(l => FindRecord(l) is null))
        {
            return NoteOutcome.UnknownRecord;
        }

        _notes[index] = new PlayerNote(id, text, linked);
        return NoteOutcome.Done;
    }

    /// <summary>Deletes a note. The records it linked stay (R27.3).</summary>
    public NoteOutcome DeleteNote(NoteId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        var index = _notes.FindIndex(n => n.Id.Equals(id));
        if (index < 0)
        {
            return NoteOutcome.UnknownNote;
        }

        _notes.RemoveAt(index);
        return NoteOutcome.Done;
    }

    /// <summary>
    /// Records that an acquired record was shown to a person. Returns false and changes nothing when the record does not exist. Only the act is stored: no
    /// interpretation, no effect on objective facts or on any statement (R9.6).
    /// </summary>
    public bool RecordPresentation(RecordId record, Reference<PersonKind> to, WorldInstant now)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(to);
        if (FindRecord(record) is null)
        {
            return false;
        }

        _presentations.Add(new Presentation(_presentations.Count + 1, new PresentedItem.Record(record), to, now));
        return true;
    }

    /// <summary>Records that a statement was shown to a person. The caller has already checked that the statement exists.</summary>
    public void RecordStatementPresentation(StatementId statement, Reference<PersonKind> to, WorldInstant now)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(to);
        _presentations.Add(new Presentation(_presentations.Count + 1, new PresentedItem.OfStatement(statement), to, now));
    }
}
