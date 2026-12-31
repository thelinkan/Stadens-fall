using StadensFall.Application.Queries;
using StadensFall.Core.Identity;
using StadensFall.Core.Investigation;
using Xunit;

namespace StadensFall.Application.Tests;

/// <summary>M01 post-gate review (2026-12-30), finding 2: the Journal projection is a snapshot that a caller's list cannot change.</summary>
public sealed class JournalViewImmutabilityTests
{
    private const string Career = "0123456789abcdef0123456789abcdef";

    private static RecordId Rid(long n) => new(EntityIdentity.From(new GeneratedId(CareerId.Parse(Career).Value, n)));

    private static NoteId Nid(long n) => new(EntityIdentity.From(new GeneratedId(CareerId.Parse(Career).Value, n)));

    [Fact]
    public void A_journal_view_and_its_note_entries_keep_their_content_when_the_callers_lists_change_afterwards()
    {
        var links = new List<RecordId> { Rid(1) };
        var note = new JournalNoteEntry(Nid(10), "Anteckning", links);
        var notes = new List<JournalNoteEntry> { note };
        var records = new List<JournalRecordEntry>();
        var view = new JournalView(records, notes);

        links.Add(Rid(2));
        notes.Clear();
        records.Add(null!);

        Assert.Single(note.LinkedRecords);
        Assert.Single(view.Notes);
        Assert.Empty(view.Records);
        Assert.False(view.Notes is List<JournalNoteEntry>, "The notes are a List that a caller can cast back and change.");
        Assert.False(view.Records is List<JournalRecordEntry>, "The records are a List that a caller can cast back and change.");
        Assert.False(note.LinkedRecords is List<RecordId>, "The links are a List that a caller can cast back and change.");
    }
}
