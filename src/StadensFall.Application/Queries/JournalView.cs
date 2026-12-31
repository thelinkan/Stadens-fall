using System.Collections.Immutable;
using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;

namespace StadensFall.Application.Queries;

/// <summary>
/// Who is asking (design section 5). The projection builder decides from it what may be seen (R16.4). The set is closed.
/// </summary>
public abstract record ViewerContext
{
    private protected ViewerContext()
    {
    }

    public sealed record Player : ViewerContext;

    public sealed record Colleague(Reference<PersonKind> Person) : ViewerContext;

    public sealed record Interviewee(Reference<PersonKind> Person) : ViewerContext;
}

/// <summary>One acquired record as the Journal shows it, with its source and context (R27.1). It has no relevance, ranking or score (R7.1, R27.5).</summary>
public sealed record JournalRecordEntry(
    RecordId Id,
    AcquisitionMethod Method,
    EntityId? OriginalSource,
    EntityId LocatedAt,
    WorldInstant AcquiredAt,
    Reference<PersonKind> AcquiredBy,
    string Text,
    CaptureAreaId? Area = null,
    string? ContextText = null,
    ArchiveEntryId? ArchiveEntry = null);

/// <summary>A Player note. It is never presented as an acquired record (R24.5, R27.2).</summary>
public sealed record JournalNoteEntry(NoteId Id, string Text, IReadOnlyList<RecordId> LinkedRecords)
{
    /// <summary>The linked records, as a copy (a later change of the caller's list cannot change the entry).</summary>
    public IReadOnlyList<RecordId> LinkedRecords { get; } = ImmutableArray.CreateRange(LinkedRecords);
}

/// <summary>
/// The Journal: a read-only projection over acquired records and player notes (D5, R27). Records are in the order they were acquired and notes in the
/// order they were written. Nothing in it marks, ranks or counts toward a solution. It contains no material that was only read (R24.1, R24.2).
/// </summary>
public sealed record JournalView(IReadOnlyList<JournalRecordEntry> Records, IReadOnlyList<JournalNoteEntry> Notes)
{
    /// <summary>The records in acquisition order, as a copy (a later change of the caller's list cannot change the view).</summary>
    public IReadOnlyList<JournalRecordEntry> Records { get; } = ImmutableArray.CreateRange(Records);

    /// <summary>The notes in writing order, as a copy.</summary>
    public IReadOnlyList<JournalNoteEntry> Notes { get; } = ImmutableArray.CreateRange(Notes);

    public static JournalView Empty { get; } = new([], []);
}

/// <summary>The only place that decides what a viewer sees of the investigation layers (design section 5).</summary>
public static class JournalProjection
{
    /// <summary>
    /// The Player sees the Journal. A colleague or an interviewee gets an empty one: what they may see of the Player's record is not defined at this milestone,
    /// and an empty view is the choice that discloses nothing. Owner decision (2.20 follow-up): this stays the default until OD-11 (task 7.6); any later
    /// disclosure to a colleague or interviewee must be permission-based, per record, and never a bulk view.
    /// <para>
    /// Self-contained snapshots (R25.3, R25.4): every entry is built only from the stored <see cref="AcquiredRecord"/>. The projection never reloads or
    /// regenerates content from sources or from newer content packages. No live content lookup exists at M01. A task that adds one (7.3, 7.6) must read
    /// through the active ContentLock and respect session, case and access restrictions.
    /// </para>
    /// </summary>
    public static JournalView Build(ViewerContext viewer, InvestigationState state)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        ArgumentNullException.ThrowIfNull(state);
        if (viewer is not ViewerContext.Player)
        {
            return JournalView.Empty;
        }

        return new JournalView(
            [.. state.Records.Select(r => new JournalRecordEntry(r.Id, r.Method, r.OriginalSource, r.LocatedAt, r.AcquiredAt, r.AcquiredBy, r.Payload.CapturedText, r.Payload.Area, r.ContextText, r.ArchiveEntry))],
            [.. state.Notes.Select(n => new JournalNoteEntry(n.Id, n.Text, [.. n.Links]))]);
    }
}
