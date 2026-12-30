using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using StadensFall.TestSupport.Archive;
using Xunit;
using static StadensFall.Core.Tests.WorldTestSupport;
using static StadensFall.TestSupport.Archive.ArchiveFixture;

namespace StadensFall.Core.Tests;

/// <summary>
/// The Police_Archive boundary (task 2.23, R28.1 to R28.8, R28.10, R28.12 to R28.17, design section 7) over the minimal deterministic fixture. Examples of each rule at contract level.
/// The generated properties are Property 9 (task 2.25), Property 10 (task 2.24) and Property 45 (task 2.26). Property 8 with real archive results is in
/// <c>tests/StadensFall.Content.Tests/ContentLockArchiveIsolationPropertyTests.cs</c>.
/// </summary>
public sealed class PoliceArchiveTests
{
    private static readonly string Digest = new('a', 64);
    private static readonly WorldInstant DuringCase1 = new(1_500_000);
    private static readonly WorldInstant DuringCase2 = new(5_500_000);

    private static ContentLock LockOf(ResolvedArchiveSet set, AuthoredId? mystery = null) =>
        ContentLock.Create([new LockedPackage(A("pkg:a"), 1, Digest)], null, new LockedMystery(mystery ?? Case1, A("pkg:a"), 1), null, null, null, set, 2, "2026f");

    private static PermissionView Holding(params AuthoredId[] access) => new(access);

    private static List<string> Ids(ArchiveSearchResult result) => [.. result.Hits.Select(h => h.Id.Value)];

    // ---- the archive set of a Case (R28.6, R28.7, R28.10) -------------------------------------------------------------------------------

    [Fact]
    public void A_file_enters_the_archive_set_only_through_an_explicit_rule()
    {
        var one = SetForCase1();
        Assert.Equal([RestrictedFile, EarlierPermittedFile, OrdinaryFile], one.Select(e => e.Entry));
        Assert.Equal(ArchiveAdmission.LaterCaseRule, one.Single(e => e.Entry == OrdinaryFile).Admission);
        Assert.Equal(ArchiveAdmission.EarlierCasePermission, one.Single(e => e.Entry == EarlierPermittedFile).Admission);

        // not admitted to the first Case: a date rule that the Case does not meet, a permission without passed spoiler validation, and no rule at all (R28.6, R28.7)
        Assert.DoesNotContain(one, e => e.Entry == LaterFile || e.Entry == UnvalidatedFile || e.Entry == NoRuleFile);

        // the second Case meets the date rule of the later files, and the no-rule file is still never admitted
        var two = SetForCase2();
        Assert.Equal([RestrictedFile, LaterFile, EarlierPermittedFile, OrdinaryFile, UnvalidatedFile], two.Select(e => e.Entry));
        Assert.All(two, e => Assert.Equal(ArchiveAdmission.LaterCaseRule, e.Admission));
        Assert.DoesNotContain(two, e => e.Entry == NoRuleFile);
    }

    [Fact]
    public void The_archive_set_does_not_depend_on_the_order_of_the_files_and_records_their_digests()
    {
        var files = AllFiles();
        Assert.Equal(SetForCase1(files), SetForCase1(files.Reverse()));
        Assert.Equal(Ordinary().Digest, SetForCase1().Single(e => e.Entry == OrdinaryFile).Digest);
        Assert.Throws<ArgumentException>(() => SetForCase1([Ordinary(), Ordinary("andra texten")]));
    }

    [Fact]
    public void A_file_digest_identifies_exactly_its_content()
    {
        Assert.Matches("^[0-9a-f]{64}$", Ordinary().Digest);
        Assert.Equal(Ordinary().Digest, Ordinary().Digest);
        Assert.NotEqual(Ordinary().Digest, Ordinary("en rättad text").Digest);
        Assert.NotEqual(EarlierPermitted().Digest, Unvalidated().Digest);
        var otherAccess = new AuthoredHistoricalFile(RestrictedFile, "Brand vid hamnen 2003", "Utredningen lades ned. Orsaken förblev oklar.", new ArchiveAvailability(new WorldInstant(0), null, null), OtherAccess);
        Assert.NotEqual(Restricted().Digest, otherAccess.Digest);
    }

    // ---- filter before retrieval (R28.1, R28.15) -----------------------------------------------------------------------------------------

    [Fact]
    public void Search_returns_only_entries_that_the_present_permissions_allow_and_reveals_nothing_about_the_others()
    {
        var archive = new PoliceArchive(Store());
        var contentLock = LockOf(SetForCase1());

        var without = archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), DuringCase1, PermissionView.None);
        Assert.Equal([EarlierPermittedFile.Value, OrdinaryFile.Value], Ids(without));

        var with = archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), DuringCase1, Holding(RestrictedAccess));
        Assert.Equal([RestrictedFile.Value, EarlierPermittedFile.Value, OrdinaryFile.Value], Ids(with));

        // a search that can only match the restricted file answers exactly like a search that matches nothing
        var hamnen = archive.Search(new ArchiveQuery("hamnen"), contentLock, EmptyTimeline(), DuringCase1, PermissionView.None);
        var nothing = archive.Search(new ArchiveQuery("finns inte"), contentLock, EmptyTimeline(), DuringCase1, PermissionView.None);
        Assert.Empty(hamnen.Hits);
        Assert.Equal(nothing, hamnen);
        Assert.Equal([RestrictedFile.Value], Ids(archive.Search(new ArchiveQuery("HAMNEN"), contentLock, EmptyTimeline(), DuringCase1, Holding(RestrictedAccess))));

        // a different permission does not open the restricted file
        Assert.Equal(Ids(without), Ids(archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), DuringCase1, Holding(OtherAccess))));
    }

    [Fact]
    public void Open_gives_the_same_null_for_a_file_that_is_missing_unauthorised_not_in_this_Case_or_unknown()
    {
        var archive = new PoliceArchive(Store());
        var contentLock = LockOf(SetForCase1());

        ArchiveDocument? Open(ArchiveEntryId id, PermissionView p) => archive.Open(id, contentLock, EmptyTimeline(), DuringCase1, p);

        Assert.Null(Open(ArchiveEntryId.Authored(RestrictedFile), PermissionView.None));
        Assert.Null(Open(ArchiveEntryId.Authored(LaterFile), Holding(RestrictedAccess)));
        Assert.Null(Open(ArchiveEntryId.Authored(NoRuleFile), Holding(RestrictedAccess)));
        Assert.Null(Open(ArchiveEntryId.Authored(Id("test:archive/finns-inte")), Holding(RestrictedAccess)));
        Assert.Null(Open(new ArchiveEntryId(ArchiveSource.PlayedCaseRecord, OrdinaryFile.Value), Holding(RestrictedAccess)));

        var opened = Open(ArchiveEntryId.Authored(RestrictedFile), Holding(RestrictedAccess));
        Assert.NotNull(opened);
        Assert.Equal("Brand vid hamnen 2003", opened.Title);
        Assert.Equal(ArchiveEntryId.Authored(RestrictedFile), opened.Id);
        Assert.Equal(ArchiveSource.AuthoredHistoricalFile, opened.Id.Source);
    }

    // ---- evaluated at the time of access (R28.13, R28.14) --------------------------------------------------------------------------------

    [Fact]
    public void Date_visibility_and_permissions_are_evaluated_at_every_call_and_a_change_affects_later_calls_only()
    {
        var archive = new PoliceArchive(Store());
        var contentLock = LockOf(SetForCase2(), Case2);

        // before the date rule of the later file is met, the file is not visible. A file that is admitted by an explicit permission needs no date rule again (R28.7)
        var early = archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), new WorldInstant(1_500_000), Holding(RestrictedAccess));
        Assert.DoesNotContain(LaterFile.Value, Ids(early));
        var late = archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), DuringCase2, Holding(RestrictedAccess));
        Assert.Contains(LaterFile.Value, Ids(late));
        Assert.DoesNotContain(LaterFile.Value, Ids(early));

        var earlierCase = LockOf(SetForCase1());
        Assert.Contains(EarlierPermittedFile.Value, Ids(archive.Search(new ArchiveQuery(), earlierCase, EmptyTimeline(), new WorldInstant(1_000_000), PermissionView.None)));

        // a permission that is gained and lost changes only the calls made afterwards: results that were returned stay as they were
        var before = archive.Search(new ArchiveQuery(), earlierCase, EmptyTimeline(), DuringCase1, PermissionView.None);
        var gained = archive.Search(new ArchiveQuery(), earlierCase, EmptyTimeline(), DuringCase1, Holding(RestrictedAccess));
        var lost = archive.Search(new ArchiveQuery(), earlierCase, EmptyTimeline(), DuringCase1, PermissionView.None);
        Assert.Equal(before, lost);
        Assert.NotEqual(before, gained);
        Assert.DoesNotContain(RestrictedFile.Value, Ids(before));
    }

    // ---- authored files and played-case records (R28.2, R28.4, R28.5) -------------------------------------------------------------------

    [Fact]
    public void Played_case_records_come_from_the_timeline_only_and_stay_separate_from_authored_files()
    {
        var archive = new PoliceArchive(Store());
        var contentLock = LockOf(SetForCase2(), Case2);
        var after = TimelineAfterCase1();

        var result = archive.Search(new ArchiveQuery(), contentLock, after, DuringCase2, Holding(RestrictedAccess));
        var played = result.Hits.Single(h => h.Id.Source == ArchiveSource.PlayedCaseRecord);
        Assert.Equal("Slutrapport, ärende 1", played.Title);
        Assert.Equal(5, result.Hits.Count(h => h.Id.Source == ArchiveSource.AuthoredHistoricalFile));

        var document = archive.Open(played.Id, contentLock, after, DuringCase2, Holding(RestrictedAccess));
        Assert.NotNull(document);
        Assert.Equal("Gärningspersonen identifierades och åtalades.", document.Text);

        // restoring the earlier career state shows only the records of that timeline (R28.5)
        var restored = archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), DuringCase2, Holding(RestrictedAccess));
        Assert.DoesNotContain(restored.Hits, h => h.Id.Source == ArchiveSource.PlayedCaseRecord);
        Assert.Null(archive.Open(played.Id, contentLock, EmptyTimeline(), DuringCase2, Holding(RestrictedAccess)));

        // a record is not visible before it was recorded, and it can require an access like any entry
        Assert.DoesNotContain(archive.Search(new ArchiveQuery(), contentLock, after, new WorldInstant(3_000_000), PermissionView.None).Hits, h => h.Id.Source == ArchiveSource.PlayedCaseRecord);
        var guarded = new CareerTimeline(Revision2, [Played(Revision2, access: RestrictedAccess)]);
        Assert.DoesNotContain(archive.Search(new ArchiveQuery(), contentLock, guarded, DuringCase2, PermissionView.None).Hits, h => h.Id.Source == ArchiveSource.PlayedCaseRecord);
        Assert.Contains(archive.Search(new ArchiveQuery(), contentLock, guarded, DuringCase2, Holding(RestrictedAccess)).Hits, h => h.Id.Source == ArchiveSource.PlayedCaseRecord);
    }

    [Fact]
    public void A_timeline_cannot_hold_a_record_of_another_revision_or_the_same_record_twice()
    {
        Assert.Throws<ArgumentException>(() => new CareerTimeline(Revision1, [Played(Revision2)]));
        Assert.Throws<ArgumentException>(() => new CareerTimeline(Revision2, [Played(Revision2), Played(Revision2)]));
        Assert.NotEqual(Played(Revision2, "a").EntryId, Played(Revision2, "b").EntryId);
    }

    [Fact]
    public void An_authored_file_and_a_played_record_never_share_an_identity()
    {
        var authored = ArchiveEntryId.Authored(OrdinaryFile);
        var played = new ArchiveEntryId(ArchiveSource.PlayedCaseRecord, OrdinaryFile.Value);
        Assert.NotEqual(authored, played);
        Assert.Throws<ArgumentException>(() => new ArchiveEntryId(ArchiveSource.AuthoredHistoricalFile, ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ArchiveEntryId((ArchiveSource)7, "x"));
    }

    // ---- stability under the lock (R28.8, R28.9) -----------------------------------------------------------------------------------------

    private static string Answers(PoliceArchive archive, ContentLock contentLock)
    {
        var result = archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), DuringCase1, Holding(RestrictedAccess));
        var documents = result.Hits.Select(h => archive.Open(h.Id, contentLock, EmptyTimeline(), DuringCase1, Holding(RestrictedAccess))!.Text);
        return string.Join("|", result.Hits.Select(h => h.Id + "=" + h.Title)) + "#" + string.Join("|", documents);
    }

    [Fact]
    public void Installing_correcting_adding_and_removing_unlocked_files_never_changes_the_answers_under_the_lock()
    {
        var store = Store();
        var archive = new PoliceArchive(store);
        var contentLock = LockOf(SetForCase1(store.Current));
        var expected = Answers(archive, contentLock);
        Assert.Empty(archive.MissingEntries(contentLock));

        store.Install(Ordinary("En rättad text som inte får synas i det låsta ärendet."));
        store.Install(new AuthoredHistoricalFile(Id("test:archive/ny-akt"), "Ny akt", "Tillkom senare.", new ArchiveAvailability(new WorldInstant(0), null, null)));
        store.Remove(LaterFile);
        store.Remove(NoRuleFile);
        Assert.Equal(expected, Answers(archive, contentLock));
        Assert.Empty(archive.MissingEntries(contentLock));

        // the correction is what a later Case would resolve, never what the locked Case reads
        Assert.Equal("En rättad text som inte får synas i det låsta ärendet.", store.Current.Single(f => f.Id == OrdinaryFile).Text);
        Assert.NotEqual(SetForCase1(store.Current).Single(e => e.Entry == OrdinaryFile).Digest, contentLock.ArchiveEntries.Single(e => e.Entry == OrdinaryFile).Digest);
    }

    [Fact]
    public void A_locked_file_that_is_removed_is_reported_missing_and_is_never_replaced_by_another_revision()
    {
        var store = Store();
        var archive = new PoliceArchive(store);
        var contentLock = LockOf(SetForCase1(store.Current));
        var locked = contentLock.ArchiveEntries.Single(e => e.Entry == OrdinaryFile);

        store.Install(Ordinary("Ersättning"));
        Assert.True(store.RemoveRevision(OrdinaryFile, locked.Digest));
        Assert.Equal([locked], archive.MissingEntries(contentLock));
        var thrown = Assert.Throws<LockedArchiveContentMissingException>(() => archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), DuringCase1, PermissionView.None));
        Assert.Equal([locked], thrown.Missing);
        Assert.Throws<LockedArchiveContentMissingException>(() => archive.Open(ArchiveEntryId.Authored(RestrictedFile), contentLock, EmptyTimeline(), DuringCase1, PermissionView.None));

        // the failure does not depend on the permissions of the caller, so it reveals nothing about a restricted file
        Assert.Throws<LockedArchiveContentMissingException>(() => archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), DuringCase1, Holding(RestrictedAccess)));
    }

    [Fact]
    public void The_installed_store_keeps_every_revision_and_serves_a_file_only_by_its_exact_digest()
    {
        var store = new ArchiveContentStore();
        var first = Ordinary();
        var second = Ordinary("Rättad.");
        store.Install(first);
        store.Install(second);
        Assert.Same(first, store.Find(OrdinaryFile, first.Digest));
        Assert.Same(second, store.Find(OrdinaryFile, second.Digest));
        Assert.Null(store.Find(OrdinaryFile, new string('0', 64)));
        Assert.Same(second, Assert.Single(store.Current));
        Assert.False(store.Remove(Id("test:archive/finns-inte")));
        Assert.True(store.Remove(OrdinaryFile));
        Assert.Null(store.Find(OrdinaryFile, first.Digest));
    }

    // ---- Owner decisions of 2026-12-30: earlier-Case admission, revision-bound validation, Case identity ----------------------------------

    private static readonly AuthoredId EarlierRestrictedFile = Id("test:archive/tidigare-begransad");

    /// <summary>An earlier-Case permitted file whose spoiler validation passed for exactly this revision, and which still requires an access.</summary>
    private static AuthoredHistoricalFile EarlierPermittedWithAccess() =>
        new(
            EarlierRestrictedFile,
            "Begränsat vittnesmål",
            "Ett vittne vars namn är skyddat.",
            new ArchiveAvailability(new WorldInstant(2_000_000), [Case1], ValidatedFor(Case1, EarlierRestrictedFile, "Begränsat vittnesmål", "Ett vittne vars namn är skyddat.")),
            RestrictedAccess);

    [Fact]
    public void Earlier_case_admission_overrides_only_the_visible_from_date_and_still_requires_current_access()
    {
        var store = Store();
        store.Install(EarlierPermittedWithAccess());
        var archive = new PoliceArchive(store);
        var set = SetForCase1(store.Current);
        Assert.Equal(ArchiveAdmission.EarlierCasePermission, set.Single(e => e.Entry == EarlierRestrictedFile).Admission);
        var contentLock = LockOf(set);
        var id = ArchiveEntryId.Authored(EarlierRestrictedFile);

        // before its VisibleFrom date (2_000_000) the file is admitted by the explicit permission, but without the access it is neither found nor opened, and nothing reveals it
        var without = archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), DuringCase1, PermissionView.None);
        Assert.DoesNotContain(EarlierRestrictedFile.Value, Ids(without));
        Assert.Equal(Ids(archive.Search(new ArchiveQuery("begränsat"), contentLock, EmptyTimeline(), DuringCase1, PermissionView.None)), Ids(archive.Search(new ArchiveQuery("finns inte"), contentLock, EmptyTimeline(), DuringCase1, PermissionView.None)));
        Assert.Null(archive.Open(id, contentLock, EmptyTimeline(), DuringCase1, PermissionView.None));
        Assert.Null(archive.Open(id, contentLock, EmptyTimeline(), DuringCase1, Holding(OtherAccess)));

        // with the access, the date override applies (the file is read before its VisibleFrom date), and losing the access removes it again at the next call
        Assert.Contains(EarlierRestrictedFile.Value, Ids(archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), DuringCase1, Holding(RestrictedAccess))));
        Assert.NotNull(archive.Open(id, contentLock, EmptyTimeline(), DuringCase1, Holding(RestrictedAccess)));
        Assert.Null(archive.Open(id, contentLock, EmptyTimeline(), DuringCase1, PermissionView.None));
    }

    [Fact]
    public void A_spoiler_validation_is_bound_to_the_content_revision_and_a_revised_file_is_not_admitted_to_the_earlier_case()
    {
        var validated = EarlierPermitted();
        Assert.Contains(validated.EntryId.Value, SetForCase1([validated]).Select(e => ArchiveEntryId.Authored(e.Entry).Value));

        // the same file with revised text keeps the old validation result, which names another content digest: not admitted, and its identity and rules are unchanged
        var revised = new AuthoredHistoricalFile(EarlierPermittedFile, validated.Title, "Ett reviderat vittnesmål som ingen granskat.", validated.Availability);
        Assert.NotEqual(validated.ContentDigest, revised.ContentDigest);
        Assert.Empty(SetForCase1([revised]));

        // a validation for another Case never admits this one, and a validation without a revision cannot be expressed
        var otherCase = new AuthoredHistoricalFile(EarlierPermittedFile, validated.Title, validated.Text, new ArchiveAvailability(new WorldInstant(2_000_000), [Case1], ValidatedFor(Case2, EarlierPermittedFile, validated.Title, validated.Text)));
        Assert.Empty(SetForCase1([otherCase]));
        Assert.Throws<ArgumentException>(() => new SpoilerValidationRef([new ValidatedRevision(Case1, string.Empty)]));

        // the content digest covers the content and not the rules, so changing only the availability keeps the validated revision
        Assert.Equal(validated.ContentDigest, new AuthoredHistoricalFile(EarlierPermittedFile, validated.Title, validated.Text, ArchiveAvailability.Never).ContentDigest);
    }

    [Fact]
    public void A_set_that_was_resolved_for_another_Case_cannot_be_locked_and_so_gives_no_access()
    {
        // the set resolved for the second Case offers files that the first Case does not admit. Supplying it for the first Case's lock is refused, whatever the content.
        var forCase2 = SetForCase2();
        Assert.Equal(Case2, forCase2.ForCase);
        Assert.Contains(forCase2, e => e.Entry == LaterFile);
        Assert.Throws<ArgumentException>(() => LockOf(forCase2));
        Assert.Throws<ArgumentException>(() => LockOf(SetForCase1(), Case2));

        // the lock that is accepted gives access only to the entries that were resolved for its own Case
        var archive = new PoliceArchive(Store());
        var contentLock = LockOf(SetForCase1());
        Assert.DoesNotContain(LaterFile.Value, Ids(archive.Search(new ArchiveQuery(), contentLock, EmptyTimeline(), DuringCase2, Holding(RestrictedAccess))));
        Assert.Null(archive.Open(ArchiveEntryId.Authored(LaterFile), contentLock, EmptyTimeline(), DuringCase2, Holding(RestrictedAccess)));
    }

    // ---- the boundary has no relevance, rank or score, and no dialogue access (R28.12) ---------------------------------------------------

    [Fact]
    public void Archive_types_carry_no_relevance_rank_or_score()
    {
        var names = typeof(IPoliceArchive).Assembly.GetTypes()
            .Where(t => t.Namespace == "StadensFall.Core.Archive" && t.IsPublic)
            .SelectMany(t => t.GetMembers().Select(m => $"{t.Name}.{m.Name}").Prepend(t.Name))
            .Where(n => System.Text.RegularExpressions.Regex.IsMatch(n, "relevan|rank|score|priority|importan|decisive|crucial", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .ToList();
        Assert.Empty(names);
    }
}
