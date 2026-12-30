using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using Xunit;
using static StadensFall.Application.Tests.InvestigationFixture;

namespace StadensFall.Application.Tests;

/// <summary>Task 2.20: command boundary, InspectSource, Acquire, notes, presentation and the Journal projection. Requirements R7.1, R9.2, R9.4, R9.9, R16.2 to R16.6, R24 to R27.</summary>
public class InvestigationCommandTests
{
    private static readonly ViewerContext Player = new ViewerContext.Player();

    // ---- InspectSource (R24.1, R24.2, R24.4) ----

    [Fact]
    public void InspectSource_returns_the_text_and_changes_nothing_and_adds_nothing_to_the_journal()
    {
        var f = new InvestigationFixture();
        var before = Fingerprint(f.State);

        var result = f.Inspect(Letter);

        Assert.True(result.IsAccepted);
        Assert.Empty(result.Events);
        Assert.Equal("Jag kommer på torsdag.", Assert.IsType<CommandOutput.SourceReading>(result.Output).Text);
        Assert.Equal(before, Fingerprint(f.State));
        Assert.Empty(f.Session.Journal(Player).Records);
    }

    [Fact]
    public void A_source_can_be_read_again_while_it_is_present_and_unchanged()
    {
        var f = new InvestigationFixture();
        var first = Assert.IsType<CommandOutput.SourceReading>(f.Inspect(Letter).Output);
        var second = Assert.IsType<CommandOutput.SourceReading>(f.Inspect(Letter).Output);
        Assert.Equal(first.Text, second.Text);
    }

    [Fact]
    public void A_source_that_was_read_but_not_preserved_is_not_in_the_journal_even_after_time_passes()
    {
        var f = new InvestigationFixture();
        f.Inspect(Letter);
        f.Clock.Now = new WorldInstant(1_000_000);
        var journal = f.Session.Journal(Player);
        Assert.Empty(journal.Records);
        Assert.Empty(journal.Notes);
    }

    [Fact]
    public void Unknown_inaccessible_and_empty_sources_are_rejected_identically_and_change_nothing()
    {
        var f = new InvestigationFixture();
        var before = Fingerprint(f.State);
        var unknown = EntityId.Authored(EntityKind.Record, Authored("test:record/nothing"));

        var results = new[] { f.Inspect(unknown), f.Inspect(Locked), f.Inspect(Hidden) };

        Assert.All(results, r =>
        {
            Assert.Equal(CommandStatus.Rejected, r.Status);
            Assert.Equal(RejectionReason.NotAvailable, r.Reason);
            Assert.Equal(results[0].Message, r.Message);
            Assert.Null(r.Output);
        });
        Assert.Equal(before, Fingerprint(f.State));
        Assert.Equal(3, f.Diagnostics.Details.Count); // the internal causes go to the developer log only
        Assert.Equal(3, f.Diagnostics.Details.Distinct().Count());
    }

    [Fact]
    public void A_scheduled_future_value_is_not_read_until_its_start_is_reached()
    {
        var f = new InvestigationFixture();
        f.LetterContent.Append(new Dated<string>("Brevet har bytts ut.", TimeInterval.StartingAt(new WorldInstant(1_000)), ValueSource.Authored));

        f.Clock.Now = new WorldInstant(999);
        Assert.Equal("Jag kommer på torsdag.", ((CommandOutput.SourceReading)f.Inspect(Letter).Output!).Text);
        f.Acquire(Letter, AcquisitionMethod.Photograph);
        Assert.DoesNotContain(f.Session.Journal(Player).Records, r => r.Text.Contains("bytts"));

        f.Clock.Now = new WorldInstant(1_000);
        Assert.Equal("Brevet har bytts ut.", ((CommandOutput.SourceReading)f.Inspect(Letter).Output!).Text);
        // The photograph taken earlier keeps what it captured (R25.3, R25.4).
        Assert.Equal("Jag kommer på torsdag.", Assert.Single(f.Session.Journal(Player).Records).Text);
    }

    // ---- Acquire (R24.3, R25.1, R25.3, R25.5) ----

    [Fact]
    public void Acquire_photograph_records_source_context_time_responsible_person_and_relation()
    {
        var f = new InvestigationFixture();
        f.Clock.Now = new WorldInstant(5_000);

        var result = f.Acquire(Letter, AcquisitionMethod.Photograph);

        Assert.True(result.IsAccepted);
        var acquired = Assert.IsType<DomainEvent.RecordAcquired>(Assert.Single(result.Events));
        var record = Assert.Single(f.State.Records);
        Assert.Equal(record.Id, acquired.Record);
        Assert.Equal(AcquisitionMethod.Photograph, record.Method);
        Assert.Equal(Letter, record.OriginalSource);
        Assert.Equal(Kitchen, record.LocatedAt);
        Assert.Equal(5_000, record.AcquiredAt.Milliseconds);
        Assert.Equal(Investigator, record.AcquiredBy);
        Assert.Equal("Jag kommer på torsdag.", record.Payload.CapturedText);
        var entry = Assert.Single(f.Session.Journal(Player).Records);
        Assert.Equal(record.Id, entry.Id);
        Assert.Equal(Letter, entry.OriginalSource);
    }

    [Fact]
    public void A_colleague_can_acquire_and_is_recorded_as_the_responsible_person()
    {
        var f = new InvestigationFixture();
        f.Session.Execute(new Acquire(f.NextId(), Token, Letter, AcquisitionMethod.Copy, Witness));
        Assert.Equal(Witness, Assert.Single(f.State.Records).AcquiredBy);
    }

    [Fact]
    public void An_acquired_record_keeps_its_historical_content_when_the_source_later_changes()
    {
        var f = new InvestigationFixture();
        f.Acquire(Letter, AcquisitionMethod.Photograph);
        f.LetterContent.Append(new Dated<string>("Ändrad text.", TimeInterval.StartingAt(new WorldInstant(100)), ValueSource.Authored));
        f.Clock.Now = new WorldInstant(200);

        Assert.Equal("Ändrad text.", ((CommandOutput.SourceReading)f.Inspect(Letter).Output!).Text);
        Assert.Equal("Jag kommer på torsdag.", Assert.Single(f.Session.Journal(Player).Records).Text);
    }

    [Fact]
    public void Securing_keeps_the_physical_item_and_its_photograph_as_separate_related_records()
    {
        var f = new InvestigationFixture();

        Assert.True(f.Acquire(Knife, AcquisitionMethod.Photograph).IsAccepted);
        Assert.True(f.Acquire(Knife, AcquisitionMethod.Secure).IsAccepted);

        Assert.Equal(2, f.State.Records.Count);
        Assert.NotEqual(f.State.Records[0].Id, f.State.Records[1].Id);
        Assert.All(f.State.Records, r => Assert.Equal(Knife, r.OriginalSource));
        Assert.Equal(new[] { AcquisitionMethod.Photograph, AcquisitionMethod.Secure }, f.State.Records.Select(r => r.Method));
        var source = f.State.FindSource(Knife)!;
        Assert.Equal(Custody.SecuredAtStation, source.Custody);
        Assert.Equal(Kitchen, source.LocatedAt); // the item keeps its physical state and location
        Assert.Equal(SourceState.Accessible, source.State);
    }

    [Fact]
    public void An_item_that_is_already_secured_cannot_be_secured_again()
    {
        var f = new InvestigationFixture();
        f.Acquire(Knife, AcquisitionMethod.Secure);
        var before = Fingerprint(f.State);

        var again = f.Acquire(Knife, AcquisitionMethod.Secure);

        Assert.Equal(RejectionReason.AlreadyDone, again.Reason);
        Assert.Equal(before, Fingerprint(f.State));
    }

    [Fact]
    public void A_method_the_source_does_not_offer_is_rejected_and_consumes_no_identity()
    {
        var f = new InvestigationFixture();
        var before = Fingerprint(f.State);

        var result = f.Acquire(Letter, AcquisitionMethod.Secure);

        Assert.Equal(RejectionReason.NotPossible, result.Reason);
        Assert.Equal(before, Fingerprint(f.State));
        var next = f.Acquire(Letter, AcquisitionMethod.Photograph).Events.OfType<DomainEvent.RecordAcquired>().Single();
        Assert.Equal(1, next.Record.Identity.Generated!.Counter); // the rejected command did not use counter 1
    }

    [Fact]
    public void Acquire_of_an_unknown_inaccessible_or_empty_source_is_rejected_the_same_way()
    {
        var f = new InvestigationFixture();
        var before = Fingerprint(f.State);
        var unknown = EntityId.Authored(EntityKind.Record, Authored("test:record/nothing"));

        var results = new[] { f.Acquire(unknown, AcquisitionMethod.Photograph), f.Acquire(Locked, AcquisitionMethod.Photograph), f.Acquire(Hidden, AcquisitionMethod.Photograph) };

        Assert.All(results, r =>
        {
            Assert.Equal(RejectionReason.NotAvailable, r.Reason);
            Assert.Equal(results[0].Message, r.Message);
        });
        Assert.Equal(before, Fingerprint(f.State));
    }

    [Fact]
    public void An_undefined_acquisition_method_is_an_invalid_request()
    {
        var f = new InvestigationFixture();
        var result = f.Session.Execute(new Acquire(f.NextId(), Token, Letter, (AcquisitionMethod)99, Investigator));
        Assert.Equal(RejectionReason.InvalidRequest, result.Reason);
        Assert.Empty(f.State.Records);
    }

    // ---- notes (R24.5, R27.2, R27.3) ----

    [Fact]
    public void A_note_about_an_unpreserved_document_is_a_note_and_not_an_acquired_record()
    {
        var f = new InvestigationFixture();
        f.Inspect(Letter);

        var result = f.Session.Execute(new AddNote(f.NextId(), Token, "Brevet nämner torsdag.", []));

        Assert.True(result.IsAccepted);
        var journal = f.Session.Journal(Player);
        Assert.Empty(journal.Records);
        Assert.Equal("Brevet nämner torsdag.", Assert.Single(journal.Notes).Text);
        Assert.Empty(f.State.Records);
    }

    [Fact]
    public void Editing_and_deleting_a_note_leaves_the_linked_record_unchanged()
    {
        var f = new InvestigationFixture();
        f.Acquire(Letter, AcquisitionMethod.Photograph);
        var record = f.State.Records[0];
        var noteEvent = (DomainEvent.NoteAdded)f.Session.Execute(new AddNote(f.NextId(), Token, "Första.", [record.Id])).Events.Single();

        Assert.True(f.Session.Execute(new EditNote(f.NextId(), Token, noteEvent.Note, "Ändrad.", [])).IsAccepted);
        Assert.Equal("Ändrad.", Assert.Single(f.State.Notes).Text);
        Assert.Same(record, f.State.Records[0]);

        Assert.True(f.Session.Execute(new DeleteNote(f.NextId(), Token, noteEvent.Note)).IsAccepted);
        Assert.Empty(f.State.Notes);
        Assert.Same(record, Assert.Single(f.State.Records));
        Assert.Equal("Jag kommer på torsdag.", Assert.Single(f.Session.Journal(Player).Records).Text);
    }

    [Fact]
    public void Note_commands_reject_empty_text_unknown_records_and_unknown_notes_without_changes()
    {
        var f = new InvestigationFixture();
        var before = Fingerprint(f.State);
        var unknownRecord = new RecordId(EntityIdentity.From(new GeneratedId(CareerId.Parse(CareerHex).Value, 99)));
        var unknownNote = new NoteId(EntityIdentity.From(new GeneratedId(CareerId.Parse(CareerHex).Value, 98)));

        Assert.Equal(RejectionReason.InvalidRequest, f.Session.Execute(new AddNote(f.NextId(), Token, "  ", [])).Reason);
        Assert.Equal(RejectionReason.InvalidRequest, f.Session.Execute(new AddNote(f.NextId(), Token, "text", [unknownRecord])).Reason);
        Assert.Equal(RejectionReason.NotAvailable, f.Session.Execute(new EditNote(f.NextId(), Token, unknownNote, "text", [])).Reason);
        Assert.Equal(RejectionReason.NotAvailable, f.Session.Execute(new DeleteNote(f.NextId(), Token, unknownNote)).Reason);

        Assert.Equal(before, Fingerprint(f.State));
    }

    // ---- presentation (R9.2, R9.4, R9.6, R9.9) ----

    [Fact]
    public void Presenting_a_record_or_a_statement_stores_only_the_act()
    {
        var f = new InvestigationFixture();
        f.Acquire(Letter, AcquisitionMethod.Photograph);
        var statement = Info(1);
        Assert.Equal(StatementAppendOutcome.Appended, f.Statements.Append(statement));
        f.KnownStatements.Learn(statement.Id);
        var recordsBefore = f.State.Records.ToArray();

        Assert.True(f.Session.Execute(new PresentRecord(f.NextId(), Token, f.State.Records[0].Id, Witness)).IsAccepted);
        Assert.True(f.Session.Execute(new PresentStatement(f.NextId(), Token, statement.Id, Witness)).IsAccepted);

        Assert.Equal(2, f.State.Presentations.Count);
        Assert.Equal(recordsBefore, f.State.Records);
        Assert.Same(statement, Assert.Single(f.Statements.Entries));
    }

    [Fact]
    public void Presenting_something_that_does_not_exist_is_rejected_without_changes()
    {
        var f = new InvestigationFixture();
        var before = Fingerprint(f.State);
        var gen = CareerId.Parse(CareerHex).Value;

        var record = f.Session.Execute(new PresentRecord(f.NextId(), Token, new RecordId(EntityIdentity.From(new GeneratedId(gen, 77))), Witness));
        var statement = f.Session.Execute(new PresentStatement(f.NextId(), Token, new StatementId(EntityIdentity.From(new GeneratedId(gen, 78))), Witness));

        Assert.Equal(RejectionReason.NotAvailable, record.Reason);
        Assert.Equal(RejectionReason.NotAvailable, statement.Reason);
        Assert.Equal(before, Fingerprint(f.State));
    }

    [Fact]
    public void A_statement_in_the_log_that_the_player_does_not_know_is_rejected_like_a_nonexistent_one()
    {
        var f = new InvestigationFixture();
        var hidden = Info(2);
        Assert.Equal(StatementAppendOutcome.Appended, f.Statements.Append(hidden));
        var before = Fingerprint(f.State);
        var nonexistent = new StatementId(EntityIdentity.From(new GeneratedId(CareerId.Parse(CareerHex).Value, 7_777)));

        var unknownToPlayer = f.Session.Execute(new PresentStatement(f.NextId(), Token, hidden.Id, Witness));
        var missing = f.Session.Execute(new PresentStatement(f.NextId(), Token, nonexistent, Witness));

        Assert.Equal(RejectionReason.NotAvailable, unknownToPlayer.Reason);
        Assert.Equal(missing.Reason, unknownToPlayer.Reason);
        Assert.Equal(missing.Message, unknownToPlayer.Message);
        Assert.Equal(before, Fingerprint(f.State));
        Assert.Empty(f.State.Presentations);

        // After the Player has legitimately learned it, the same statement can be presented.
        f.KnownStatements.Learn(hidden.Id);
        Assert.True(f.Session.Execute(new PresentStatement(f.NextId(), Token, hidden.Id, Witness)).IsAccepted);
    }

    [Fact]
    public void A_statement_the_player_knows_but_that_is_not_in_the_log_is_rejected()
    {
        var f = new InvestigationFixture();
        var phantom = new StatementId(EntityIdentity.From(new GeneratedId(CareerId.Parse(CareerHex).Value, 8_888)));
        f.KnownStatements.Learn(phantom);

        Assert.Equal(RejectionReason.NotAvailable, f.Session.Execute(new PresentStatement(f.NextId(), Token, phantom, Witness)).Reason);
        Assert.Empty(f.State.Presentations);
    }

    [Fact]
    public void Presenting_a_record_requires_an_acquired_record_and_a_read_source_is_not_one()
    {
        var f = new InvestigationFixture();
        f.Inspect(Letter); // read, not acquired
        var gen = CareerId.Parse(CareerHex).Value;

        Assert.Equal(RejectionReason.NotAvailable, f.Session.Execute(new PresentRecord(f.NextId(), Token, new RecordId(EntityIdentity.From(new GeneratedId(gen, 1))), Witness)).Reason);
        Assert.Empty(f.State.Presentations);

        f.Acquire(Letter, AcquisitionMethod.Photograph);
        Assert.True(f.Session.Execute(new PresentRecord(f.NextId(), Token, f.State.Records[0].Id, Witness)).IsAccepted);
    }

    // ---- authored capture areas (R24.3) and discovery context (R25.1) ----

    [Fact]
    public void A_photograph_of_an_area_stores_only_that_area_and_not_the_whole_document()
    {
        var f = new InvestigationFixture();

        var result = f.AcquireArea(Diary, Page1);

        Assert.True(result.IsAccepted);
        var record = Assert.Single(f.State.Records);
        Assert.Equal("Sida 1: Anna var här.", record.Payload.CapturedText);
        Assert.Equal(Page1, record.Payload.Area);
        Assert.DoesNotContain("Dörren", record.Payload.CapturedText);
        var entry = Assert.Single(f.Session.Journal(Player).Records);
        Assert.Equal("Sida 1: Anna var här.", entry.Text);
        Assert.Equal(Page1, entry.Area);
        Assert.Equal(Diary, entry.OriginalSource);
    }

    [Fact]
    public void A_second_area_is_a_separate_record_and_the_first_is_unchanged()
    {
        var f = new InvestigationFixture();
        f.AcquireArea(Diary, Page1);
        var first = f.State.Records[0];

        f.AcquireArea(Diary, Page2);

        Assert.Equal(2, f.State.Records.Count);
        Assert.Same(first, f.State.Records[0]);
        Assert.NotEqual(f.State.Records[0].Id, f.State.Records[1].Id);
        Assert.Equal(new[] { "Sida 1: Anna var här.", "Sida 2: Dörren var olåst." }, f.Session.Journal(Player).Records.Select(r => r.Text));
        Assert.DoesNotContain(f.Session.Journal(Player).Records, r => r.Text.Contains("Ny anteckning"));
    }

    [Fact]
    public void A_photograph_without_an_area_keeps_capturing_the_whole_content()
    {
        var f = new InvestigationFixture();
        f.Acquire(Diary, AcquisitionMethod.Photograph);

        var record = Assert.Single(f.State.Records);
        Assert.Null(record.Payload.Area);
        Assert.Equal("Sida 1: Anna var här. Sida 2: Dörren var olåst.", record.Payload.CapturedText);
    }

    [Fact]
    public void A_scheduled_area_value_cannot_be_captured_before_its_start_and_looks_like_an_unknown_area()
    {
        var f = new InvestigationFixture();
        var before = Fingerprint(f.State);

        var early = f.AcquireArea(Diary, Page3); // starts at 5000, the clock is 0
        var unknown = f.AcquireArea(Diary, NoSuchArea);

        Assert.Equal(RejectionReason.NotAvailable, early.Reason);
        Assert.Equal(early.Message, unknown.Message);
        Assert.Equal(early.Reason, unknown.Reason);
        Assert.Equal(before, Fingerprint(f.State));
        Assert.Empty(f.Session.Journal(Player).Records);

        f.Clock.Now = new WorldInstant(5_000);
        Assert.True(f.AcquireArea(Diary, Page3).IsAccepted);
        Assert.Equal("Sida 3: Ny anteckning.", Assert.Single(f.Session.Journal(Player).Records).Text);
    }

    [Fact]
    public void An_area_capture_uses_the_area_content_valid_now_and_keeps_it_when_the_area_later_changes()
    {
        var f = new InvestigationFixture();
        f.AcquireArea(Diary, Page2);
        f.Page2Content.Append(new Dated<string>("Sida 2: Dörren var låst.", TimeInterval.StartingAt(new WorldInstant(100)), ValueSource.Authored));
        f.Clock.Now = new WorldInstant(200);

        f.AcquireArea(Diary, Page2);

        Assert.Equal(new[] { "Sida 2: Dörren var olåst.", "Sida 2: Dörren var låst." }, f.Session.Journal(Player).Records.Select(r => r.Text));
    }

    [Fact]
    public void An_area_is_only_meaningful_for_a_photograph_and_a_source_can_require_an_area()
    {
        var f = new InvestigationFixture();
        var copyWithArea = f.Session.Execute(new Acquire(f.NextId(), Token, Diary, AcquisitionMethod.Copy, Investigator, Page1));
        Assert.Equal(RejectionReason.NotPossible, copyWithArea.Reason);
        Assert.Empty(f.State.Records);

        var page = new History<string>();
        page.Append(new Dated<string>("Del A.", TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
        var content = new History<string>();
        content.Append(new Dated<string>("Hela.", TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
        var state = new InvestigationState([new Source(Letter, SourceKind.Document, Kitchen, SourceState.Accessible, Custody.InSitu,
            AcquisitionMethods.Photograph, content, [new CaptureArea(Page1, page)], allowsWholeCapture: false)]);
        var session = new GameSession(Token, f.Clock, state, f.Statements, new SequentialGeneratedIdSource(CareerId.Parse(CareerHex).Value));

        Assert.Equal(RejectionReason.NotPossible, session.Execute(new Acquire(new CommandId(1), Token, Letter, AcquisitionMethod.Photograph, Investigator)).Reason);
        Assert.True(session.Execute(new Acquire(new CommandId(2), Token, Letter, AcquisitionMethod.Photograph, Investigator, Page1)).IsAccepted);
        Assert.Equal("Del A.", Assert.Single(state.Records).Payload.CapturedText);
    }

    [Fact]
    public void Duplicate_capture_areas_on_one_source_are_refused_at_construction()
    {
        var content = new History<string>();
        Assert.Throws<ArgumentException>(() => new Source(Letter, SourceKind.Document, Kitchen, SourceState.Accessible, Custody.InSitu,
            AcquisitionMethods.Photograph, content, [new CaptureArea(Page1, content), new CaptureArea(Page1, content)]));
    }

    [Fact]
    public void The_authored_context_text_is_copied_into_the_record_and_the_journal()
    {
        var f = new InvestigationFixture();
        f.AcquireArea(Diary, Page1);

        Assert.Equal(DiaryContext, f.State.Records[0].ContextText);
        Assert.Equal(DiaryContext, Assert.Single(f.Session.Journal(Player).Records).ContextText);
        f.Acquire(Letter, AcquisitionMethod.Photograph);
        Assert.Null(f.State.Records[1].ContextText);
    }

    // ---- self-contained records (R25.3, R25.4) ----

    [Fact]
    public void Later_changes_to_a_source_never_change_a_journal_entry()
    {
        var f = new InvestigationFixture();
        f.Acquire(Diary, AcquisitionMethod.Copy);
        f.AcquireArea(Diary, Page2);
        var before = f.Session.Journal(Player).Records.ToList();

        f.DiaryContent.Append(new Dated<string>("Helt ny text.", TimeInterval.StartingAt(new WorldInstant(100)), ValueSource.Authored));
        f.Page2Content.Append(new Dated<string>("Sida 2: Utbytt.", TimeInterval.StartingAt(new WorldInstant(100)), ValueSource.Authored));
        f.Clock.Now = new WorldInstant(10_000);
        f.Acquire(Diary, AcquisitionMethod.Photograph);

        Assert.Equal(before, f.Session.Journal(Player).Records.Take(2).ToList());
    }

    // ---- session boundary (R16.2 to R16.6) ----

    [Fact]
    public void A_command_for_another_session_is_stale_and_changes_nothing()
    {
        var f = new InvestigationFixture();
        var before = Fingerprint(f.State);
        var other = new SessionToken(Guid.Parse("22222222-2222-2222-2222-222222222222"));

        var result = f.Session.Execute(new Acquire(f.NextId(), other, Letter, AcquisitionMethod.Photograph, Investigator));

        Assert.Equal(RejectionReason.StaleSession, result.Reason);
        Assert.Equal(before, Fingerprint(f.State));
    }

    [Fact]
    public void Concurrent_commands_are_serialised_and_every_one_gets_a_unique_identity()
    {
        var f = new InvestigationFixture();
        var results = new CommandResult[200];

        Parallel.For(0, results.Length, i =>
            results[i] = f.Session.Execute(new AddNote(new CommandId(i), Token, "n" + i, [])));

        Assert.All(results, r => Assert.True(r.IsAccepted));
        Assert.Equal(200, f.State.Notes.Count);
        Assert.Equal(200, f.State.Notes.Select(n => n.Id).Distinct().Count());
    }

    [Fact]
    public void Rejection_messages_are_Swedish_fixed_per_reason_and_name_nothing()
    {
        foreach (var reason in Enum.GetValues<RejectionReason>())
        {
            var message = RejectionMessages.For(reason);
            Assert.False(string.IsNullOrWhiteSpace(message));
            Assert.DoesNotContain("test:", message, StringComparison.Ordinal);
            Assert.EndsWith(".", message, StringComparison.Ordinal);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => RejectionMessages.For((RejectionReason)99));
    }

    // ---- projection per viewer (R16.4, R27.6 open) ----

    [Fact]
    public void Only_the_Player_sees_the_journal_at_this_milestone()
    {
        var f = new InvestigationFixture();
        f.Acquire(Letter, AcquisitionMethod.Photograph);
        f.Session.Execute(new AddNote(f.NextId(), Token, "Anteckning.", []));

        Assert.NotEmpty(f.Session.Journal(Player).Records);
        Assert.Same(JournalView.Empty, f.Session.Journal(new ViewerContext.Colleague(Witness)));
        Assert.Same(JournalView.Empty, f.Session.Journal(new ViewerContext.Interviewee(Witness)));
    }

    [Fact]
    public void The_journal_lists_records_in_acquisition_order_and_is_a_snapshot()
    {
        var f = new InvestigationFixture();
        f.Acquire(Knife, AcquisitionMethod.Photograph);
        f.Acquire(Letter, AcquisitionMethod.Copy);
        var view = f.Session.Journal(Player);
        f.Acquire(Letter, AcquisitionMethod.Photograph);

        Assert.Equal(new[] { AcquisitionMethod.Photograph, AcquisitionMethod.Copy }, view.Records.Select(r => r.Method));
        Assert.Equal(3, f.Session.Journal(Player).Records.Count);
    }

    private static Statement Info(long counter) =>
        new(new StatementId(EntityIdentity.From(new GeneratedId(CareerId.Parse(CareerHex).Value, 5_000 + counter))),
            Witness,
            StatementKind.Assertion,
            [new Assertion(new PropositionId(Authored("test:prop/p")), Polarity.Affirms)],
            Known.Unknown<TimeKnown>(),
            new WorldInstant(1),
            Certainty.Medium,
            AssertionMode.Belief);
}
