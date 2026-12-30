using CsCheck;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using Xunit;
using static StadensFall.Core.Tests.WorldTestSupport;

namespace StadensFall.Core.Tests;

/// <summary>
/// Task 2.19, Core part: the Property 6 retest and the world-view precedence part of Property 8, both driven through the real <see cref="ContentLock"/> of task 2.18
/// (<c>ContentLock.Create</c>, its <c>Packages</c> and <c>AppliedDependencies</c>) instead of the minimal <see cref="LockedPackage"/> input of task 2.13.
/// <para>
/// The Core assembly does not reference the content project, so the world view is fed the way <c>ContentValidator.ValidateLocked</c> feeds it:
/// <c>WorldView.Build(lock.Packages, installed, rule, lock.AppliedDependencies)</c>. The same retest through <c>IContentResolver</c> (missing and mismatched
/// locked revisions, availability of the locked content) is in <c>tests/StadensFall.Content.Tests/ContentLockIsolationPropertyTests.cs</c>. No dated content kind
/// exists as content before task 9.1, so the entities here are <see cref="InstalledPackage"/> inputs, and task 9.6 re-runs Property 6 with the real kinds.
/// </para>
/// Every property takes one integer seed, builds the scenario from it with <see cref="Random"/> and prints the seed and the scenario on a failure (CsCheck prints its own
/// seed as well). The oracles are written again here and share no code with the world view.
/// </summary>
public class ContentLockIsolationPropertyTests
{
    private const int Iterations = 200;

    private static string Hex(int i) => i.ToString("x").PadLeft(64, '0');

    private static readonly LockedMystery NoMystery = new(A("x:mystery/m"), A("pkg:p0"), 1);

    // ==== the generated scenario ===========================================================================================

    private sealed record Ent(EntityId Id, int Form, long? From, long? To, PersonLife? Life);

    private sealed class Scenario
    {
        public List<InstalledPackage> Installed { get; } = [];

        public ContentLock Lock { get; set; } = null!;

        public List<Ent> Locked { get; } = [];

        public HashSet<EntityId> OutsideOnly { get; } = [];
    }

    private static EntityValidity ValidityOf(Ent e) => e.Form switch
    {
        0 => EntityValidity.Always,
        1 => EntityValidity.Unknown,
        _ => EntityValidity.During(e.From is { } f && e.To is { } t ? Between(f, t) : e.From is { } f2 ? TimeInterval.StartingAt(T(f2)) : TimeInterval.EndingBefore(T(e.To!.Value))),
    };

    private static ContentLock LockOf(IEnumerable<InstalledPackage> locked, string mysteryPackage)
    {
        var list = locked.ToList();
        var ids = list.Select(p => p.Id).ToHashSet();
        var edges = list.SelectMany(p => p.Dependencies.Where(d => ids.Contains(d.Package)).Select(d => new AppliedDependency(p.Id, d.Package, 1, d.Optional)));
        return ContentLock.Create(
            list.Select(p => new LockedPackage(p.Id, p.Revision, p.Digest)),
            null,
            new LockedMystery(A("x:mystery/m"), A(PackageId(mysteryPackage)), 1),
            edges,
            null,
            null,
            null,
            2,
            "2026f");
    }

    private static Scenario Generate(Random r)
    {
        var s = new Scenario();
        var originals = new List<(InstalledPackage Package, List<Ent> Entities, List<string> Dependencies)>();
        var count = r.Next(1, 5);
        for (var i = 0; i < count; i++)
        {
            var id = $"p{i}";
            var dependencies = Enumerable.Range(0, i).Where(_ => r.Next(3) == 0).Select(k => $"p{k}").ToList();
            var entities = new List<Ent>();
            var lives = new List<PersonLifeRecord>();
            for (var j = r.Next(1, 5); j > 0; j--)
            {
                var kind = new[] { EntityKind.Person, EntityKind.Person, EntityKind.Building, EntityKind.Business, EntityKind.Location }[r.Next(5)];
                var form = r.Next(5) switch { 0 => 0, 1 => 1, _ => 2 };
                long? from = null, to = null;
                if (form == 2)
                {
                    var a = r.Next(-2, 22);
                    var b = a + r.Next(1, 12);
                    switch (r.Next(4))
                    {
                        case 0: from = a; break;
                        case 1: to = b; break;
                        default: from = a; to = b; break;
                    }
                }

                PersonLife? life = null;
                if (kind == EntityKind.Person && r.Next(100) < 85)
                {
                    life = RandomLife(r);
                    for (var tries = 0; tries < 20 && LifeOracle.Worlds(life).Count == 0; tries++)
                    {
                        life = RandomLife(r);
                    }

                    if (LifeOracle.Worlds(life).Count == 0)
                    {
                        life = new PersonLife(BirthRecord.Unknown, DeathRecord.NoDeathInTimeline);
                    }
                }

                var entity = new Ent(E(kind, $"{id}:e{entities.Count}"), form, from, to, life);
                entities.Add(entity);
                if (life is not null)
                {
                    lives.Add(new PersonLifeRecord(entity.Id, life));
                }
            }

            var package = Pkg(id, 1, Hex(i), dependencies.ToArray()) with
            {
                Entities = entities.Select(e => new EntityDefinition(e.Id, ValidityOf(e))).ToList(),
                Lives = lives,
            };
            originals.Add((package, entities, dependencies));
        }

        var chosen = originals.Where(_ => r.Next(2) == 0).Select(o => o.Package.Id.Value).ToHashSet();
        if (chosen.Count == 0)
        {
            chosen.Add(PackageId("p0"));
        }

        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var o in originals.Where(o => chosen.Contains(o.Package.Id.Value)))
            {
                foreach (var dependency in o.Dependencies)
                {
                    changed |= chosen.Add(PackageId(dependency));
                }
            }
        }

        var locked = new List<InstalledPackage>();
        foreach (var o in originals)
        {
            s.Installed.Add(o.Package with { ReleasedAt = T(r.Next(-1000, 1000)) });
            if (chosen.Contains(o.Package.Id.Value))
            {
                locked.Add(o.Package);
                s.Locked.AddRange(o.Entities);
            }
            else
            {
                foreach (var e in o.Entities)
                {
                    s.OutsideOnly.Add(e.Id);
                }
            }
        }

        s.Lock = LockOf(locked, locked[0].Id.Value);
        AddLater(r, s);
        return s;
    }

    /// <summary>Content installed after the lock was taken: other revisions of locked packages (same ids, other validity), new packages, any release date, any order.</summary>
    private static void AddLater(Random r, Scenario s)
    {
        foreach (var locked in s.Lock.Packages.Where(_ => r.Next(2) == 0))
        {
            var original = s.Installed.First(p => p.Id == locked.Id && p.Revision == 1);
            s.Installed.Add(original with
            {
                Revision = 2 + r.Next(3),
                Digest = Hex(900 + r.Next(50)),
                ReleasedAt = T(r.Next(-100_000, 100_000)),
                Entities = original.Entities.Select(e => e with { Validity = EntityValidity.Always }).ToList(),
                Lives = [],
            });
        }

        // a second copy of a locked revision with another digest would be SFC-DEP-007 and is covered by the lock property below, not here
        for (var k = r.Next(0, 3); k > 0; k--)
        {
            var id = $"q{k}";
            var entity = Def(EntityKind.Building, $"{id}:e0", EntityValidity.Always);
            s.Installed.Add(Pkg(id, 1, Hex(800 + k), s.Lock.Packages.Select(l => l.Id.Value).Take(1).ToArray()) with { Entities = [entity], ReleasedAt = T(r.Next(-100_000, 100_000)) });
            s.OutsideOnly.Add(entity.Id);
        }

        for (var i = s.Installed.Count - 1; i > 0; i--)
        {
            var j = r.Next(i + 1);
            (s.Installed[i], s.Installed[j]) = (s.Installed[j], s.Installed[i]);
        }
    }

    // The availability formula, written out again: a definite "not available" wins over "undetermined", which wins over "available".
    private static (AvailabilityState State, AvailabilityReason? Reason) Expect(Ent e, long d)
    {
        (AvailabilityState, AvailabilityReason?) validity = e.Form switch
        {
            0 => (AvailabilityState.Available, AvailabilityReason.None),
            1 => (AvailabilityState.Undetermined, AvailabilityReason.ValidityUnknown),
            _ => e.From is { } f && d < f ? (AvailabilityState.Unavailable, AvailabilityReason.NotYetValid)
                : e.To is { } t && d >= t ? (AvailabilityState.Unavailable, AvailabilityReason.NoLongerValid)
                : (AvailabilityState.Available, AvailabilityReason.None),
        };
        (AvailabilityState, AvailabilityReason?) life = (AvailabilityState.Available, AvailabilityReason.None);
        if (e.Id.Kind == EntityKind.Person)
        {
            life = e.Life is null
                ? (AvailabilityState.Undetermined, AvailabilityReason.NoLifeRecord)
                : LifeOracle.Status(e.Life, d) switch
                {
                    LifeStatus.Alive => (AvailabilityState.Available, AvailabilityReason.None),
                    LifeStatus.Dead => (AvailabilityState.Unavailable, AvailabilityReason.Deceased),
                    LifeStatus.NotYetBorn => (AvailabilityState.Unavailable, AvailabilityReason.NotYetBorn),
                    _ => (AvailabilityState.Undetermined, null),
                };
        }

        if (validity.Item1 == AvailabilityState.Unavailable) { return validity; }
        if (life.Item1 == AvailabilityState.Unavailable) { return life; }
        if (validity.Item1 == AvailabilityState.Undetermined) { return validity; }
        if (life.Item1 == AvailabilityState.Undetermined) { return life; }
        return validity;
    }

    private static string DescribeScenario(Scenario s) =>
        $"lock [{string.Join(", ", s.Lock.Packages.Select(l => $"{l.Id}@{l.Revision}"))}] edges [{string.Join(", ", s.Lock.AppliedDependencies.Select(e => $"{e.Package}->{e.Target}"))}] installed [{string.Join(", ", s.Installed.Select(p => $"{p.Id}@{p.Revision}"))}] entities "
        + string.Join("; ", s.Locked.Select(e => $"{e.Id} form {e.Form} [{e.From},{e.To}) {(e.Life is { } l ? Describe(l) : "no life")}"));

    private static WorldViewResult BuildUnder(ContentLock contentLock, IReadOnlyList<InstalledPackage> installed, IEntityMergeRule? rule = null) =>
        WorldView.Build(contentLock.Packages, installed, rule, contentLock.AppliedDependencies);

    // ==== Property 6 retest through the real ContentLock ===================================================================

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R11.3, R11.4, R19.2, R22.2**
    /// Retest of task 2.13 with a real <see cref="ContentLock"/> in place of the minimal lock: the available, unavailable and undetermined entities at every date equal the
    /// oracle for the locked content. Identities that exist only outside the lock are unavailable for that reason and unknown ones are not defined.
    /// </summary>
    [Fact]
    public void Property_6_retest_availability_under_a_real_content_lock_equals_the_oracle()
    {
        Gen.Int.Sample(
            seed =>
            {
                var s = Generate(new Random(seed));
                var result = BuildUnder(s.Lock, s.Installed);
                if (!result.IsSuccess)
                {
                    return false;
                }

                var view = result.View!;
                if (!view.Entities.SequenceEqual(s.Locked.Select(e => e.Id).OrderBy(i => i.ToString(), StringComparer.Ordinal)))
                {
                    return false;
                }

                for (var d = -4L; d <= 24; d++)
                {
                    var expectedAvailable = new List<EntityId>();
                    foreach (var e in s.Locked)
                    {
                        var expected = Expect(e, d);
                        var actual = view.AvailabilityAt(e.Id, T(d));
                        if (actual is null || actual.State != expected.State || (expected.Reason is { } reason && actual.Reason != reason))
                        {
                            return false;
                        }

                        if (expected.State == AvailabilityState.Available)
                        {
                            expectedAvailable.Add(e.Id);
                        }
                    }

                    var order = Comparer<EntityId>.Create((a, b) => string.CompareOrdinal(a.ToString(), b.ToString()));
                    if (!view.AvailableAt(T(d)).Order(order).SequenceEqual(expectedAvailable.Order(order))
                        || view.AvailableAt(T(d)).Count + view.UnavailableAt(T(d)).Count + view.UndeterminedAt(T(d)).Count != s.Locked.Count)
                    {
                        return false;
                    }
                }

                return s.OutsideOnly.Where(id => s.Locked.All(l => l.Id != id)).All(id => view.AvailabilityAt(id, T(0)) is { State: AvailabilityState.Unavailable, Reason: AvailabilityReason.OutsideLock })
                    && view.AvailabilityAt(E(EntityKind.Building, "nobody:nothing"), T(0)) is null;
            },
            iter: Iterations,
            print: seed => $"seed {seed}: {DescribeScenario(Generate(new Random(seed)))}");
    }

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R11.4, R19.3, R22.2**
    /// Property 8 (world view part), same retest: installing further content after the lock was taken, changing the release date of every package and changing the order
    /// of the installed packages leave every answer under the lock unchanged.
    /// </summary>
    [Fact]
    public void Property_6_retest_content_installed_later_and_release_dates_do_not_change_any_answer_under_a_real_content_lock()
    {
        Gen.Int.Sample(
            seed =>
            {
                var s = Generate(new Random(seed));
                var first = BuildUnder(s.Lock, s.Installed);
                var r = new Random(seed ^ 0x5EED);
                var extra = new Scenario { Lock = s.Lock };
                extra.Installed.AddRange(s.Installed.Select(p => p with { ReleasedAt = T(r.Next(int.MinValue, int.MaxValue)) }));
                AddLater(r, extra);
                var second = BuildUnder(s.Lock, extra.Installed);
                if (!first.IsSuccess || !second.IsSuccess || !first.View!.Entities.SequenceEqual(second.View!.Entities))
                {
                    return false;
                }

                for (var d = -4L; d <= 24; d++)
                {
                    if (!first.View.AllAt(T(d)).SequenceEqual(second.View.AllAt(T(d))))
                    {
                        return false;
                    }
                }

                return true;
            },
            iter: Iterations,
            print: seed => $"seed {seed}: {DescribeScenario(Generate(new Random(seed)))}");
    }

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R22.2**
    /// A locked revision that is not installed (SFC-DEP-008, never replaced), a locked digest that does not match (SFC-DEP-007) and a lock that is not closed
    /// (SFC-WORLD-012) give diagnostics and no view under a real lock, however many other revisions are installed. A package listed twice (SFC-WORLD-013) and an empty
    /// lock cannot be made at all: <c>ContentLock.Create</c> refuses them, so the lock never reaches the view in that state.
    /// </summary>
    [Fact]
    public void Property_6_retest_a_missing_or_mismatched_real_lock_gives_diagnostics_and_never_a_partial_view()
    {
        Gen.Int.Sample(
            seed =>
            {
                var r = new Random(seed);
                var p0 = Pkg("p0", 1, Hex(0)) with { Entities = [Def(EntityKind.Building, "p0:b", EntityValidity.Always)] };
                var p1 = Pkg("p1", 1, Hex(1), "p0") with { Entities = [Def(EntityKind.Building, "p1:b", EntityValidity.Always)] };
                var installed = new List<InstalledPackage> { p0, p1, p0 with { Revision = 2 }, p1 with { Revision = 9 } };
                var entries = new List<LockedPackage> { Lock("p0", 1, Hex(0)), Lock("p1", 1, Hex(1)) };
                var expected = new List<string>();
                var edges = new List<AppliedDependency> { new(A("pkg:p1"), A("pkg:p0"), 1, false) };
                switch (r.Next(6))
                {
                    case 1:
                        var slot = r.Next(2);
                        entries[slot] = Lock($"p{slot}", 3, Hex(slot));
                        if (slot == 0)
                        {
                            edges[0] = edges[0] with { TargetRevision = 3 };
                        }

                        expected.Add(WorldDiagnosticCodes.LockedRevisionUnavailable);
                        break;
                    case 2:
                        entries[1] = Lock("p1", 1, Hex(77));
                        expected.Add(WorldDiagnosticCodes.DigestConflict);
                        break;
                    case 3:
                        entries.RemoveAt(0);
                        edges.Clear();
                        expected.Add(WorldDiagnosticCodes.LockNotClosed);
                        break;
                    case 4:
                        if (!ThrowsOnDuplicate(entries[0]) || !ThrowsOnEmpty())
                        {
                            return false;
                        }

                        break;
                }

                var mystery = new LockedMystery(A("x:mystery/m"), entries[0].Id, entries[0].Revision);
                var contentLock = ContentLock.Create(entries, null, mystery, edges, null, null, null, 2, "2026f");
                var result = BuildUnder(contentLock, installed);
                if (expected.Count == 0)
                {
                    return result.IsSuccess && result.Diagnostics.Count == 0;
                }

                return !result.IsSuccess && result.View is null && result.Diagnostics.Select(d => d.Code).Distinct().Order(StringComparer.Ordinal).SequenceEqual(expected);
            },
            iter: Iterations,
            print: seed => $"seed {seed}");

        static bool ThrowsOnDuplicate(LockedPackage entry)
        {
            try
            {
                ContentLock.Create([entry, entry], null, new LockedMystery(A("x:mystery/m"), entry.Id, entry.Revision), null, null, null, null, 2, "2026f");
                return false;
            }
            catch (ArgumentException)
            {
                return true;
            }
        }

        static bool ThrowsOnEmpty()
        {
            try
            {
                ContentLock.Create([], null, NoMystery, null, null, null, null, 2, "2026f");
                return false;
            }
            catch (ArgumentException)
            {
                return true;
            }
        }
    }

    // ==== Property 8: merge precedence under the real lock ==================================================================

    private sealed class LaterWinsRule : IEntityMergeRule
    {
        public bool TryMerge(EntityDefinition earlier, EntityDefinition later, out EntityDefinition merged)
        {
            merged = later;
            return true;
        }
    }

    private sealed record Dep(int From, string Target, bool Optional, bool Recorded);

    private sealed class PrecedenceScenario
    {
        public int Packages { get; init; }

        public List<Dep> Dependencies { get; } = [];

        public HashSet<int> Definers { get; } = [];

        /// <summary>Optional dependencies of locked packages on packages that are installed after the lock was taken and so are not in it.</summary>
        public List<int> LaterTargets { get; } = [];
    }

    private static PrecedenceScenario GeneratePrecedence(Random r)
    {
        var s = new PrecedenceScenario { Packages = r.Next(2, 6) };
        for (var i = 0; i < s.Packages; i++)
        {
            for (var k = 0; k < i; k++)
            {
                if (r.Next(3) == 0)
                {
                    var optional = r.Next(2) == 0;
                    s.Dependencies.Add(new Dep(i, $"p{k}", optional, !optional || r.Next(2) == 0));
                }
            }

            if (r.Next(4) == 0)
            {
                s.LaterTargets.Add(i);
            }
        }

        for (var i = 0; i < s.Packages; i++)
        {
            if (r.Next(3) != 0)
            {
                s.Definers.Add(i);
            }
        }

        while (s.Definers.Count < 2)
        {
            s.Definers.Add(r.Next(s.Packages));
        }

        return s;
    }

    private static string DescribePrecedence(PrecedenceScenario s) =>
        $"{s.Packages} packages, definers [{string.Join(",", s.Definers.Order())}], dependencies [{string.Join(", ", s.Dependencies.Select(d => $"p{d.From}->{d.Target}{(d.Optional ? "?" : string.Empty)}{(d.Recorded ? "!" : string.Empty)}"))}], later targets [{string.Join(",", s.LaterTargets)}]";

    /// <summary>
    /// Feature: stadens-fall, Property 8: Content lock isolation.
    /// **Validates: Requirements R22.2, R28.8**
    /// Only dependency edges that the lock recorded establish merge precedence in the world view of a real <see cref="ContentLock"/>. A required dependency is recorded
    /// when the lock is created, an optional dependency only when creation selected it. An optional dependency that was not recorded orders nothing although its target is
    /// locked, and an optional dependency on a package that is installed only after the lock was taken (and so is not in the lock) neither orders nor disturbs anything,
    /// whatever that package defines. The oracle takes the transitive closure of the recorded edges: the definitions of one identity are accepted exactly when every two
    /// definers are ordered by it, and then the definer that depends on all the others decides. Otherwise the identity is SFC-REF-004 and there is no view.
    /// </summary>
    [Fact]
    public void Property_8_only_recorded_applied_dependencies_establish_merge_precedence_under_a_real_lock()
    {
        Gen.Int.Sample(
            seed =>
            {
                var s = GeneratePrecedence(new Random(seed));
                var (contentLock, installed) = BuildPrecedence(s, withLater: false);
                var (_, installedLater) = BuildPrecedence(s, withLater: true);

                var closure = Enumerable.Range(0, s.Packages).ToDictionary(i => i, _ => new HashSet<int>());
                for (var round = 0; round < s.Packages; round++)
                {
                    foreach (var d in s.Dependencies.Where(d => d.Recorded))
                    {
                        var target = int.Parse(d.Target[1..]);
                        closure[d.From].Add(target);
                        closure[d.From].UnionWith(closure[target]);
                    }
                }

                var definers = s.Definers.Order().ToList();
                var ordered = definers.All(a => definers.All(b => a == b || closure[a].Contains(b) || closure[b].Contains(a)));
                foreach (var set in new[] { installed, installedLater })
                {
                    var result = BuildUnder(contentLock, set, new LaterWinsRule());
                    if (!ordered)
                    {
                        if (result.IsSuccess || result.View is not null || !result.Diagnostics.Any(d => d.Code == WorldDiagnosticCodes.DuplicateIdentity))
                        {
                            return false;
                        }

                        continue;
                    }

                    var top = definers.Single(a => definers.All(b => a == b || closure[a].Contains(b)));
                    var actual = result.View?.AvailabilityAt(E(EntityKind.Building, "x:s"), T(0));
                    var expectedState = top % 2 == 0 ? AvailabilityState.Available : AvailabilityState.Undetermined;
                    if (!result.IsSuccess || actual is null || actual.State != expectedState)
                    {
                        return false;
                    }
                }

                return true;
            },
            iter: Iterations,
            print: seed => $"seed {seed}: {DescribePrecedence(GeneratePrecedence(new Random(seed)))}");
    }

    // The definers define "x:s": even packages as Always, odd ones as Unknown, so the winner of a merge shows in the availability.
    private static (ContentLock Lock, List<InstalledPackage> Installed) BuildPrecedence(PrecedenceScenario s, bool withLater)
    {
        var packages = new List<InstalledPackage>();
        for (var i = 0; i < s.Packages; i++)
        {
            // A package of the lock may declare an optional dependency on a package that is not installed when the lock is taken and not in the lock (it is installed later).
            var declared = s.Dependencies.Where(d => d.From == i).Select(d => new PackageDependencyRef(A(PackageId(d.Target)), 1, null, d.Optional)).ToList();
            if (s.LaterTargets.Contains(i))
            {
                declared.Add(new PackageDependencyRef(A(PackageId($"later{i}")), 1, null, true));
            }

            var package = Pkg($"p{i}", 1, Hex(i)) with
            {
                Dependencies = declared,
                Entities = s.Definers.Contains(i) ? [Def(EntityKind.Building, "x:s", i % 2 == 0 ? EntityValidity.Always : EntityValidity.Unknown)] : [],
            };
            packages.Add(package);
        }

        var edges = s.Dependencies.Where(d => d.Recorded).Select(d => new AppliedDependency(A(PackageId($"p{d.From}")), A(PackageId(d.Target)), 1, d.Optional));
        var contentLock = ContentLock.Create(packages.Select(p => new LockedPackage(p.Id, 1, p.Digest)), null, new LockedMystery(A("x:mystery/m"), packages[0].Id, 1), edges, null, null, null, 2, "2026f");
        var installed = new List<InstalledPackage>(packages);
        if (withLater)
        {
            // packages installed after the lock was taken: the optional targets that locked packages declare, each defining the contested identity, and newer revisions of the locked packages
            foreach (var i in s.LaterTargets)
            {
                installed.Add(Pkg($"later{i}", 1, Hex(500 + i)) with { Entities = [Def(EntityKind.Building, "x:s", EntityValidity.Always)] });
            }

            installed.AddRange(packages.Select(p => p with { Revision = 2, Digest = Hex(600) }));
            installed.Reverse();
        }

        return (contentLock, installed);
    }
}
