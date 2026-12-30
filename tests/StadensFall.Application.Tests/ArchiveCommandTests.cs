using StadensFall.Application.Commands;
using StadensFall.Application.Queries;
using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using StadensFall.TestSupport.Archive;
using Xunit;
using static StadensFall.TestSupport.Archive.ArchiveFixture;

namespace StadensFall.Application.Tests;

/// <summary>
/// Explicit acquisition of police archive records through the command boundary (task 2.23, R28.3, R28.12, R28.13, R28.15, R28.16, R24.1). The session opens an entry at the present time
/// under the present permissions of the moment, never from a cached earlier answer, and an acquired record keeps its archive identity as an immutable snapshot.
/// </summary>
public sealed class ArchiveCommandTests
{
    private static readonly EntityId Station = EntityId.Authored(EntityKind.Building, Id("test:building/polisstationen"));

    private sealed class Rig
    {
        public Rig(bool withArchive = true)
        {
            Store = Store();
            var contentLock = ContentLock.Create(
                [new LockedPackage(Id("pkg:a"), 1, new string('a', 64))], null, new LockedMystery(Case1, Id("pkg:a"), 1), null, null, null, SetForCase1(Store.Current), 2, "2026f");
            Archive = new PoliceArchive(Store);
            Clock.Now = new WorldInstant(1_500_000);
            var access = withArchive ? new ArchiveAccess(Archive, contentLock, () => Timeline, () => Permissions) : null;
            Session = new GameSession(
                InvestigationFixture.Token, Clock, State, new StatementLog(), new SequentialGeneratedIdSource(CareerId.Parse(InvestigationFixture.CareerHex).Value), Diagnostics, archive: access);
            Lock = contentLock;
        }

        public RecordingDiagnostics Diagnostics { get; } = new();

        public ArchiveContentStore Store { get; }

        public PoliceArchive Archive { get; }

        public ContentLock Lock { get; }

        public TestClock Clock { get; } = new();

        public InvestigationState State { get; } = new([]);

        public GameSession Session { get; }

        public CareerTimeline Timeline { get; set; } = EmptyTimeline();

        public PermissionView Permissions { get; set; } = PermissionView.None;

        private long _command;

        public CommandResult Acquire(AuthoredId file) =>
            Session.Execute(new AcquireArchiveRecord(new CommandId(++_command), InvestigationFixture.Token, ArchiveEntryId.Authored(file), Station, InvestigationFixture.Investigator));

        public JournalView Journal() => Session.Journal(new ViewerContext.Player());
    }

    [Fact]
    public void Searching_and_opening_acquire_nothing_and_only_the_explicit_command_creates_a_record()
    {
        var rig = new Rig();
        var before = InvestigationFixture.Fingerprint(rig.State);
        var hits = rig.Archive.Search(new ArchiveQuery(), rig.Lock, rig.Timeline, rig.Clock.Now, rig.Permissions);
        Assert.NotEmpty(hits.Hits);
        Assert.NotNull(rig.Archive.Open(hits.Hits[0].Id, rig.Lock, rig.Timeline, rig.Clock.Now, rig.Permissions));
        Assert.Empty(rig.Journal().Records);
        Assert.Equal(before, InvestigationFixture.Fingerprint(rig.State));

        var result = rig.Acquire(OrdinaryFile);
        Assert.True(result.IsAccepted);
        var record = Assert.Single(rig.Journal().Records);
        Assert.Equal(ArchiveEntryId.Authored(OrdinaryFile), record.ArchiveEntry);
        Assert.Equal(AcquisitionMethod.Copy, record.Method);
        Assert.Null(record.OriginalSource);
        Assert.Equal(Station, record.LocatedAt);
        Assert.Equal(Ordinary().Text, record.Text);
        Assert.Equal("Ur polisens arkiv.", record.ContextText);
        Assert.Equal(new WorldInstant(1_500_000), record.AcquiredAt);
        Assert.Equal(record.Id, Assert.IsType<DomainEvent.RecordAcquired>(Assert.Single(result.Events)).Record);
    }

    [Fact]
    public void An_entry_that_is_unauthorised_missing_outside_the_Case_or_without_an_archive_is_rejected_alike_and_changes_nothing()
    {
        var rig = new Rig();
        var before = InvestigationFixture.Fingerprint(rig.State);
        var unauthorised = rig.Acquire(RestrictedFile);
        var outsideCase = rig.Acquire(LaterFile);
        var noRule = rig.Acquire(NoRuleFile);
        var unknown = rig.Acquire(Id("test:archive/finns-inte"));
        var noArchive = new Rig(withArchive: false).Acquire(OrdinaryFile);
        foreach (var result in new[] { unauthorised, outsideCase, noRule, unknown, noArchive })
        {
            Assert.False(result.IsAccepted);
            Assert.Equal(RejectionReason.NotAvailable, result.Reason);
            Assert.Equal(RejectionMessages.For(RejectionReason.NotAvailable), result.Message!.Text);
        }

        Assert.Equal(before, InvestigationFixture.Fingerprint(rig.State));
        Assert.Empty(rig.Journal().Records);

        // a request without an entry is invalid and also changes nothing
        var invalid = rig.Session.Execute(new AcquireArchiveRecord(new CommandId(99), InvestigationFixture.Token, null!, Station, InvestigationFixture.Investigator));
        Assert.Equal(RejectionReason.InvalidRequest, invalid.Reason);
        Assert.Equal(before, InvestigationFixture.Fingerprint(rig.State));

        // the consultation place is supplied by the caller and never defaulted or invented: without it the acquisition is invalid and nothing is created
        var noPlace = rig.Session.Execute(new AcquireArchiveRecord(new CommandId(100), InvestigationFixture.Token, ArchiveEntryId.Authored(OrdinaryFile), null!, InvestigationFixture.Investigator));
        Assert.Equal(RejectionReason.InvalidRequest, noPlace.Reason);
        Assert.Equal(before, InvestigationFixture.Fingerprint(rig.State));
        Assert.Empty(rig.Journal().Records);
    }

    [Fact]
    public void Missing_locked_archive_content_is_rejected_as_not_available_changes_nothing_substitutes_nothing_and_records_the_cause()
    {
        var rig = new Rig();
        var locked = rig.Lock.ArchiveEntries.Single(e => e.Entry == OrdinaryFile);

        // an acquired record from before the content went missing is kept as it was
        Assert.True(rig.Acquire(EarlierPermittedFile).IsAccepted);
        var kept = Assert.Single(rig.Journal().Records);

        // the exact locked revision is removed and a correction is installed: the lock must not be served the correction
        Assert.True(rig.Store.RemoveRevision(OrdinaryFile, locked.Digest));
        rig.Store.Install(Ordinary("En rättad text som aldrig får ersätta den låsta."));
        Assert.Equal([locked], rig.Archive.MissingEntries(rig.Lock));

        var before = InvestigationFixture.Fingerprint(rig.State);
        var details = rig.Diagnostics.Details.Count;
        var missing = rig.Acquire(OrdinaryFile);
        var unrelated = rig.Acquire(EarlierPermittedFile);

        // the player-facing answer is the common one, for the missing entry and for an entry whose own content is installed (the archive as a whole is not opened)
        foreach (var result in new[] { missing, unrelated })
        {
            Assert.False(result.IsAccepted);
            Assert.Equal(RejectionReason.NotAvailable, result.Reason);
            Assert.Equal(RejectionMessages.For(RejectionReason.NotAvailable), result.Message!.Text);
            Assert.Empty(result.Events);
        }

        Assert.Equal(before, InvestigationFixture.Fingerprint(rig.State));
        Assert.Equal(kept, Assert.Single(rig.Journal().Records));
        Assert.DoesNotContain(rig.Journal().Records, r => r.Text.Contains("rättad", StringComparison.Ordinal));

        // the specific cause (the missing locked revision) is in the developer log only
        var logged = rig.Diagnostics.Details.Skip(details).ToList();
        Assert.Contains(logged, d => d.StartsWith(nameof(AcquireArchiveRecord), StringComparison.Ordinal) && d.Contains("Locked archive content is missing", StringComparison.Ordinal)
            && d.Contains(OrdinaryFile.Value, StringComparison.Ordinal) && d.Contains(locked.Digest, StringComparison.Ordinal));
        Assert.DoesNotContain(OrdinaryFile.Value, missing.Message!.Text, StringComparison.Ordinal);

        // installing the exact locked revision again restores the archive: nothing was lost or replaced
        rig.Store.Install(Ordinary());
        Assert.Empty(rig.Archive.MissingEntries(rig.Lock));
        Assert.True(rig.Acquire(OrdinaryFile).IsAccepted);
        Assert.Equal(Ordinary().Text, rig.Journal().Records[^1].Text);
    }

    [Fact]
    public void A_permission_is_read_at_the_moment_of_the_command_and_an_acquired_record_survives_its_loss_and_later_corrections()
    {
        var rig = new Rig();
        Assert.False(rig.Acquire(RestrictedFile).IsAccepted);

        rig.Permissions = new PermissionView([RestrictedAccess]);
        Assert.True(rig.Acquire(RestrictedFile).IsAccepted);
        var acquired = Assert.Single(rig.Journal().Records);

        // the permission is lost, the file is corrected and the lock stays: a new acquisition is refused, the record is unchanged (R28.14, R28.16, R25.3)
        rig.Permissions = PermissionView.None;
        rig.Store.Install(new AuthoredHistoricalFile(RestrictedFile, "Brand vid hamnen 2003 (rättad)", "Annan text.", new ArchiveAvailability(new WorldInstant(0), null, null), RestrictedAccess));
        Assert.False(rig.Acquire(RestrictedFile).IsAccepted);
        var after = Assert.Single(rig.Journal().Records);
        Assert.Equal(acquired, after);
        Assert.Equal(ArchiveEntryId.Authored(RestrictedFile), after.ArchiveEntry);
        Assert.Equal(Restricted().Text, after.Text);
    }

    [Fact]
    public void An_acquired_archive_record_can_be_presented_and_a_played_case_record_keeps_its_own_identity()
    {
        var rig = new Rig { Timeline = TimelineAfterCase1() };
        rig.Clock.Now = new WorldInstant(4_500_000);
        var played = Played(Revision2).EntryId;
        Assert.True(rig.Session.Execute(new AcquireArchiveRecord(new CommandId(1), InvestigationFixture.Token, played, Station, InvestigationFixture.Investigator)).IsAccepted);
        var record = Assert.Single(rig.Journal().Records);
        Assert.Equal(played, record.ArchiveEntry);
        Assert.Equal(ArchiveSource.PlayedCaseRecord, record.ArchiveEntry!.Source);

        var presented = rig.Session.Execute(new PresentRecord(new CommandId(2), InvestigationFixture.Token, record.Id, InvestigationFixture.Witness));
        Assert.True(presented.IsAccepted);
    }
}
