using System.Reflection;
using CsCheck;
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
/// Task 2.24, Property 10 (reading is not acquiring, and acquired records are immutable; requirements R24.1, R24.2, R25.3, R27.3, R34.5) and the acquisition part of the
/// Property 8 retest with real archive records under a real <see cref="ContentLock"/> (R28.3, R28.8, R28.9, R28.16). Everything runs through the real <see cref="GameSession"/>
/// command and query boundary, the real <see cref="InvestigationState"/>, the real <see cref="PoliceArchive"/> and the archive fixture of task 2.23. Nothing is mocked.
/// <para>
/// <b>Method.</b> A property takes one integer seed and builds a scenario from it. The oracle is a model written from the generated operations and never from the code under test:
/// the Journal must equal, entry by entry, the records that the accepted acquisition commands made, as the model builds them from the authored fixture texts and the clock at the
/// moment of the command. Changes to sources are applied by direct call (content histories by <c>History.Record</c>, location, state, custody and removal of a source by a test-only
/// reflection helper, because the production state has no such operation before the scheduler of task 6.x). The scheduler-driven re-run is task 6.22.
/// </para>
/// <para>
/// Scope: Property 9 (task 2.25) and Property 45 (task 2.26) are not written here. A permission loss is applied only to show that an acquired record stays unchanged (R28.16).
/// </para>
/// </summary>
public sealed class ReadingVersusAcquiringPropertyTests
{
    private const int Iterations = 120;

    private static readonly EntityId Station = EntityId.Authored(EntityKind.Building, Id("test:building/polisstationen"));

    private static readonly EntityId Cellar = EntityId.Authored(EntityKind.Location, Id("test:location/kallaren"));

    private const string LetterInitial = "Jag kommer på torsdag.";
    private const string DiaryInitial = "Sida 1: Anna var här. Sida 2: Dörren var olåst.";
    private const string Page1Text = "Sida 1: Anna var här.";
    private const string Page2Initial = "Sida 2: Dörren var olåst.";
    private const string Page3Text = "Sida 3: Ny anteckning.";
    private const string KnifeText = "En kökskniv med trähandtag.";

    // ==== the rig: the real session over the fixture sources, with the archive of task 2.23 under a real lock =====================================

    private sealed class Rig
    {
        private long _command;

        public Rig(ArchiveContentStore? content = null)
        {
            Content = content ?? Store();
            Lock = ContentLock.Create(
                [new LockedPackage(Id("pkg:a"), 1, new string('a', 64))], null, new LockedMystery(Case1, Id("pkg:a"), 1), null, null, null, SetForCase1(Content.Current), 2, "2026f");
            Archive = new PoliceArchive(Content);
            F.Clock.Now = new WorldInstant(1_500_000);
            Session = new GameSession(
                InvestigationFixture.Token,
                F.Clock,
                F.State,
                F.Statements,
                new SequentialGeneratedIdSource(CareerId.Parse(InvestigationFixture.CareerHex).Value),
                archive: new ArchiveAccess(Archive, Lock, () => Timeline, () => Permissions));
        }

        public InvestigationFixture F { get; } = new();

        public ArchiveContentStore Content { get; }

        public PoliceArchive Archive { get; }

        public ContentLock Lock { get; }

        public GameSession Session { get; }

        public CareerTimeline Timeline { get; set; } = EmptyTimeline();

        public PermissionView Permissions { get; set; } = PermissionView.None;

        public InvestigationState State => F.State;

        public TestClock Clock => F.Clock;

        private CommandId Next() => new(++_command);

        public CommandResult Inspect(EntityId source) => Session.Execute(new InspectSource(Next(), InvestigationFixture.Token, source));

        public CommandResult Acquire(EntityId source, AcquisitionMethod method, CaptureAreaId? area = null) =>
            Session.Execute(new Acquire(Next(), InvestigationFixture.Token, source, method, InvestigationFixture.Investigator, area));

        public CommandResult AcquireArea(EntityId source, CaptureAreaId area) => Acquire(source, AcquisitionMethod.Photograph, area);

        public CommandResult AcquireArchive(ArchiveEntryId entry) =>
            Session.Execute(new AcquireArchiveRecord(Next(), InvestigationFixture.Token, entry, Station, InvestigationFixture.Investigator));

        public CommandResult AddNote(string text, IReadOnlyList<RecordId> links) => Session.Execute(new AddNote(Next(), InvestigationFixture.Token, text, links));

        public CommandResult EditNote(NoteId note, string text, IReadOnlyList<RecordId> links) =>
            Session.Execute(new EditNote(Next(), InvestigationFixture.Token, note, text, links));

        public CommandResult DeleteNote(NoteId note) => Session.Execute(new DeleteNote(Next(), InvestigationFixture.Token, note));

        public JournalView Journal() => Session.Journal(new ViewerContext.Player());

        public void Advance(long milliseconds) => Clock.Now = new WorldInstant(Clock.Now.Milliseconds + milliseconds);

        /// <summary>Everything that a consumer can read from the archive without acquiring: searches with several terms and the opening of every fixture entry.</summary>
        public void ReadArchive(PermissionView? as_ = null)
        {
            foreach (var term in new string?[] { null, "hamnen", "akt" })
            {
                Archive.Search(new ArchiveQuery(term), Lock, Timeline, Clock.Now, as_ ?? Permissions);
            }

            foreach (var id in AllFiles().Select(f => f.EntryId).Append(Played(Revision2).EntryId))
            {
                Archive.Open(id, Lock, Timeline, Clock.Now, as_ ?? Permissions);
            }
        }
    }

    /// <summary>
    /// Direct-call changes to a source that the production state has no operation for yet (a move, a loss of access, a removal, a custody change). Test-only reflection on the
    /// private source table, so no production API is added for a test.
    /// </summary>
    private static class SourceMutation
    {
        private static Dictionary<EntityId, Source> Table(InvestigationState state) =>
            (Dictionary<EntityId, Source>)typeof(InvestigationState).GetField("_sources", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(state)!;

        public static void Replace(InvestigationState state, EntityId id, Func<Source, Source> change)
        {
            var table = Table(state);
            if (table.TryGetValue(id, out var source))
            {
                table[id] = change(source);
            }
        }

        public static void Remove(InvestigationState state, EntityId id) => Table(state).Remove(id);

        public static Source Rebuild(Source s, EntityId? at = null, SourceState? state = null, Custody? custody = null) =>
            new(s.Id, s.Kind, at ?? s.LocatedAt, state ?? s.State, custody ?? s.Custody, s.Permitted, s.Content, s.CaptureAreas, s.AllowsWholeCapture, s.ContextText);
    }

    // ==== the driver: performs steps and checks them against the model =============================================================================

    private enum Acq
    {
        LetterPhoto,
        LetterCopy,
        DiaryWhole,
        DiaryPage1,
        DiaryPage2,
        DiaryPage3,
        DiaryCopy,
        KnifePhoto,
        KnifeSecure,
        ArchiveOrdinary,
        ArchiveRestricted,
        ArchivePlayed,
    }

    private sealed class Driver(Rig rig)
    {
        public Rig Rig { get; } = rig;

        /// <summary>The Journal records that the model expects, built at the moment of each accepted acquisition.</summary>
        public List<JournalRecordEntry> Expected { get; } = [];

        public List<(NoteId Id, string Text, List<RecordId> Links)> Notes { get; } = [];

        public string LetterText { get; set; } = LetterInitial;

        public string DiaryText { get; set; } = DiaryInitial;

        public string Page2Text { get; set; } = Page2Initial;

        public bool KnifeSecured { get; set; }

        public HashSet<EntityId> Unreadable { get; } = [];

        public string Fingerprint() => InvestigationFixture.Fingerprint(Rig.State);

        private JournalRecordEntry Entry(
            RecordId id, AcquisitionMethod method, EntityId? source, EntityId at, string text, CaptureAreaId? area = null, string? context = null, ArchiveEntryId? archive = null) =>
            new(id, method, source, at, Rig.Clock.Now, InvestigationFixture.Investigator, text, area, context, archive);

        /// <summary>Performs one acquisition command with an independent prediction of the outcome and of the record it makes. Only meant for sources that are still readable.</summary>
        public string? Acquire(Acq acquisition)
        {
            var now = Rig.Clock.Now;
            var before = Fingerprint();
            var predicted = true;
            var reason = RejectionReason.NotAvailable;
            CommandResult result;
            Func<RecordId, JournalRecordEntry> expected;
            switch (acquisition)
            {
                case Acq.LetterPhoto:
                    result = Rig.Acquire(InvestigationFixture.Letter, AcquisitionMethod.Photograph);
                    expected = id => Entry(id, AcquisitionMethod.Photograph, InvestigationFixture.Letter, InvestigationFixture.Kitchen, LetterText);
                    break;
                case Acq.LetterCopy:
                    result = Rig.Acquire(InvestigationFixture.Letter, AcquisitionMethod.Copy);
                    expected = id => Entry(id, AcquisitionMethod.Copy, InvestigationFixture.Letter, InvestigationFixture.Kitchen, LetterText);
                    break;
                case Acq.DiaryWhole:
                    result = Rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Photograph);
                    expected = id => Entry(id, AcquisitionMethod.Photograph, InvestigationFixture.Diary, InvestigationFixture.Kitchen, DiaryText, null, InvestigationFixture.DiaryContext);
                    break;
                case Acq.DiaryCopy:
                    result = Rig.Acquire(InvestigationFixture.Diary, AcquisitionMethod.Copy);
                    expected = id => Entry(id, AcquisitionMethod.Copy, InvestigationFixture.Diary, InvestigationFixture.Kitchen, DiaryText, null, InvestigationFixture.DiaryContext);
                    break;
                case Acq.DiaryPage1:
                    result = Rig.AcquireArea(InvestigationFixture.Diary, InvestigationFixture.Page1);
                    expected = id => Entry(id, AcquisitionMethod.Photograph, InvestigationFixture.Diary, InvestigationFixture.Kitchen, Page1Text, InvestigationFixture.Page1, InvestigationFixture.DiaryContext);
                    break;
                case Acq.DiaryPage2:
                    result = Rig.AcquireArea(InvestigationFixture.Diary, InvestigationFixture.Page2);
                    expected = id => Entry(id, AcquisitionMethod.Photograph, InvestigationFixture.Diary, InvestigationFixture.Kitchen, Page2Text, InvestigationFixture.Page2, InvestigationFixture.DiaryContext);
                    break;
                case Acq.DiaryPage3:
                    result = Rig.AcquireArea(InvestigationFixture.Diary, InvestigationFixture.Page3);
                    expected = id => Entry(id, AcquisitionMethod.Photograph, InvestigationFixture.Diary, InvestigationFixture.Kitchen, Page3Text, InvestigationFixture.Page3, InvestigationFixture.DiaryContext);
                    break;
                case Acq.KnifePhoto:
                    result = Rig.Acquire(InvestigationFixture.Knife, AcquisitionMethod.Photograph);
                    expected = id => Entry(id, AcquisitionMethod.Photograph, InvestigationFixture.Knife, InvestigationFixture.Kitchen, KnifeText);
                    break;
                case Acq.KnifeSecure:
                    predicted = !KnifeSecured;
                    reason = RejectionReason.AlreadyDone;
                    result = Rig.Acquire(InvestigationFixture.Knife, AcquisitionMethod.Secure);
                    expected = id => Entry(id, AcquisitionMethod.Secure, InvestigationFixture.Knife, InvestigationFixture.Kitchen, KnifeText);
                    break;
                case Acq.ArchiveOrdinary:
                    result = Rig.AcquireArchive(Ordinary().EntryId);
                    expected = id => Entry(id, AcquisitionMethod.Copy, null, Station, Ordinary().Text, null, "Ur polisens arkiv.", Ordinary().EntryId);
                    break;
                case Acq.ArchiveRestricted:
                    predicted = Rig.Permissions.Has(RestrictedAccess);
                    result = Rig.AcquireArchive(Restricted().EntryId);
                    expected = id => Entry(id, AcquisitionMethod.Copy, null, Station, Restricted().Text, null, null, Restricted().EntryId);
                    break;
                case Acq.ArchivePlayed:
                    predicted = Rig.Timeline.Revision == Revision2 && now >= new WorldInstant(4_000_000);
                    result = Rig.AcquireArchive(Played(Revision2).EntryId);
                    expected = id => Entry(id, AcquisitionMethod.Copy, null, Station, Played(Revision2).Text, null, null, Played(Revision2).EntryId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(acquisition), acquisition, null);
            }

            if (result.IsAccepted != predicted)
            {
                return $"{acquisition}: predicted {(predicted ? "accepted" : "rejected")} but the command was {result.Status}";
            }

            if (!predicted)
            {
                return result.Reason != reason || Fingerprint() != before ? $"{acquisition}: a refusal must give {reason} and change nothing" : null;
            }

            var id = Assert.IsType<DomainEvent.RecordAcquired>(Assert.Single(result.Events)).Record;
            if (acquisition == Acq.KnifeSecure)
            {
                KnifeSecured = true;
            }

            Expected.Add(expected(id));
            return null;
        }

        /// <summary>The Journal and the state hold exactly the records of the accepted acquisitions, unchanged, and exactly the notes of the model.</summary>
        public string? Verify()
        {
            var journal = Rig.Journal();
            if (!journal.Records.SequenceEqual(Expected))
            {
                return $"the Journal records differ from the model:\n{string.Join("\n", journal.Records)}\n--- expected ---\n{string.Join("\n", Expected)}";
            }

            if (Rig.State.Records.Count != Expected.Count || !Rig.State.Records.Select(r => r.Id).SequenceEqual(Expected.Select(e => e.Id)))
            {
                return "the state holds other records than the model expects";
            }

            for (var i = 0; i < Expected.Count; i++)
            {
                var record = Rig.State.Records[i];
                var entry = Expected[i];
                if (record.Payload.CapturedText != entry.Text || record.Payload.Area != entry.Area || record.ContextText != entry.ContextText || record.ArchiveEntry != entry.ArchiveEntry
                    || record.OriginalSource != entry.OriginalSource || record.LocatedAt != entry.LocatedAt || record.AcquiredAt != entry.AcquiredAt)
                {
                    return $"record {record.Id} changed";
                }
            }

            if (journal.Notes.Count != Notes.Count)
            {
                return "the notes differ from the model";
            }

            for (var i = 0; i < Notes.Count; i++)
            {
                if (journal.Notes[i].Id != Notes[i].Id || journal.Notes[i].Text != Notes[i].Text || !journal.Notes[i].LinkedRecords.SequenceEqual(Notes[i].Links))
                {
                    return "a note differs from the model";
                }
            }

            return null;
        }

        /// <summary>The prediction of a reading: the model text, or a refusal that is the same for every cause.</summary>
        public string? Inspect(EntityId source)
        {
            var before = Fingerprint();
            var result = Rig.Inspect(source);
            var text = source.Equals(InvestigationFixture.Letter) ? LetterText : source.Equals(InvestigationFixture.Diary) ? DiaryText : KnifeText;
            if (Unreadable.Contains(source))
            {
                if (result.IsAccepted || result.Reason != RejectionReason.NotAvailable)
                {
                    return $"reading {source} should be refused as not available";
                }
            }
            else if (!result.IsAccepted || Assert.IsType<CommandOutput.SourceReading>(result.Output).Text != text || result.Events.Count != 0)
            {
                return $"reading {source} should give the model text and no event";
            }

            return Fingerprint() != before ? $"reading {source} changed the state" : null;
        }
    }

    // ==== Property 10, part 1: reading, searching and opening acquire nothing, and only an accepted acquisition command adds a record =================

    private enum ReadStep
    {
        InspectLetter,
        InspectDiary,
        InspectKnife,
        InspectLocked,
        InspectHidden,
        InspectUnknown,
        ArchiveSearch,
        ArchiveOpen,
        ReadJournal,
        ReadAsOtherPermissions,
        Advance,
        DeteriorateLetter,
        TogglePermission,
        SwitchTimeline,
        Acquire,
    }

    private static readonly ReadStep[] ReadingOnly =
    [
        ReadStep.InspectLetter, ReadStep.InspectDiary, ReadStep.InspectKnife, ReadStep.InspectLocked, ReadStep.InspectHidden, ReadStep.InspectUnknown,
        ReadStep.ArchiveSearch, ReadStep.ArchiveOpen, ReadStep.ReadJournal, ReadStep.ReadAsOtherPermissions,
    ];

    private static string? CheckReading(int seed, bool readingOnly)
    {
        var r = new Random(seed);
        var d = new Driver(new Rig());
        var steps = Enum.GetValues<ReadStep>().Where(s => !readingOnly || ReadingOnly.Contains(s)).ToArray();
        var unknown = EntityId.Authored(EntityKind.Record, Id("test:record/finns-inte"));
        var count = 1 + r.Next(30);
        for (var i = 0; i < count; i++)
        {
            var step = steps[r.Next(steps.Length)];
            var before = d.Fingerprint();
            var reading = ReadingOnly.Contains(step);
            string? error = null;
            switch (step)
            {
                case ReadStep.InspectLetter:
                    error = d.Inspect(InvestigationFixture.Letter);
                    break;
                case ReadStep.InspectDiary:
                    error = d.Inspect(InvestigationFixture.Diary);
                    break;
                case ReadStep.InspectKnife:
                    error = d.Inspect(InvestigationFixture.Knife);
                    break;
                case ReadStep.InspectLocked or ReadStep.InspectUnknown:
                    var refused = d.Rig.Inspect(step == ReadStep.InspectLocked ? InvestigationFixture.Locked : unknown);
                    error = refused.IsAccepted || refused.Reason != RejectionReason.NotAvailable ? $"{step} should be refused" : null;
                    break;
                case ReadStep.InspectHidden:
                    // the content of this source starts at world time 10 000, which the clock of the rig has passed: it is readable, and reading it still acquires nothing
                    var hidden = d.Rig.Inspect(InvestigationFixture.Hidden);
                    error = !hidden.IsAccepted || Assert.IsType<CommandOutput.SourceReading>(hidden.Output).Text != "Ett dokument som inte kan läsas ännu." ? "the later-starting source should read" : null;
                    break;
                case ReadStep.ArchiveSearch or ReadStep.ArchiveOpen:
                    d.Rig.ReadArchive();
                    break;
                case ReadStep.ReadAsOtherPermissions:
                    d.Rig.ReadArchive(new PermissionView([RestrictedAccess, OtherAccess]));
                    break;
                case ReadStep.ReadJournal:
                    _ = d.Rig.Journal();
                    break;
                case ReadStep.Advance:
                    d.Rig.Advance(1 + r.Next(2_000_000));
                    break;
                case ReadStep.DeteriorateLetter:
                    d.LetterText = $"Brevet är skadat {i}.";
                    d.Rig.F.LetterContent.Record(new Dated<string>(d.LetterText, TimeInterval.StartingAt(d.Rig.Clock.Now), ValueSource.Authored), d.Rig.Clock.Now);
                    d.Rig.Advance(1 + r.Next(1000));
                    break;
                case ReadStep.TogglePermission:
                    d.Rig.Permissions = d.Rig.Permissions.Has(RestrictedAccess) ? PermissionView.None : new PermissionView([RestrictedAccess]);
                    break;
                case ReadStep.SwitchTimeline:
                    d.Rig.Timeline = d.Rig.Timeline.Revision == Revision1 ? TimelineAfterCase1() : EmptyTimeline();
                    break;
                case ReadStep.Acquire:
                    error = d.Acquire((Acq)r.Next(Enum.GetValues<Acq>().Length));
                    break;
            }

            if (error is not null)
            {
                return $"step {i} {step}: {error}";
            }

            // a reading step leaves the whole investigation state and the clock as they were (R24.1, R24.4)
            if (reading && d.Fingerprint() != before)
            {
                return $"step {i} {step} changed the state";
            }

            error = d.Verify();
            if (error is not null)
            {
                return $"after step {i} {step}: {error}";
            }

            if (readingOnly && d.Rig.Journal().Records.Count != 0)
            {
                return $"after step {i} {step}: a reading produced a Journal record (R24.2)";
            }
        }

        return null;
    }

    /// <summary>
    /// Feature: stadens-fall, Property 10: Reading is not acquiring, and acquired records are immutable.
    /// **Validates: Requirements R24.1, R24.2**
    /// For generated sequences of only reading steps (inspecting every source, unknown, locked and not yet readable ones, searching and opening archive entries under several permissions,
    /// reading the Journal) the set of acquired records stays empty, the whole investigation state is unchanged by each reading step, and the Journal shows no source content.
    /// </summary>
    [Fact]
    public void Property_10_any_sequence_of_reading_steps_leaves_the_acquired_records_unchanged_and_empty()
    {
        Gen.Int.Sample(seed => CheckReading(seed, readingOnly: true) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckReading(seed, readingOnly: true)}");
    }

    /// <summary>
    /// Feature: stadens-fall, Property 10: Reading is not acquiring, and acquired records are immutable.
    /// **Validates: Requirements R24.1, R24.2, R25.3**
    /// For generated sequences that mix reading with explicit acquisitions (photograph whole or by area, copy, secure, archive copies), time advance, a deterioration of a source and a change of archive
    /// permission and timeline, the Journal holds exactly the records of the accepted acquisition commands, as the independent model builds them, and each stays unchanged.
    /// </summary>
    [Fact]
    public void Property_10_only_an_accepted_acquisition_command_adds_a_record_and_each_record_equals_the_model()
    {
        Gen.Int.Sample(seed => CheckReading(seed, readingOnly: false) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckReading(seed, readingOnly: false)}");
    }

    // ==== Property 10, part 2: later change, movement, deterioration and loss of the original never change an acquired record, notes never either ===

    private enum Change
    {
        DeteriorateLetter,
        DeteriorateDiary,
        DeteriorateDiaryPage2,
        MoveLetter,
        MoveDiary,
        MoveKnife,
        LockLetter,
        LockDiary,
        LockKnife,
        RemoveLetter,
        RemoveDiary,
        RemoveKnife,
        ResetKnifeCustody,
        Advance,
        InspectLetter,
        InspectDiary,
        InspectKnife,
        TogglePermission,
        SwitchTimeline,
        AddNote,
        EditNote,
        DeleteNote,
        EditDeletedNote,
    }

    private static EntityId SourceOf(Change c) => c switch
    {
        Change.MoveLetter or Change.LockLetter or Change.RemoveLetter => InvestigationFixture.Letter,
        Change.MoveDiary or Change.LockDiary or Change.RemoveDiary => InvestigationFixture.Diary,
        _ => InvestigationFixture.Knife,
    };

    private static string? CheckImmutability(int seed)
    {
        var r = new Random(seed);
        var d = new Driver(new Rig());
        d.Rig.Permissions = new PermissionView([RestrictedAccess]);
        d.Rig.Timeline = TimelineAfterCase1();
        d.Rig.Advance(3_000_000);

        // the setup: a generated, ordered selection of acquisitions (a source cannot be secured twice, which the driver predicts)
        var setup = 1 + r.Next(10);
        for (var i = 0; i < setup; i++)
        {
            var error = d.Acquire((Acq)r.Next(Enum.GetValues<Acq>().Length));
            if (error is not null || (error = d.Verify()) is not null)
            {
                return $"setup {i}: {error}";
            }
        }

        var snapshot = d.Expected.ToList();
        var deletedNote = (NoteId?)null;
        var changes = 1 + r.Next(30);
        for (var i = 0; i < changes; i++)
        {
            var change = (Change)r.Next(Enum.GetValues<Change>().Length);
            var now = d.Rig.Clock.Now;
            string? error = null;
            switch (change)
            {
                case Change.DeteriorateLetter:
                    d.LetterText = $"Brevet är skadat {i}.";
                    d.Rig.F.LetterContent.Record(new Dated<string>(d.LetterText, TimeInterval.StartingAt(now), ValueSource.Authored), now);
                    d.Rig.Advance(1 + r.Next(1000));
                    break;
                case Change.DeteriorateDiary:
                    d.DiaryText = $"Dagboken är fuktskadad {i}.";
                    d.Rig.F.DiaryContent.Record(new Dated<string>(d.DiaryText, TimeInterval.StartingAt(now), ValueSource.Authored), now);
                    d.Rig.Advance(1 + r.Next(1000));
                    break;
                case Change.DeteriorateDiaryPage2:
                    d.Page2Text = $"Sida 2: Texten är utsuddad {i}.";
                    d.Rig.F.Page2Content.Record(new Dated<string>(d.Page2Text, TimeInterval.StartingAt(now), ValueSource.Authored), now);
                    d.Rig.Advance(1 + r.Next(1000));
                    break;
                case Change.MoveLetter or Change.MoveDiary or Change.MoveKnife:
                    SourceMutation.Replace(d.Rig.State, SourceOf(change), s => SourceMutation.Rebuild(s, at: Cellar));
                    break;
                case Change.LockLetter or Change.LockDiary or Change.LockKnife:
                    SourceMutation.Replace(d.Rig.State, SourceOf(change), s => SourceMutation.Rebuild(s, state: SourceState.Inaccessible));
                    d.Unreadable.Add(SourceOf(change));
                    break;
                case Change.RemoveLetter or Change.RemoveDiary or Change.RemoveKnife:
                    SourceMutation.Remove(d.Rig.State, SourceOf(change));
                    d.Unreadable.Add(SourceOf(change));
                    break;
                case Change.ResetKnifeCustody:
                    SourceMutation.Replace(d.Rig.State, InvestigationFixture.Knife, s => SourceMutation.Rebuild(s, custody: Custody.InSitu));
                    break;
                case Change.Advance:
                    d.Rig.Advance(1 + r.Next(5_000_000));
                    break;
                case Change.InspectLetter:
                    error = d.Inspect(InvestigationFixture.Letter);
                    break;
                case Change.InspectDiary:
                    error = d.Inspect(InvestigationFixture.Diary);
                    break;
                case Change.InspectKnife:
                    error = d.Inspect(InvestigationFixture.Knife);
                    break;
                case Change.TogglePermission:
                    d.Rig.Permissions = d.Rig.Permissions.Has(RestrictedAccess) ? PermissionView.None : new PermissionView([RestrictedAccess]);
                    break;
                case Change.SwitchTimeline:
                    d.Rig.Timeline = d.Rig.Timeline.Revision == Revision1 ? TimelineAfterCase1() : EmptyTimeline();
                    break;
                case Change.AddNote:
                {
                    var links = d.Expected.Where(_ => r.Next(2) == 0).Select(e => e.Id).ToList();
                    var text = $"Min anteckning {i} om ett brev som jag inte tog med.";
                    var result = d.Rig.AddNote(text, links);
                    if (!result.IsAccepted)
                    {
                        return $"change {i}: a valid note was refused";
                    }

                    d.Notes.Add((Assert.IsType<DomainEvent.NoteAdded>(Assert.Single(result.Events)).Note, text, links));
                    break;
                }

                case Change.EditNote:
                    if (d.Notes.Count > 0)
                    {
                        var at = r.Next(d.Notes.Count);
                        var links = d.Expected.Where(_ => r.Next(2) == 0).Select(e => e.Id).ToList();
                        var text = $"Ändrad anteckning {i}.";
                        if (!d.Rig.EditNote(d.Notes[at].Id, text, links).IsAccepted)
                        {
                            return $"change {i}: a valid edit was refused";
                        }

                        d.Notes[at] = (d.Notes[at].Id, text, links);
                    }

                    break;
                case Change.DeleteNote:
                    if (d.Notes.Count > 0)
                    {
                        var at = r.Next(d.Notes.Count);
                        if (!d.Rig.DeleteNote(d.Notes[at].Id).IsAccepted)
                        {
                            return $"change {i}: a valid deletion was refused";
                        }

                        deletedNote = d.Notes[at].Id;
                        d.Notes.RemoveAt(at);
                    }

                    break;
                case Change.EditDeletedNote:
                    if (deletedNote is not null)
                    {
                        var before = d.Fingerprint();
                        var refused = d.Rig.EditNote(deletedNote, "Finns inte längre.", []);
                        if (refused.IsAccepted || d.Fingerprint() != before)
                        {
                            return $"change {i}: editing a deleted note must be refused and change nothing";
                        }
                    }

                    break;
            }

            if (error is not null)
            {
                return $"change {i} {change}: {error}";
            }

            error = d.Verify();
            if (error is not null)
            {
                return $"after change {i} {change}: {error}";
            }

            // the records of the setup are still exactly the snapshot taken before any change (R25.3, R34.5, R27.3)
            if (!d.Rig.Journal().Records.Take(snapshot.Count).SequenceEqual(snapshot))
            {
                return $"after change {i} {change}: a record of the setup changed";
            }
        }

        return null;
    }

    /// <summary>
    /// Feature: stadens-fall, Property 10: Reading is not acquiring, and acquired records are immutable.
    /// **Validates: Requirements R25.3, R27.3, R34.5**
    /// For a generated selection of acquired records (photograph whole or by area, copy, secure, archive copy and played-case copy) and generated later changes by direct call (a changed or deteriorated
    /// content, a move, a loss of access, a removal and a custody change of the original, time passing, a loss of the archive permission, another career timeline) interleaved with readings and with
    /// adding, editing and deleting player notes, every record keeps its content, area, context, location, time, responsible person and archive identity, and the notes equal the model.
    /// </summary>
    [Fact]
    public void Property_10_later_changes_to_the_original_and_edits_of_notes_never_change_an_acquired_record()
    {
        Gen.Int.Sample(seed => CheckImmutability(seed) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckImmutability(seed)}");
    }

    // ==== Property 8, acquisition part: archive records under a lock ================================================================================

    private enum ArchiveChange
    {
        CorrectOrdinary,
        CorrectRestricted,
        CorrectEarlierPermitted,
        AddNewFile,
        RemoveOrdinary,
        RemoveRestricted,
        RemoveEarlierPermitted,
        RemoveLaterFile,
        ReinstallInOtherOrder,
        LosePermission,
        GainPermission,
        TimelineBack,
        TimelineForward,
        Advance,
    }

    private static ArchiveContentStore ShuffledStore(int seed)
    {
        var files = AllFiles().ToList();
        var r = new Random(seed);
        for (var i = files.Count - 1; i > 0; i--)
        {
            var j = r.Next(i + 1);
            (files[i], files[j]) = (files[j], files[i]);
        }

        var store = new ArchiveContentStore();
        foreach (var file in files)
        {
            store.Install(file);
        }

        return store;
    }

    private static string? CheckArchiveAcquisition(int seed)
    {
        var r = new Random(seed);
        var d = new Driver(new Rig(ShuffledStore(r.Next())));
        var rig = d.Rig;
        rig.Permissions = r.Next(2) == 0 ? PermissionView.None : new PermissionView([RestrictedAccess]);
        rig.Timeline = r.Next(2) == 0 ? EmptyTimeline() : TimelineAfterCase1();
        rig.Advance(r.Next(2) == 0 ? 0 : 3_000_000);

        // 1. reading acquires nothing: searching and opening every entry under the lock, with and without permission
        for (var i = 0; i < 1 + r.Next(4); i++)
        {
            var before = d.Fingerprint();
            rig.ReadArchive();
            rig.ReadArchive(new PermissionView([RestrictedAccess]));
            if (d.Fingerprint() != before || rig.Journal().Records.Count != 0)
            {
                return "reading an archive entry acquired something or changed the state";
            }
        }

        // 2. explicit acquisition: exactly the entries that the independent oracle admits, each as a snapshot with its archive identity
        var candidates = AllFiles().Select(f => f.EntryId).Append(Played(Revision2).EntryId).Append(new ArchiveEntryId(ArchiveSource.AuthoredHistoricalFile, "test:archive/finns-inte")).ToList();
        foreach (var entry in candidates.Where(_ => r.Next(3) != 0))
        {
            var before = d.Fingerprint();
            var admitted = Admitted(rig, entry);
            var result = rig.AcquireArchive(entry);
            if (result.IsAccepted != admitted)
            {
                return $"{entry}: predicted {(admitted ? "accepted" : "rejected")}";
            }

            if (!admitted)
            {
                if (result.Reason != RejectionReason.NotAvailable || d.Fingerprint() != before)
                {
                    return $"{entry}: a refusal must be NotAvailable and change nothing";
                }

                continue;
            }

            d.Expected.Add(ExpectedArchiveEntry(d, entry, Assert.IsType<DomainEvent.RecordAcquired>(Assert.Single(result.Events)).Record));
        }

        var error = d.Verify();
        if (error is not null)
        {
            return $"after the acquisitions: {error}";
        }

        // 3. changes after the lock: every acquired record stays, and a new acquisition still gives the locked revision or reports it missing, never a substitute
        var removed = new HashSet<AuthoredId>();
        var probeRotation = 0;
        var changes = 1 + r.Next(20);
        for (var i = 0; i < changes; i++)
        {
            var change = (ArchiveChange)r.Next(Enum.GetValues<ArchiveChange>().Length);
            var open = new ArchiveAvailability(new WorldInstant(0), null, null);
            switch (change)
            {
                case ArchiveChange.CorrectOrdinary:
                    rig.Content.Install(new AuthoredHistoricalFile(OrdinaryFile, "Inbrott i Bruksgatan 1998", $"Rättad text {i}.", open, contextText: "Rättad."));
                    break;
                case ArchiveChange.CorrectRestricted:
                    rig.Content.Install(new AuthoredHistoricalFile(RestrictedFile, $"Brand vid hamnen 2003 (rättad {i})", "Rättad.", open, RestrictedAccess));
                    break;
                case ArchiveChange.CorrectEarlierPermitted:
                    rig.Content.Install(new AuthoredHistoricalFile(EarlierPermittedFile, "Gammalt vittnesmål", $"Rättat vittnesmål {i}.", EarlierPermitted().Availability));
                    break;
                case ArchiveChange.AddNewFile:
                    rig.Content.Install(new AuthoredHistoricalFile(Id($"test:archive/ny-akt-{i}"), $"Ny akt {i}", "Tillkom efter låsningen.", open));
                    break;
                case ArchiveChange.RemoveOrdinary:
                    rig.Content.Remove(OrdinaryFile);
                    removed.Add(OrdinaryFile);
                    break;
                case ArchiveChange.RemoveRestricted:
                    rig.Content.Remove(RestrictedFile);
                    removed.Add(RestrictedFile);
                    break;
                case ArchiveChange.RemoveEarlierPermitted:
                    rig.Content.Remove(EarlierPermittedFile);
                    removed.Add(EarlierPermittedFile);
                    break;
                case ArchiveChange.RemoveLaterFile:
                    rig.Content.Remove(LaterFile);
                    break;
                case ArchiveChange.ReinstallInOtherOrder:
                    foreach (var file in rig.Content.Current.ToList())
                    {
                        rig.Content.Remove(file.Id);
                    }

                    foreach (var file in AllFiles().Reverse())
                    {
                        rig.Content.Install(file);
                    }

                    removed.Clear();
                    break;
                case ArchiveChange.LosePermission:
                    rig.Permissions = PermissionView.None;
                    break;
                case ArchiveChange.GainPermission:
                    rig.Permissions = new PermissionView([RestrictedAccess]);
                    break;
                case ArchiveChange.TimelineBack:
                    rig.Timeline = EmptyTimeline();
                    break;
                case ArchiveChange.TimelineForward:
                    rig.Timeline = TimelineAfterCase1();
                    break;
                case ArchiveChange.Advance:
                    rig.Advance(1 + r.Next(2_000_000));
                    break;
            }

            // the locked revisions that are gone are reported, nothing else (SFC-DEP-008 for archive content, task 2.19 and 2.23)
            var missing = rig.Archive.MissingEntries(rig.Lock).Select(e => e.Entry.Value).Order(StringComparer.Ordinal).ToList();
            if (!missing.SequenceEqual(removed.Select(a => a.Value).Order(StringComparer.Ordinal)))
            {
                return $"after change {i} {change}: the missing entries are [{string.Join(", ", missing)}], expected [{string.Join(", ", removed)}]";
            }

            error = d.Verify();
            if (error is not null)
            {
                return $"after change {i} {change}: {error}";
            }

            // the probe: a new acquisition under the same lock
            var probe = new[] { Ordinary().EntryId, Restricted().EntryId, Played(Revision2).EntryId }[probeRotation++ % 3];
            var fingerprint = d.Fingerprint();
            if (removed.Count > 0)
            {
                var refused = rig.AcquireArchive(probe);
                if (refused.IsAccepted || refused.Reason != RejectionReason.NotAvailable || d.Fingerprint() != fingerprint)
                {
                    return $"after change {i} {change}: with locked content removed the acquisition must be refused as not available and change nothing";
                }
            }
            else
            {
                var admitted = Admitted(rig, probe);
                var result = rig.AcquireArchive(probe);
                if (result.IsAccepted != admitted)
                {
                    return $"after change {i} {change}: probe {probe} predicted {(admitted ? "accepted" : "rejected")}";
                }

                if (admitted)
                {
                    // the entry is the locked revision, never a correction installed later (R28.8, R28.9)
                    d.Expected.Add(ExpectedArchiveEntry(d, probe, Assert.IsType<DomainEvent.RecordAcquired>(Assert.Single(result.Events)).Record));
                }
                else if (d.Fingerprint() != fingerprint)
                {
                    return $"after change {i} {change}: a refused probe changed the state";
                }
            }

            error = d.Verify();
            if (error is not null)
            {
                return $"after probe {i} {change}: {error}";
            }
        }

        return null;
    }

    /// <summary>The oracle for archive acquisition under the lock of the fixture (Case 1) at the present time, timeline and permissions, written from the availability rules of the fixture.</summary>
    private static bool Admitted(Rig rig, ArchiveEntryId entry)
    {
        if (entry.Equals(Ordinary().EntryId) || entry.Equals(EarlierPermitted().EntryId))
        {
            return true;
        }

        if (entry.Equals(Restricted().EntryId))
        {
            return rig.Permissions.Has(RestrictedAccess);
        }

        return entry.Equals(Played(Revision2).EntryId) && rig.Timeline.Revision == Revision2 && rig.Clock.Now >= new WorldInstant(4_000_000);
    }

    private static JournalRecordEntry ExpectedArchiveEntry(Driver d, ArchiveEntryId entry, RecordId id)
    {
        var (text, context) =
            entry.Equals(Ordinary().EntryId) ? (Ordinary().Text, Ordinary().ContextText)
            : entry.Equals(Restricted().EntryId) ? (Restricted().Text, Restricted().ContextText)
            : entry.Equals(EarlierPermitted().EntryId) ? (EarlierPermitted().Text, EarlierPermitted().ContextText)
            : (Played(Revision2).Text, (string?)null);
        return new JournalRecordEntry(id, AcquisitionMethod.Copy, null, Station, d.Rig.Clock.Now, InvestigationFixture.Investigator, text, null, context, entry);
    }

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation (acquisition part).
    /// **Validates: Requirements R28.3, R28.8, R28.9, R28.16**
    /// Under a real Content_Lock and a generated install order, reading an archive entry acquires nothing. An explicit acquisition is accepted exactly for the entries that the fixture's availability
    /// rules admit at that time, and keeps the archive identity. After generated changes (corrected, new, shadowing and removed files, a reinstallation in another order, a lost or gained permission, another
    /// timeline, time passing) every acquired record is unchanged, a new acquisition still gives the locked revision, and removed locked content is reported and never replaced.
    /// </summary>
    [Fact]
    public void Property_8_reading_an_archive_record_acquires_nothing_and_an_acquired_record_survives_every_later_archive_change()
    {
        Gen.Int.Sample(seed => CheckArchiveAcquisition(seed) is null, iter: Iterations, print: seed => $"seed {seed}: {CheckArchiveAcquisition(seed)}");
    }

    // ==== fixed examples, and proof that the checks have teeth =====================================================================================

    [Fact]
    public void Reading_every_source_and_archive_entry_leaves_the_Journal_empty_and_one_acquisition_makes_exactly_one_record()
    {
        var d = new Driver(new Rig());
        d.Rig.Permissions = new PermissionView([RestrictedAccess]);
        Assert.Null(d.Inspect(InvestigationFixture.Letter));
        Assert.Null(d.Inspect(InvestigationFixture.Diary));
        Assert.Null(d.Inspect(InvestigationFixture.Knife));
        d.Rig.ReadArchive();
        Assert.Empty(d.Rig.Journal().Records);
        Assert.Empty(d.Rig.State.Records);
        Assert.Null(d.Verify());

        Assert.Null(d.Acquire(Acq.LetterPhoto));
        var record = Assert.Single(d.Rig.Journal().Records);
        Assert.Equal(LetterInitial, record.Text);
        Assert.Null(d.Verify());
    }

    [Fact]
    public void The_check_detects_a_reading_that_acquires()
    {
        var d = new Driver(new Rig());
        Assert.Null(d.Inspect(InvestigationFixture.Letter));
        Assert.Null(d.Verify());

        // a faulty reading would add a record behind the command boundary: the oracle must notice it
        var leaked = d.Rig.State.Acquire(
            InvestigationFixture.Letter, AcquisitionMethod.Copy, InvestigationFixture.Investigator, d.Rig.Clock.Now, () => new RecordId(EntityIdentity.From(new SequentialGeneratedIdSource(CareerId.Parse(InvestigationFixture.CareerHex).Value).Next())));
        Assert.True(leaked.IsAcquired);
        Assert.NotNull(d.Verify());
    }

    [Fact]
    public void A_deteriorated_original_reads_differently_while_the_acquired_record_keeps_its_content_context_and_area()
    {
        var d = new Driver(new Rig());
        Assert.Null(d.Acquire(Acq.LetterPhoto));
        Assert.Null(d.Acquire(Acq.DiaryPage2));
        Assert.Null(d.Acquire(Acq.KnifeSecure));
        var snapshot = d.Expected.ToList();

        var now = d.Rig.Clock.Now;
        d.Rig.F.LetterContent.Record(new Dated<string>("Brevet är förstört.", TimeInterval.StartingAt(now), ValueSource.Authored), now);
        d.Rig.F.Page2Content.Record(new Dated<string>("Sida 2: utsuddad.", TimeInterval.StartingAt(now), ValueSource.Authored), now);
        d.LetterText = "Brevet är förstört.";
        SourceMutation.Replace(d.Rig.State, InvestigationFixture.Knife, s => SourceMutation.Rebuild(s, at: Cellar, state: SourceState.Inaccessible));
        d.Unreadable.Add(InvestigationFixture.Knife);

        // the source reads differently now (the change is real), the records do not
        Assert.Equal("Brevet är förstört.", Assert.IsType<CommandOutput.SourceReading>(d.Rig.Inspect(InvestigationFixture.Letter).Output).Text);
        Assert.False(d.Rig.Inspect(InvestigationFixture.Knife).IsAccepted);
        Assert.Equal(snapshot, d.Rig.Journal().Records);
        Assert.Equal(LetterInitial, snapshot[0].Text);
        Assert.Equal(Page2Initial, snapshot[1].Text);
        Assert.Equal(InvestigationFixture.Page2, snapshot[1].Area);
        Assert.Equal(InvestigationFixture.DiaryContext, snapshot[1].ContextText);
        Assert.Equal(InvestigationFixture.Kitchen, snapshot[2].LocatedAt);
        Assert.Null(d.Verify());
    }

    [Fact]
    public void An_acquired_archive_record_keeps_its_identity_and_text_when_the_file_is_corrected_removed_and_the_permission_is_lost()
    {
        var d = new Driver(new Rig());
        d.Rig.Permissions = new PermissionView([RestrictedAccess]);
        Assert.Null(d.Acquire(Acq.ArchiveRestricted));
        Assert.Null(d.Acquire(Acq.ArchiveOrdinary));
        var snapshot = d.Expected.ToList();

        d.Rig.Permissions = PermissionView.None;
        d.Rig.Content.Install(new AuthoredHistoricalFile(RestrictedFile, "Brand vid hamnen 2003 (rättad)", "Annan text.", new ArchiveAvailability(new WorldInstant(0), null, null), RestrictedAccess));
        d.Rig.Content.Remove(OrdinaryFile);

        Assert.Equal(snapshot, d.Rig.Journal().Records);
        Assert.Equal(Restricted().EntryId, snapshot[0].ArchiveEntry);
        Assert.Equal(Restricted().Text, snapshot[0].Text);
        Assert.Null(d.Verify());

        // the removed locked revision is reported and nothing is substituted
        Assert.Equal(new[] { OrdinaryFile }, d.Rig.Archive.MissingEntries(d.Rig.Lock).Select(e => e.Entry));
        var refused = d.Rig.AcquireArchive(Ordinary().EntryId);
        Assert.False(refused.IsAccepted);
        Assert.Equal(RejectionReason.NotAvailable, refused.Reason);
        Assert.Equal(snapshot, d.Rig.Journal().Records);
    }

    [Fact]
    public void Player_notes_can_be_added_edited_and_deleted_without_touching_any_record_and_an_unpreserved_document_stays_out_of_the_Journal()
    {
        var d = new Driver(new Rig());
        Assert.Null(d.Inspect(InvestigationFixture.Letter));
        Assert.Null(d.Acquire(Acq.KnifePhoto));
        var snapshot = d.Expected.ToList();

        var add = d.Rig.AddNote("Brevet sa att han kommer på torsdag.", [snapshot[0].Id]);
        var note = Assert.IsType<DomainEvent.NoteAdded>(Assert.Single(add.Events)).Note;
        d.Notes.Add((note, "Brevet sa att han kommer på torsdag.", [snapshot[0].Id]));
        Assert.Null(d.Verify());
        Assert.True(d.Rig.EditNote(note, "Ändrad.", []).IsAccepted);
        d.Notes[0] = (note, "Ändrad.", []);
        Assert.Null(d.Verify());
        Assert.True(d.Rig.DeleteNote(note).IsAccepted);
        d.Notes.Clear();
        Assert.Null(d.Verify());
        Assert.Equal(snapshot, d.Rig.Journal().Records);
        Assert.DoesNotContain(d.Rig.Journal().Records, r => r.Text == LetterInitial);
    }
}
