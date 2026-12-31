using StadensFall.Core.Archive;
using StadensFall.Core.Evaluation;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using Xunit;
using static StadensFall.Core.Tests.WorldTestSupport;

namespace StadensFall.Core.Tests;

/// <summary>
/// M01 post-gate review (2026-12-30), finding 2: the explicitly immutable domain snapshots must be genuinely immutable. Neither a later change of a list that was passed to
/// the constructor, nor a cast of an exposed collection back to a mutable type, may change a snapshot.
/// </summary>
public sealed class ImmutableSnapshotTests
{
    private const string Career = "0123456789abcdef0123456789abcdef";

    private static EntityId Person(string local) => EntityId.Authored(EntityKind.Person, A("test:person/" + local));

    private static RecordId Rid(long n) => new(EntityIdentity.From(new GeneratedId(CareerId.Parse(Career).Value, n)));

    private static PropositionId P(string local) => new(A("test:prop/" + local));

    private static void AssertNotMutable<T>(IReadOnlyList<T> exposed, T item)
    {
        Assert.False(exposed is List<T>, "The exposed collection is a List<T> that a caller can cast back and change.");
        Assert.False(exposed is T[] { Length: > 0 }, "The exposed collection is an array that a caller can cast back and change.");
        if (exposed is ICollection<T> collection)
        {
            Assert.True(collection.IsReadOnly, "The exposed collection implements a writable ICollection<T>.");
            Assert.ThrowsAny<NotSupportedException>(() => collection.Add(item));
        }
    }

    private static void AssertNotMutable<T>(IReadOnlySet<T> exposed)
    {
        Assert.False(exposed is HashSet<T>, "The exposed set is a HashSet<T> that a caller can cast back and change.");
        if (exposed is ISet<T> set)
        {
            Assert.True(set.IsReadOnly || exposed is System.Collections.Immutable.IImmutableSet<T>, "The exposed set implements a writable ISet<T>.");
        }
    }

    [Fact]
    public void A_submission_keeps_what_was_submitted_when_the_callers_lists_change_afterwards()
    {
        var suspects = new List<EntityId> { Person("anna") };
        var records = new List<RecordId> { Rid(1), Rid(2) };
        var submission = new Submission(suspects, records);
        var same = new Submission([Person("anna")], [Rid(1), Rid(2)]);

        suspects.Add(Person("bertil"));
        records.Clear();

        Assert.Single(submission.SuspectIds);
        Assert.Equal(2, submission.SupportingRecords.Count);
        Assert.Equal(same, submission);
        Assert.Equal(same.GetHashCode(), submission.GetHashCode());
        AssertNotMutable(submission.SuspectIds, Person("x"));
        AssertNotMutable(submission.SupportingRecords, Rid(9));
    }

    [Fact]
    public void A_feedback_meaning_and_an_archive_search_result_keep_their_content_when_the_callers_lists_change_afterwards()
    {
        var notes = new List<FeedbackNoteText> { new(new NoteTextRef("Anteckning", null)) };
        var meaning = new FeedbackMeaning(FeedbackCategory.SupportIncomplete, notes);
        var hits = new List<ArchiveHit> { new(ArchiveEntryId.Authored(A("test:archive/a")), "A") };
        var result = new ArchiveSearchResult(hits);

        notes.Clear();
        hits.Clear();

        Assert.Single(meaning.Notes);
        Assert.Single(result.Hits);
        AssertNotMutable(meaning.Notes, new FeedbackNoteText(new NoteTextRef("x", null)));
        AssertNotMutable(result.Hits, new ArchiveHit(ArchiveEntryId.Authored(A("test:archive/b")), "B"));
    }

    [Fact]
    public void The_suspect_sets_and_the_combination_target_of_evaluation_content_cannot_be_changed_by_casting_them()
    {
        var requirement = new Requirement("r", P("p"), EvidenceStrength.Indication);
        var combination = new EvidenceCombination("c", [requirement], [Person("anna")]);
        var rule = new CounterEvidenceRule(
            "rule",
            new CounterTrigger(new PropositionPattern(P("p"), RelationKind.Contradicts), null),
            [Person("anna")],
            new CombinationsTarget(["c"]),
            CounterEffect.Weaken);

        AssertNotMutable(combination.Suspects!);
        AssertNotMutable(rule.AppliesTo!);
        AssertNotMutable(((CombinationsTarget)rule.Target).Combinations);
    }

    [Fact]
    public void A_world_view_result_and_a_world_view_expose_no_mutable_collection()
    {
        var failed = WorldView.Build([Lock("a", 9, "x")], []);
        Assert.Null(failed.View);
        AssertNotMutable(failed.Diagnostics, new WorldDiagnostic("SFC-WORLD-000", "s", "m"));

        var diagnostics = new List<WorldDiagnostic> { new("SFC-WORLD-000", "s", "m") };
        var copied = new WorldViewResult(null, diagnostics);
        diagnostics.Clear();
        Assert.Single(copied.Diagnostics);

        var person = E(EntityKind.Person, "base:per0");
        var building = E(EntityKind.Building, "base:b0");
        var basePackage = Pkg("base", 1, "b") with { Entities = [Def(EntityKind.Person, "base:per0", EntityValidity.Always), Def(EntityKind.Building, "base:b0", EntityValidity.Always)] };
        var relationship = new DatedRelationship(A("base:own"), RelationshipKind.Ownership, person, building, TimeInterval.StartingAt(T(0)), ValueSource.Authored);
        var withRelationship = Pkg("ext", 1, "e", "base") with { Relationships = [relationship] };
        var view = WorldView.Build([Lock("base", 1, "b"), Lock("ext", 1, "e")], [basePackage, withRelationship]).View!;
        Assert.Single(view.Relationships);
        AssertNotMutable(view.Relationships, view.Relationships[0]);
    }

    // Mutable-state review (Owner decision 4, 2026-12-30): a source is mutable world state, but its capture areas are fixed at construction and are shared by every copy made with WithCustody.
    [Fact]
    public void The_capture_areas_of_a_source_cannot_be_changed_by_casting_them_or_by_changing_the_input_list()
    {
        var content = new History<string>();
        content.Append(new Dated<string>("Text.", TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
        var areaA = new CaptureArea(new CaptureAreaId(A("test:area/a")), content);
        var areaB = new CaptureArea(new CaptureAreaId(A("test:area/b")), content);
        var input = new List<CaptureArea> { areaA };
        var source = new Source(
            EntityId.Authored(EntityKind.Record, A("test:record/letter")), SourceKind.Document, EntityId.Authored(EntityKind.Location, A("test:location/hall")),
            SourceState.Accessible, Custody.InSitu, AcquisitionMethods.Photograph, content, input);
        input.Add(areaB);
        Assert.Single(source.CaptureAreas);
        AssertNotMutable(source.CaptureAreas, areaB);
        Assert.Single(source.WithCustody(Custody.SecuredAtStation).CaptureAreas);
    }
}
