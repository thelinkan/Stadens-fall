using StadensFall.Core.Identity;
using StadensFall.Core.World;
using Xunit;
using static StadensFall.Core.Tests.WorldTestSupport;

namespace StadensFall.Core.Tests;

/// <summary>
/// The <see cref="ContentLock"/> value (task 2.18, R22.1, contracts 4.6) and the dependency rule of the world view under a lock (contracts 4.3 and 14.6, Owner decision 3 of
/// round 1 and decisions 2 and 4 of round 2: recorded applied dependency edges, the active mystery).
/// </summary>
public sealed class ContentLockTests
{
    private static readonly string D1 = new('a', 64);
    private static readonly string D2 = new('b', 64);

    private static LockedArchiveEntry Arch(string name, string digest = "a", ArchiveAdmission admission = ArchiveAdmission.LaterCaseRule) =>
        new(A("x:archive/" + name), new string(digest[0], 64), admission);

    private static LockedMystery Mystery(string package = "a", int revision = 1) => new(A("x:mystery/m"), A(PackageId(package)), revision);

    private static AppliedDependency Edge(string from, string target, int targetRevision, bool optional) => new(A(PackageId(from)), A(PackageId(target)), targetRevision, optional);

    private static ContentLock Make(
        IEnumerable<LockedPackage> packages,
        IEnumerable<LockedPackage>? catalogues = null,
        LockedMystery? mystery = null,
        IEnumerable<AppliedDependency>? edges = null,
        string? generator = null,
        IEnumerable<GenerationInput>? inputs = null,
        IEnumerable<LockedArchiveEntry>? archive = null,
        int policy = 2,
        string tzdb = "2026f") =>
        ContentLock.Create(packages, catalogues, mystery ?? Mystery(), edges, generator, inputs, archive is null ? null : new ResolvedArchiveSet((mystery ?? Mystery()).Mystery, archive), policy, tzdb);

    [Fact]
    public void An_archive_set_that_was_resolved_for_another_Case_is_rejected_because_the_lock_mystery_is_the_Case_identity()
    {
        var other = new ResolvedArchiveSet(A("x:mystery/other"), [Arch("y")]);
        var thrown = Assert.Throws<ArgumentException>(() => ContentLock.Create([Lock("a", 1, D1)], null, Mystery(), null, null, null, other, 2, "2026f"));
        Assert.Equal("archiveEntries", thrown.ParamName);

        // the same entries for the lock's own Case are accepted, and the case identity is not part of what the lock records
        var own = ContentLock.Create([Lock("a", 1, D1)], null, Mystery(), null, null, null, new ResolvedArchiveSet(Mystery().Mystery, [Arch("y")]), 2, "2026f");
        Assert.Equal([Arch("y")], own.ArchiveEntries);
    }

    [Fact]
    public void A_lock_records_exact_revisions_digests_the_active_mystery_the_applied_edges_and_the_temporal_policy_and_sorts_them_canonically()
    {
        var @lock = Make([Lock("b", 2, D2), Lock("a", 1, D1)], [Lock("a", 1, D1)], edges: [Edge("b", "a", 1, true), Edge("a", "b", 2, false)]);
        Assert.Equal(["pkg:a", "pkg:b"], @lock.Packages.Select(p => p.Id.Value));
        Assert.Equal(D2, @lock.Find(A("pkg:b"))!.Digest);
        Assert.Null(@lock.Find(A("pkg:c")));
        Assert.Single(@lock.Catalogues);
        Assert.Equal(Mystery(), @lock.ActiveMystery);
        Assert.Equal([Edge("a", "b", 2, false), Edge("b", "a", 1, true)], @lock.AppliedDependencies);
        Assert.Equal(2, @lock.TemporalPolicy);
        Assert.Equal("2026f", @lock.Tzdb);
        Assert.Null(@lock.GeneratorVersion);
        Assert.Empty(@lock.GenerationInputs);
        Assert.Empty(@lock.ArchiveEntries);
    }

    [Fact]
    public void Locks_are_equal_by_value_and_independent_of_the_order_of_their_input()
    {
        var one = Make([Lock("a", 1, D1), Lock("b", 2, D2)], archive: [Arch("z"), Arch("y"), Arch("y")], inputs: [new("n2", "2"), new("n1", "1")], edges: [Edge("a", "b", 2, true), Edge("b", "a", 1, false)]);
        var two = Make([Lock("b", 2, D2), Lock("a", 1, D1)], archive: [Arch("y"), Arch("z")], inputs: [new("n1", "1"), new("n2", "2")], edges: [Edge("b", "a", 1, false), Edge("a", "b", 2, true)]);
        Assert.Equal(one, two);
        Assert.Equal(one.GetHashCode(), two.GetHashCode());
        Assert.Equal([Arch("y"), Arch("z")], one.ArchiveEntries);

        ContentLock Variant(string digest = "a", int policy = 2, LockedMystery? mystery = null, bool optional = true) =>
            Make([Lock("a", 1, digest == "a" ? D1 : D2), Lock("b", 2, D2)], archive: [Arch("y"), Arch("z")], inputs: [new("n1", "1"), new("n2", "2")], policy: policy, mystery: mystery, edges: [Edge("a", "b", 2, optional), Edge("b", "a", 1, false)]);
        Assert.Equal(one, Variant());
        Assert.NotEqual(one, Variant(digest: "b"));
        Assert.NotEqual(one, Variant(policy: 3));
        Assert.NotEqual(one, Variant(mystery: Mystery("b", 2)));
        Assert.NotEqual(one, Variant(optional: false));
        Assert.NotEqual(one, Make([Lock("a", 1, D1), Lock("b", 2, D2)], archive: [Arch("y"), Arch("z")], inputs: [new("n1", "1"), new("n2", "2")]));

        // the archive set is part of the lock: another digest (a correction), another admission basis or another entry makes another lock
        Assert.NotEqual(Make([Lock("a", 1, D1)], archive: [Arch("y")]), Make([Lock("a", 1, D1)], archive: [Arch("y", "b")]));
        Assert.NotEqual(Make([Lock("a", 1, D1)], archive: [Arch("y")]), Make([Lock("a", 1, D1)], archive: [Arch("y", admission: ArchiveAdmission.EarlierCasePermission)]));
        Assert.NotEqual(Make([Lock("a", 1, D1)], archive: [Arch("y")]), Make([Lock("a", 1, D1)]));
        Assert.NotEqual(Make([Lock("a", 1, D1)]), Make([Lock("a", 1, D1)], generator: "g1"));
    }

    [Fact]
    public void An_invalid_lock_is_not_created()
    {
        Assert.Throws<ArgumentException>(() => Make([]));
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1), Lock("a", 2, D1)]));
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 0, D1)]));
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, "ABC")]));
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1)], [Lock("a", 1, D2)]));
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1)], policy: 0));
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1)], inputs: [new("n", "1"), new("n", "2")]));

        // an archive entry has a digest, a known admission basis and one revision per lock
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1)], archive: [new(A("x:archive/y"), "ABC", ArchiveAdmission.LaterCaseRule)]));
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1)], archive: [new(A("x:archive/y"), D1, (ArchiveAdmission)9)]));
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1)], archive: [Arch("y"), Arch("y", "b")]));
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1)], archive: [null!]));

        // the active mystery is defined by a locked package at the locked revision (Owner decision 4 of round 2)
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1)], mystery: Mystery("zz", 1)));
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1)], mystery: Mystery("a", 2)));

        // an applied edge is recorded once and has a positive revision
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1), Lock("b", 1, D2)], edges: [Edge("a", "b", 1, false), Edge("a", "b", 1, true)]));
        Assert.Throws<ArgumentException>(() => Make([Lock("a", 1, D1), Lock("b", 1, D2)], edges: [Edge("a", "b", 0, false)]));
    }

    // ---- dependency rule of the world view under a lock (Owner decision 2 of round 2 of task 2.18) ---------------------------------------------

    private sealed class LaterWinsRule : IEntityMergeRule
    {
        public bool TryMerge(EntityDefinition earlier, EntityDefinition later, out EntityDefinition merged)
        {
            merged = later;
            return true;
        }
    }

    // Package b depends on package a and both define "x:shared". Only a dependency that is applied orders the two definitions.
    private static WorldViewResult TwoDefinitions(PackageDependencyRef dependency, bool recorded, bool targetLocked = true, int targetRevision = 1, int recordedRevision = 1)
    {
        var a = Pkg("a", targetRevision, "a") with { Entities = [Def(EntityKind.Building, "x:shared", EntityValidity.Unknown)] };
        var b = Pkg("b", 1, "b") with { Entities = [Def(EntityKind.Building, "x:shared", EntityValidity.Always)], Dependencies = [dependency] };
        LockedPackage[] locks = targetLocked ? [Lock("a", targetRevision, "a"), Lock("b", 1, "b")] : [Lock("b", 1, "b")];
        AppliedDependency[] edges = recorded ? [Edge("b", "a", recordedRevision, dependency.Optional)] : [];
        return WorldView.Build(locks, [a, b], new LaterWinsRule(), edges);
    }

    private static PackageDependencyRef Dep(int min, int? max, bool optional) => new(A("pkg:a"), min, max, optional);

    [Fact]
    public void An_optional_dependency_orders_a_merge_only_when_the_lock_records_it_as_applied()
    {
        // recorded: applied, so b merges over a
        Assert.True(TwoDefinitions(Dep(1, null, true), recorded: true).IsSuccess);

        // not recorded: not applied, although the target is locked and satisfies the declaration. Nothing orders the two definitions (SFC-REF-004).
        var notRecorded = TwoDefinitions(Dep(1, null, true), recorded: false);
        Assert.Null(notRecorded.View);
        Assert.Contains(notRecorded.Diagnostics, d => d.Code == "SFC-REF-004");

        // a required dependency is applied without a record
        Assert.True(TwoDefinitions(Dep(1, null, false), recorded: false).IsSuccess);
    }

    [Fact]
    public void An_optional_dependency_that_the_lock_does_not_record_is_ignored_whether_or_not_its_target_is_locked_or_installed()
    {
        // the target is installed but not in the lock (it was installed after the lock was taken): ignored, no error, no precedence
        var b = Pkg("b", 1, "b") with { Dependencies = [Dep(1, null, true)] };
        var result = WorldView.Build([Lock("b", 1, "b")], [Pkg("a", 1, "a"), b]);
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Diagnostics);

        // the target is not installed at all: the same
        Assert.True(WorldView.Build([Lock("b", 1, "b")], [b]).IsSuccess);
    }

    [Fact]
    public void A_recorded_dependency_whose_target_is_missing_from_the_lock_is_world_012()
    {
        var optional = Dep(1, null, true);

        // the target is not locked (it is installed): the lock is not closed
        Assert.Equal(WorldDiagnosticCodes.LockNotClosed, Codes(TwoDefinitions(optional, recorded: true, targetLocked: false)));

        // the target is locked at another revision than the recorded one
        Assert.Equal(WorldDiagnosticCodes.LockNotClosed, Codes(TwoDefinitions(optional, recorded: true, recordedRevision: 2)));

        // the package that the edge starts from is not locked
        var result = WorldView.Build([Lock("a", 1, "a")], [Pkg("a", 1, "a")], null, [Edge("b", "a", 1, true)]);
        Assert.Equal(WorldDiagnosticCodes.LockNotClosed, Codes(result));
    }

    [Fact]
    public void A_required_dependency_that_is_not_in_the_lock_is_world_012_whether_or_not_it_is_recorded()
    {
        var b = Pkg("b", 1, "b") with { Dependencies = [PackageDependencyRef.Required(A("pkg:a"))] };
        var notClosed = WorldView.Build([Lock("b", 1, "b")], [Pkg("a", 1, "a"), b]);
        Assert.Equal(WorldDiagnosticCodes.LockNotClosed, Codes(notClosed));
        Assert.Null(notClosed.View);
    }

    [Fact]
    public void The_collections_of_a_lock_cannot_be_changed_by_casting_them_or_by_changing_the_input_lists_afterwards()
    {
        // M01 post-gate review (2026-12-30), finding 2.
        var packages = new List<LockedPackage> { Lock("a", 1, D1), Lock("b", 2, D2) };
        var catalogues = new List<LockedPackage> { Lock("a", 1, D1) };
        var edges = new List<AppliedDependency> { Edge("a", "b", 2, false) };
        var inputs = new List<GenerationInput> { new("seed", "1") };
        var archive = new List<LockedArchiveEntry> { Arch("y") };
        var @lock = ContentLock.Create(packages, catalogues, Mystery(), edges, null, inputs, new ResolvedArchiveSet(Mystery().Mystery, archive), 2, "2026f");
        var before = Make([Lock("a", 1, D1), Lock("b", 2, D2)], [Lock("a", 1, D1)], edges: [Edge("a", "b", 2, false)], inputs: [new GenerationInput("seed", "1")], archive: [Arch("y")]);

        packages.Add(Lock("c", 3, D1));
        catalogues.Clear();
        edges.Clear();
        inputs.Clear();
        archive.Clear();
        Assert.Equal(before, @lock);

        AssertNotMutable(@lock.Packages, Lock("c", 3, D1));
        AssertNotMutable(@lock.Catalogues, Lock("c", 3, D1));
        AssertNotMutable(@lock.AppliedDependencies, Edge("b", "a", 1, true));
        AssertNotMutable(@lock.GenerationInputs, new GenerationInput("x", "y"));
        AssertNotMutable(@lock.ArchiveEntries, Arch("z"));
        Assert.Equal(before, @lock);
        Assert.Equal(2, @lock.Packages.Count);
    }

    private static void AssertNotMutable<T>(IReadOnlyList<T> exposed, T item)
    {
        Assert.False(exposed is List<T>, "The exposed collection is a List<T> that a caller can cast back and change.");
        Assert.False(exposed is T[], "The exposed collection is an array that a caller can cast back and change.");
        if (exposed is ICollection<T> collection)
        {
            Assert.True(collection.IsReadOnly, "The exposed collection implements a writable ICollection<T>.");
            Assert.ThrowsAny<NotSupportedException>(() => collection.Add(item));
        }

        if (exposed is System.Collections.IList list)
        {
            Assert.True(list.IsReadOnly || list.IsFixedSize, "The exposed collection implements a writable IList.");
        }
    }
}
