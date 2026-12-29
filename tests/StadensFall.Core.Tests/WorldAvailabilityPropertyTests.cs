using CsCheck;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using Xunit;
using static StadensFall.Core.Tests.WorldTestSupport;

namespace StadensFall.Core.Tests;

/// <summary>
/// Property 6: Historical availability depends on world date and the content lock only (contracts section 14, task 2.13).
/// **Validates: Requirements R11.3, R11.4, R19.2, R19.3, R19.4, R19.7, R22.2**
/// Every property takes one integer seed, builds the scenario from it with <see cref="Random"/> and prints the seed and the scenario on a
/// failure (CsCheck also prints its own seed). The oracles are independent of the production code: the life status is decided by
/// enumerating possible worlds, and the availability formulas are written out again here.
/// </summary>
public class WorldAvailabilityPropertyTests
{
    private const int Iterations = 200;

    // ==== life status ====================================================================================================

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R11.3, R19.2**
    /// The life status equals the answer of the possible-worlds oracle for generated records with alive assertions, known-deceased
    /// assertions without a date, ranges that straddle the date, unknown birth, and the four death forms. A record is inconsistent exactly
    /// when no possible world satisfies it.
    /// </summary>
    [Fact]
    public void Property_6_life_status_equals_the_possible_worlds_oracle_and_inconsistency_equals_no_world()
    {
        Gen.Int.Sample(
            seed =>
            {
                var life = RandomLife(new Random(seed));
                var consistent = LifeOracle.Worlds(life).Count > 0;
                if (consistent != (life.Inconsistencies().Count == 0))
                {
                    return false;
                }

                if (!consistent)
                {
                    return true;
                }

                for (var d = -3; d <= 23; d++)
                {
                    var expected = LifeOracle.Status(life, d);
                    var actual = life.StatusAt(T(d));
                    var reasonOk = actual.Status switch
                    {
                        LifeStatus.Alive => actual.Reason == AvailabilityReason.None,
                        LifeStatus.Dead => actual.Reason == AvailabilityReason.Deceased,
                        LifeStatus.NotYetBorn => actual.Reason == AvailabilityReason.NotYetBorn,
                        _ => actual.Reason is AvailabilityReason.BirthRangeStraddlesDate or AvailabilityReason.DeathRangeStraddlesDate
                            or AvailabilityReason.DeathDateUnknown or AvailabilityReason.LifeStatusUnknown or AvailabilityReason.BirthDateUnknown,
                    };
                    if (actual.Status != expected || !reasonOk)
                    {
                        return false;
                    }
                }

                return true;
            },
            iter: 500,
            print: seed => $"seed {seed}: {Describe(RandomLife(new Random(seed)))}");
    }

    // ==== entity availability, lock and release date ======================================================================

    private sealed record Ent(EntityId Id, int Form, long? From, long? To, PersonLife? Life, string Package);

    private sealed class Scenario
    {
        public List<InstalledPackage> Installed { get; } = [];

        public List<LockedPackage> Lock { get; } = [];

        public List<Ent> Locked { get; } = [];

        public HashSet<EntityId> OutsideOnly { get; } = [];
    }

    private static EntityValidity ValidityOf(int form, long? from, long? to) => form switch
    {
        0 => EntityValidity.Always,
        1 => EntityValidity.Unknown,
        _ => EntityValidity.During(from is { } f && to is { } t ? Between(f, t) : from is { } f2 ? TimeInterval.StartingAt(T(f2)) : TimeInterval.EndingBefore(T(to!.Value))),
    };

    private static Scenario Generate(Random r)
    {
        var s = new Scenario();
        var originals = new List<(InstalledPackage Package, List<Ent> Entities, List<string> Dependencies)>();
        var count = r.Next(1, 5);
        for (var i = 0; i < count; i++)
        {
            var id = $"p{i}";
            var dependencies = Enumerable.Range(0, i).Where(_ => r.Next(3) == 0).Select(k => PackageId($"p{k}")).ToList();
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

                var entity = new Ent(E(kind, $"{id}:e{entities.Count}"), form, from, to, life, id);
                entities.Add(entity);
                if (life is not null)
                {
                    lives.Add(new PersonLifeRecord(entity.Id, life));
                }
            }

            var package = Pkg(id, 1, $"d{i}", dependencies.ToArray()) with
            {
                Entities = entities.Select(e => new EntityDefinition(e.Id, ValidityOf(e.Form, e.From, e.To))).ToList(),
                Lives = lives,
            };
            originals.Add((package, entities, dependencies));
        }

        var chosen = originals.Where(_ => r.Next(2) == 0).Select(o => o.Package.Id.Value).ToHashSet();
        if (chosen.Count == 0)
        {
            chosen.Add(PackageId("p0"));
        }

        // The lock is closed over dependencies.
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var o in originals.Where(o => chosen.Contains(o.Package.Id.Value)))
            {
                foreach (var dependency in o.Dependencies)
                {
                    changed |= chosen.Add(dependency);
                }
            }
        }

        foreach (var o in originals)
        {
            s.Installed.Add(o.Package with { ReleasedAt = T(r.Next(-1000, 1000)) });
            if (chosen.Contains(o.Package.Id.Value))
            {
                s.Lock.Add(Lock(o.Package.Id.Value, 1, o.Package.Digest));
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

        AddOutsideContent(r, s);
        return s;
    }

    /// <summary>Content installed after the Case started: other revisions of locked packages (reusing their ids with other validity), new packages, any release date.</summary>
    private static void AddOutsideContent(Random r, Scenario s)
    {
        foreach (var locked in s.Lock.Where(_ => r.Next(2) == 0))
        {
            var original = s.Installed.First(p => p.Id == locked.Id && p.Revision == 1);
            s.Installed.Add(original with
            {
                Revision = 2 + r.Next(3),
                Digest = "other",
                ReleasedAt = T(r.Next(-100_000, 100_000)),
                Entities = original.Entities.Select(e => e with { Validity = EntityValidity.Always }).ToList(),
                Lives = [],
            });
        }

        for (var k = r.Next(0, 3); k > 0; k--)
        {
            var id = $"q{k}";
            var entity = Def(EntityKind.Building, $"{id}:e0", EntityValidity.Always);
            s.Installed.Add(Pkg(id, 1, "q", s.Lock.Select(l => l.Id.Value).Take(1).ToArray()) with { Entities = [entity], ReleasedAt = T(r.Next(-100_000, 100_000)) });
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
        $"lock [{string.Join(", ", s.Lock.Select(l => $"{l.Id}@{l.Revision}"))}] installed [{string.Join(", ", s.Installed.Select(p => $"{p.Id}@{p.Revision}"))}] entities "
        + string.Join("; ", s.Locked.Select(e => $"{e.Id} form {e.Form} [{e.From},{e.To}) {(e.Life is { } l ? Describe(l) : "no life")}"));

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R11.3, R11.4, R19.2, R22.2**
    /// The available, unavailable and undetermined entities at each date equal the oracle, for entities with validity intervals (open
    /// start, open end, both, Always, explicitly unknown), persons with life records (or none) and a lock that is a dependency-closed
    /// subset of the installed packages. Other revisions, unlocked packages and new packages never enter the answer.
    /// </summary>
    [Fact]
    public void Property_6_availability_equals_the_oracle_for_the_locked_content()
    {
        Gen.Int.Sample(
            seed =>
            {
                var s = Generate(new Random(seed));
                var result = WorldView.Build(s.Lock, s.Installed);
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

                    if (!view.AvailableAt(T(d)).Order(Comparer<EntityId>.Create((a, b) => string.CompareOrdinal(a.ToString(), b.ToString()))).SequenceEqual(
                            expectedAvailable.OrderBy(i => i.ToString(), StringComparer.Ordinal))
                        || view.AvailableAt(T(d)).Count + view.UnavailableAt(T(d)).Count + view.UndeterminedAt(T(d)).Count != s.Locked.Count)
                    {
                        return false;
                    }
                }

                // Identities that exist only outside the lock are unavailable for that reason, and unknown ones are not defined at all.
                return s.OutsideOnly.Where(id => s.Locked.All(l => l.Id != id)).All(id => view.AvailabilityAt(id, T(0)) is { State: AvailabilityState.Unavailable, Reason: AvailabilityReason.OutsideLock })
                    && view.AvailabilityAt(E(EntityKind.Building, "nobody:nothing"), T(0)) is null;
            },
            iter: Iterations,
            print: seed => $"seed {seed}: {DescribeScenario(Generate(new Random(seed)))}");
    }

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R11.4, R19.3, R22.2**
    /// Installing further content after the Case started, changing the release date of every package and changing the order of installed
    /// packages leave every answer unchanged.
    /// </summary>
    [Fact]
    public void Property_6_content_installed_later_and_release_dates_do_not_change_any_answer()
    {
        Gen.Int.Sample(
            seed =>
            {
                var s = Generate(new Random(seed));
                var first = WorldView.Build(s.Lock, s.Installed);
                var r = new Random(seed ^ 0x5EED);
                var later = s.Installed.Select(p => p with { ReleasedAt = T(r.Next(int.MinValue, int.MaxValue)) }).ToList();
                var extra = new Scenario();
                extra.Lock.AddRange(s.Lock);
                extra.Installed.AddRange(later);
                AddOutsideContent(r, extra);
                var second = WorldView.Build(s.Lock, extra.Installed);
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

    // ==== dated relationships ===============================================================================================

    private sealed record Rel(string Id, RelationshipKind Kind, string Holder, string Target, long? From, long? To, long? End);

    private static readonly string[] Holders = ["base:per0", "base:per1", "base:per2", "base:hh0", "base:biz0"];

    // base:per2 is born long before the scenarios and dies at this instant, so a residency of per2 never lists a resident from then on.
    private const long Per2Death = 8;

    private static readonly string[] Buildings = ["base:b0", "base:b1"];

    private static EntityKind HolderKind(string holder) =>
        holder.Contains("per") ? EntityKind.Person : holder.Contains("hh") ? EntityKind.Household : EntityKind.Business;

    private static InstalledPackage BasePackage() =>
        Pkg("base", 1, "b") with
        {
            Entities =
            [
                Def(EntityKind.Building, "base:b0", EntityValidity.Always),
                Def(EntityKind.Building, "base:b1", EntityValidity.Always),
                Def(EntityKind.Person, "base:per0", EntityValidity.Always),
                Def(EntityKind.Person, "base:per1", EntityValidity.Always),
                Def(EntityKind.Person, "base:per2", EntityValidity.Always),
                Def(EntityKind.Household, "base:hh0", EntityValidity.Always),
                Def(EntityKind.Business, "base:biz0", EntityValidity.Always),
            ],
            // An unknown birth with no death in the timeline: alive at every date (Owner clarification, contracts 14.3).
            Lives =
            [
                new(E(EntityKind.Person, "base:per0"), new PersonLife(BirthRecord.Unknown, DeathRecord.NoDeathInTimeline)),
                new(E(EntityKind.Person, "base:per1"), new PersonLife(BirthRecord.Unknown, DeathRecord.NoDeathInTimeline)),
                new(E(EntityKind.Person, "base:per2"), new PersonLife(BirthRecord.At(T(-100)), DeathRecord.At(T(Per2Death)))),
            ],
        };

    private static DatedRelationship ToRecord(Rel r) =>
        new(A(r.Id), r.Kind, E(HolderKind(r.Holder), r.Holder), E(EntityKind.Building, r.Target),
            r.From is { } f && r.To is { } t ? Between(f, t) : r.From is { } f2 ? TimeInterval.StartingAt(T(f2)) : TimeInterval.EndingBefore(T(r.To!.Value)),
            ValueSource.Authored);

    // Independent overlap oracle: two relationships overlap when some world date is valid for both (checked date by date).
    private static bool Overlap(Rel a, Rel b, bool withEnd = true)
    {
        for (var d = -20L; d <= 60; d++)
        {
            if (Valid(a, d, withEnd) && Valid(b, d, withEnd))
            {
                return true;
            }
        }

        return false;
    }

    private static List<Rel> RandomRelationships(Random r, string prefix, int max, IReadOnlyList<Rel>? existing = null)
    {
        var list = new List<Rel>();
        for (var i = r.Next(1, max + 1); i > 0; i--)
        {
            var a = r.Next(-2, 18);
            long? from = a, to = a + r.Next(1, 10);
            switch (r.Next(4))
            {
                case 0: to = null; break;
                case 1: from = null; break;
            }

            // A termination is valid only strictly after the start and strictly before a stated end.
            long? end = null;
            if (r.Next(2) == 0)
            {
                var low = (from ?? -6) + 1;
                var high = to is { } t ? t - 1 : low + 8;
                if (low <= high)
                {
                    end = r.Next((int)low, (int)high + 1);
                }
            }

            // A residency party is a person (contracts 14.4). Two records of one kind, party and place never overlap (SFC-WORLD-003), so a
            // candidate that overlaps an earlier one of the same key, with or without the terminations, is not generated here (the property compares both). The overlap rule has its own property.
            var kind = (RelationshipKind)r.Next(3);
            var holder = kind == RelationshipKind.Residency ? Holders[r.Next(3)] : Holders[r.Next(Holders.Length)];
            var candidate = new Rel($"{prefix}:r{list.Count}", kind, holder, Buildings[r.Next(Buildings.Length)], from, to, end);
            if (!list.Concat(existing ?? []).Any(x => x.Kind == candidate.Kind && x.Holder == candidate.Holder && x.Target == candidate.Target && (Overlap(x, candidate) || Overlap(x, candidate, withEnd: false))))
            {
                list.Add(candidate);
            }
        }

        return list;
    }

    private static bool Valid(Rel r, long d, bool withEnd) =>
        (r.From is not { } f || f <= d) && (r.To is not { } t || d < t) && (!withEnd || r.End is not { } e || d < e);

    private static WorldViewResult BuildRelationships(List<Rel> rels, bool terminate, IEnumerable<Rel>? further = null)
    {
        var ext = Pkg("ext", 1, "e", "base") with
        {
            Relationships = rels.Select(ToRecord).ToList(),
            Terminations = terminate ? rels.Where(r => r.End is not null).Select(r => new RelationshipTermination(A(r.Id), T(r.End!.Value))).ToList() : [],
        };
        var packages = new List<InstalledPackage> { BasePackage(), ext };
        var lockEntries = new List<LockedPackage> { Lock("base", 1, "b"), Lock("ext", 1, "e") };
        if (further is not null)
        {
            packages.Add(Pkg("more", 1, "m", "base") with { Relationships = further.Select(ToRecord).ToList() });
            lockEntries.Add(Lock("more", 1, "m"));
        }

        return WorldView.Build(lockEntries, packages);
    }

    private static string DescribeRels(IEnumerable<Rel> rels) =>
        string.Join("; ", rels.Select(r => $"{r.Id} {r.Kind} {r.Holder}->{r.Target} [{r.From},{r.To}) end {r.End}"));

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R11.2, R19.2, R19.7**
    /// Ownership, tenancy and residency are independent dated records. A termination ends a relationship from its effective end and leaves
    /// every earlier answer and the original record unchanged. Adding another owner, tenant or resident ends nobody else's relationship.
    /// </summary>
    [Fact]
    public void Property_6_a_termination_keeps_the_earlier_history_and_a_new_party_never_ends_another_relationship()
    {
        Gen.Int.Sample(
            seed =>
            {
                var r = new Random(seed);
                var rels = RandomRelationships(r, "ext", 6);
                var further = RandomRelationships(r, "more", 3, rels);
                var plain = BuildRelationships(rels, terminate: false);
                var ended = BuildRelationships(rels, terminate: true);
                var extended = BuildRelationships(rels, terminate: true, further);
                if (!plain.IsSuccess || !ended.IsSuccess || !extended.IsSuccess)
                {
                    return false;
                }

                // The original records are kept exactly as authored.
                foreach (var rel in rels)
                {
                    var effective = ended.View!.Relationships.Single(e => e.Original.Id.Value == rel.Id);
                    if (effective.Original != ToRecord(rel) || (rel.End is null) != (effective.Termination is null))
                    {
                        return false;
                    }
                }

                for (var d = -8L; d <= 22; d++)
                {
                    foreach (var kind in Enum.GetValues<RelationshipKind>())
                    {
                        var expectedEnded = rels.Where(x => x.Kind == kind && Valid(x, d, true)).Select(x => x.Id).Order(StringComparer.Ordinal).ToList();
                        var expectedPlain = rels.Where(x => x.Kind == kind && Valid(x, d, false)).Select(x => x.Id).Order(StringComparer.Ordinal).ToList();
                        var ids = (WorldView v) => v.RelationshipsAt(kind, T(d)).Select(e => e.Original.Id.Value).ToList();
                        if (!ids(ended.View!).SequenceEqual(expectedEnded) || !ids(plain.View!).SequenceEqual(expectedPlain))
                        {
                            return false;
                        }

                        // Queries before the end are unchanged by the termination.
                        var beforeEnds = rels.Where(x => x.Kind == kind && (x.End is not { } e || d < e)).Select(x => x.Id).ToHashSet();
                        if (!ids(ended.View!).Where(beforeEnds.Contains).SequenceEqual(ids(plain.View!).Where(beforeEnds.Contains)))
                        {
                            return false;
                        }

                        // A new party is added only: every earlier answer stays, plus the new records that are valid.
                        var withMore = ids(extended.View!).Where(i => i.StartsWith("ext:", StringComparison.Ordinal)).ToList();
                        var newValid = further.Where(x => x.Kind == kind && Valid(x, d, false)).Select(x => x.Id).Order(StringComparer.Ordinal).ToList();
                        if (!withMore.SequenceEqual(expectedEnded) || !ids(extended.View!).Where(i => i.StartsWith("more:", StringComparison.Ordinal)).SequenceEqual(newValid))
                        {
                            return false;
                        }
                    }

                    // Residents: only available persons with a valid residency in the building.
                    foreach (var building in Buildings)
                    {
                        var expectedResidents = rels
                            .Where(x => x.Kind == RelationshipKind.Residency && x.Target == building && x.Holder.Contains("per") && Valid(x, d, true) && (x.Holder != "base:per2" || d < Per2Death))
                            .Select(x => x.Holder).Distinct().Order(StringComparer.Ordinal).ToList();
                        var actual = ended.View!.ResidentsOf(E(EntityKind.Building, building), T(d)).Select(i => i.Identity.Text).Order(StringComparer.Ordinal).ToList();
                        if (!actual.SequenceEqual(expectedResidents))
                        {
                            return false;
                        }
                    }
                }

                return true;
            },
            iter: Iterations,
            print: seed =>
            {
                var r = new Random(seed);
                var shown = RandomRelationships(r, "ext", 6);
                return $"seed {seed}: {DescribeRels(shown)} | more {DescribeRels(RandomRelationships(r, "more", 3, shown))}";
            });
    }

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R19.7**
    /// An invalid termination is a diagnostic and gives no view: an end not after the start (SFC-WORLD-008), an end that does not shorten
    /// a stated end (SFC-WORLD-009), a second termination (SFC-WORLD-010), a relationship that does not exist (SFC-REF-001), a reused relationship
    /// identifier (SFC-WORLD-011).
    /// </summary>
    [Fact]
    public void Property_6_an_invalid_termination_or_relationship_identifier_is_rejected_with_the_expected_code()
    {
        Gen.Int.Sample(
            seed =>
            {
                var r = new Random(seed);
                var start = r.Next(-2, 10);
                var stated = r.Next(2) == 0 ? (long?)start + r.Next(2, 9) : null;
                var original = new Rel("ext:r0", (RelationshipKind)r.Next(3), "base:per0", "base:b0", start, stated, null);
                var defect = r.Next(5);
                var terminations = new List<RelationshipTermination>();
                var relationships = new List<DatedRelationship> { ToRecord(original) };
                string expected;
                switch (defect)
                {
                    case 0:
                        terminations.Add(new(A("ext:r0"), T(start - r.Next(0, 4))));
                        expected = WorldDiagnosticCodes.InvalidRelationshipEnd;
                        break;
                    case 1:
                        terminations.Add(new(A("ext:r0"), T(start + 1)));
                        terminations.Add(new(A("ext:r0"), T(start + 2)));
                        expected = WorldDiagnosticCodes.MultipleTerminations;
                        if (stated is { } s0 && s0 <= start + 2)
                        {
                            return true; // the generated end would also be invalid: not a clean scenario
                        }

                        break;
                    case 2 when stated is { } st:
                        terminations.Add(new(A("ext:r0"), T(st + r.Next(0, 3))));
                        expected = WorldDiagnosticCodes.TerminationDoesNotShorten;
                        break;
                    case 3:
                        terminations.Add(new(A("ext:nothing"), T(start + 1)));
                        expected = WorldDiagnosticCodes.MissingReference;
                        break;
                    default:
                        relationships.Add(ToRecord(original with { Kind = (RelationshipKind)r.Next(3) }));
                        expected = WorldDiagnosticCodes.DuplicateRelationshipId;
                        break;
                }

                var ext = Pkg("ext", 1, "e", "base") with { Relationships = relationships, Terminations = terminations };
                var result = WorldView.Build([Lock("base", 1, "b"), Lock("ext", 1, "e")], [BasePackage(), ext]);
                return !result.IsSuccess && result.View is null && Codes(result).Split(',').Distinct().SequenceEqual([expected]);
            },
            iter: Iterations,
            print: seed => $"seed {seed}");
    }

    // ==== duplicates and merged definitions ===================================================================================

    private sealed class LaterWinsRule(EntityKind kind) : IEntityMergeRule
    {
        public bool TryMerge(EntityDefinition earlier, EntityDefinition later, out EntityDefinition merged)
        {
            merged = later;
            return earlier.Id.Kind == kind;
        }
    }

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R19.4, R18.2**
    /// Definitions of one identity that a typed merge rule merges (same kind, the later package depends on the earlier one) are accepted
    /// as one entity with the merged validity. Without a rule, without the dependency, with another kind, or from the same package they
    /// are an unresolved duplicate (SFC-REF-004) and a reference to the identity is ambiguous (SFC-REF-003). Nothing is accepted by luck of order.
    /// </summary>
    [Fact]
    public void Property_6_merged_definitions_are_one_entity_and_unresolved_duplicates_are_rejected()
    {
        Gen.Int.Sample(
            seed =>
            {
                var r = new Random(seed);
                var rule = r.Next(2) == 0;
                var dependent = r.Next(2) == 0;
                var otherKind = r.Next(4) == 0;
                var from = r.Next(0, 10);
                var merged = r.Next(2) == 0 ? EntityValidity.During(Between(from, from + 5)) : EntityValidity.Always;
                var baseDefinition = Def(EntityKind.Building, "x:shared", EntityValidity.Unknown);
                var laterDefinition = new EntityDefinition(E(otherKind ? EntityKind.Location : EntityKind.Building, "x:shared"), merged);
                var referrer = Pkg("c", 1, "c", "b") with
                {
                    Entities = [Def(EntityKind.Person, "c:per", EntityValidity.Always)],
                    Relationships = [new(A("c:r"), RelationshipKind.Residency, E(EntityKind.Person, "c:per"), E(EntityKind.Building, "x:shared"), TimeInterval.StartingAt(T(0)), ValueSource.Authored)],
                    Lives = [new(E(EntityKind.Person, "c:per"), new PersonLife(BirthRecord.Unknown, DeathRecord.NoDeathInTimeline))],
                };
                var packages = new List<InstalledPackage>
                {
                    Pkg("a", 1, "a") with { Entities = [baseDefinition] },
                    (dependent ? Pkg("b", 1, "b", "a") : Pkg("b", 1, "b")) with { Entities = [laterDefinition] },
                    referrer,
                };
                var result = WorldView.Build([Lock("a", 1, "a"), Lock("b", 1, "b"), Lock("c", 1, "c")], packages, rule ? new LaterWinsRule(EntityKind.Building) : null);
                var accepted = rule && dependent && !otherKind;
                if (accepted)
                {
                    var view = result.View;
                    return result.IsSuccess
                        && view!.Entities.Count(e => e.Identity.Text == "x:shared") == 1
                        && Enumerable.Range(-2, 20).All(d => view.AvailabilityAt(E(EntityKind.Building, "x:shared"), T(d))!.State == (merged.At(T(d)) == ValidityStatus.Valid ? AvailabilityState.Available : AvailabilityState.Unavailable));
                }

                return !result.IsSuccess && result.View is null
                    && result.Diagnostics.Any(d => d.Code == WorldDiagnosticCodes.DuplicateIdentity && d.Subject == "x:shared")
                    && result.Diagnostics.Any(d => d.Code == WorldDiagnosticCodes.AmbiguousReference)
                    && result.Diagnostics.All(d => d.Code is WorldDiagnosticCodes.DuplicateIdentity or WorldDiagnosticCodes.AmbiguousReference);
            },
            iter: Iterations,
            print: seed => $"seed {seed}");
    }

    // ==== interiors ===========================================================================================================

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R19.4**
    /// A binding from a later package that declares the dependency attaches to the existing building identity, never replaces it and
    /// never changes its availability. The reference failures stay distinct: undefined, outside the dependency closure and outside the lock
    /// are SFC-REF-001 with their own scope, the wrong kind is SFC-REF-002, a duplicated building is SFC-REF-003 with SFC-REF-004, and a
    /// binding whose validity leaves its building's validity is SFC-WORLD-005. An interior is premises only: a location is SFC-REF-002.
    /// </summary>
    [Fact]
    public void Property_6_interior_bindings_bind_to_the_existing_building_and_reference_errors_stay_distinct()
    {
        Gen.Int.Sample(
            seed =>
            {
                var r = new Random(seed);
                var buildingFrom = r.Next(-2, 8);
                var buildingTo = buildingFrom + r.Next(6, 14);
                var building = Def(EntityKind.Building, "base:b", EntityValidity.During(Between(buildingFrom, buildingTo)));
                var interiorId = EntityKind.Premises;
                var bindFrom = buildingFrom + r.Next(0, 4);
                var bindTo = bindFrom + r.Next(1, 8);
                var withinTo = Math.Min(bindTo, buildingTo);
                if (bindFrom >= withinTo)
                {
                    return true;
                }

                var scenario = r.Next(10);
                var validity = EntityValidity.During(Between(bindFrom, withinTo));
                var target = E(EntityKind.Building, "base:b");
                var interior = E(interiorId, "ext:inside");
                var extDependencies = scenario == 1 ? Array.Empty<string>() : new[] { "base" };
                var extLocked = true;
                var basePackage = Pkg("base", 1, "b") with { Entities = [building] };
                var installed = new List<InstalledPackage> { basePackage };
                var lockEntries = new List<LockedPackage> { Lock("base", 1, "b") };
                var expected = new List<string>();
                switch (scenario)
                {
                    case 1: expected.Add("SFC-REF-001/OutsideClosure"); break;
                    case 2:
                        target = E(EntityKind.Building, "loose:b");
                        installed.Add(Pkg("loose", 1, "l") with { Entities = [Def(EntityKind.Building, "loose:b", EntityValidity.Always)] });
                        expected.Add("SFC-REF-001/OutsideLock");
                        break;
                    case 3:
                        target = E(EntityKind.Building, "nowhere:b");
                        expected.Add("SFC-REF-001/Undefined");
                        break;
                    case 4:
                        target = E(EntityKind.Location, "base:b");
                        expected.Add("SFC-REF-002/None");
                        break;
                    case 5:
                        interior = E(EntityKind.Person, "ext:inside");
                        expected.Add("SFC-REF-002/None");
                        break;
                    case 6:
                        validity = r.Next(2) == 0 ? EntityValidity.Always : EntityValidity.During(Between(buildingFrom - 1 - r.Next(0, 3), bindTo));
                        expected.Add("SFC-WORLD-005/None");
                        break;
                    case 7:
                        installed.Add(Pkg("dup", 1, "u") with { Entities = [Def(EntityKind.Building, "base:b", EntityValidity.Always)] });
                        lockEntries.Add(Lock("dup", 1, "u"));
                        extDependencies = ["base", "dup"];
                        expected.Add("SFC-REF-004/None");
                        expected.Add("SFC-REF-003/None");
                        break;
                    case 8:
                        extLocked = false;
                        break;
                    case 9:
                        // A location is not an interior until task 9.2: the wrong kind.
                        interior = E(EntityKind.Location, "ext:inside");
                        expected.Add("SFC-REF-002/None");
                        break;
                }

                var ext = Pkg("ext", 1, "e", extDependencies) with
                {
                    Entities = [new EntityDefinition(interior, EntityValidity.Always)],
                    Interiors = [new InteriorBinding(target, interior, validity, ValueSource.Authored)],
                };
                installed.Add(ext);
                if (extLocked)
                {
                    lockEntries.Add(Lock("ext", 1, "e"));
                }

                var result = WorldView.Build(lockEntries, installed);
                var baseOnly = WorldView.Build([Lock("base", 1, "b")], [basePackage]);
                if (scenario is 0 or 8)
                {
                    if (!result.IsSuccess || !baseOnly.IsSuccess)
                    {
                        return false;
                    }

                    for (var d = -4L; d <= 24; d++)
                    {
                        // The building is the same entity with the same history with or without the later package.
                        if (result.View!.AvailabilityAt(target, T(d)) != baseOnly.View!.AvailabilityAt(target, T(d)))
                        {
                            return false;
                        }

                        var expectedInteriors = extLocked && d >= bindFrom && d < withinTo && d >= buildingFrom && d < buildingTo;
                        if (result.View.InteriorsOf(target, T(d)).Contains(interior) != expectedInteriors)
                        {
                            return false;
                        }
                    }

                    return result.View!.Entities.Count(e => e.Identity.Text == "base:b") == 1;
                }

                var actual = result.Diagnostics.Select(d => $"{d.Code}/{d.Scope}").Order(StringComparer.Ordinal).ToList();
                var wanted = expected.Select(x => x).Order(StringComparer.Ordinal).ToList();
                return !result.IsSuccess && result.View is null && actual.SequenceEqual(wanted);
            },
            iter: Iterations,
            print: seed => $"seed {seed}");
    }

    // ==== the lock ============================================================================================================

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R22.2**
    /// A locked revision that is missing (SFC-DEP-008), a locked digest that does not match (SFC-DEP-007), a lock that is not closed or lists
    /// a package twice (SFC-WORLD-012 and SFC-WORLD-013) gives diagnostics and no view, however many other revisions are installed. A good lock gives a view.
    /// </summary>
    [Fact]
    public void Property_6_a_missing_or_mismatched_lock_gives_diagnostics_and_never_a_partial_view()
    {
        Gen.Int.Sample(
            seed =>
            {
                var r = new Random(seed);
                var p0 = Pkg("p0", 1, "d0") with { Entities = [Def(EntityKind.Building, "p0:b", EntityValidity.Always)] };
                var p1 = Pkg("p1", 1, "d1", "p0") with { Entities = [Def(EntityKind.Building, "p1:b", EntityValidity.Always)] };
                var installed = new List<InstalledPackage> { p0, p1 };
                // Other revisions of the packages are installed and never substituted.
                installed.Add(p0 with { Revision = 2, Digest = "d0" });
                installed.Add(p1 with { Revision = 9, Digest = "d1" });
                var lockEntries = new List<LockedPackage> { Lock("p0", 1, "d0"), Lock("p1", 1, "d1") };
                var expected = new List<string>();
                switch (r.Next(7))
                {
                    case 1:
                        var slot = r.Next(2);
                        lockEntries[slot] = Lock($"p{slot}", 3, $"d{slot}");
                        expected.Add(WorldDiagnosticCodes.LockedRevisionUnavailable);
                        break;
                    case 2:
                        lockEntries[1] = Lock("p1", 1, "changed");
                        expected.Add(WorldDiagnosticCodes.DigestConflict);
                        break;
                    case 3:
                        lockEntries.RemoveAt(0);
                        expected.Add(WorldDiagnosticCodes.LockNotClosed);
                        break;
                    case 4:
                        lockEntries.Add(Lock("p0", 1, "d0"));
                        expected.Add(WorldDiagnosticCodes.LockListsPackageTwice);
                        break;
                    case 5:
                        lockEntries.Clear();
                        break;
                }

                var result = WorldView.Build(lockEntries, installed);
                if (expected.Count == 0)
                {
                    return result.IsSuccess && result.Diagnostics.Count == 0;
                }

                return !result.IsSuccess && result.View is null && result.Diagnostics.Select(d => d.Code).Distinct().Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal));
            },
            iter: Iterations,
            print: seed => $"seed {seed}");
    }

    // ==== overlap, residency after death, presence, missing validity ===========================================================

    private static Rel RandomRel(Random r, string id, RelationshipKind kind, string holder, string target)
    {
        var from = r.Next(-2, 12);
        long? start = from, to = from + r.Next(1, 9);
        switch (r.Next(4))
        {
            case 0: to = null; break;
            case 1: start = null; break;
        }

        long? end = null;
        if (r.Next(2) == 0)
        {
            var low = (start ?? -6) + 1;
            var high = to is { } t ? t - 1 : low + 8;
            if (low <= high)
            {
                end = r.Next((int)low, (int)high + 1);
            }
        }

        return new Rel(id, kind, holder, target, start, to, end);
    }

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R11.2, R19.7**
    /// Two relationships of one kind, party and place are rejected with SFC-WORLD-003 exactly when their effective validity (a termination
    /// included) overlaps, found by comparing every world date. A termination that ends the first before the second starts removes the overlap,
    /// and half-open neighbours do not overlap. Another party, another place or another kind with the same dates always coexists.
    /// </summary>
    [Fact]
    public void Property_6_two_relationships_of_one_kind_party_and_place_overlap_only_on_their_effective_validity()
    {
        Gen.Int.Sample(
            seed =>
            {
                var r = new Random(seed);
                var kind = (RelationshipKind)r.Next(3);
                var a = RandomRel(r, "ext:a", kind, "base:per0", "base:b0");
                var b = RandomRel(r, "ext:b", kind, "base:per0", "base:b0");
                var overlap = Overlap(a, b);
                var result = BuildRelationships([a, b], terminate: true);
                var rejected = !result.IsSuccess && result.View is null && Codes(result) == WorldDiagnosticCodes.OverlappingRelationship;
                if (overlap ? !rejected : !result.IsSuccess)
                {
                    return false;
                }

                // Coexistence: the same dates for another party, another place or another kind never overlap by rule.
                var variant = r.Next(3) switch
                {
                    0 => b with { Holder = "base:per1" },
                    1 => b with { Target = "base:b1" },
                    _ => b with { Kind = (RelationshipKind)(((int)kind + 1) % 3) },
                };
                return BuildRelationships([a, variant], terminate: true).IsSuccess;
            },
            iter: Iterations,
            print: seed =>
            {
                var r = new Random(seed);
                var kind = (RelationshipKind)r.Next(3);
                return $"seed {seed}: {DescribeRels([RandomRel(r, "ext:a", kind, "base:per0", "base:b0"), RandomRel(r, "ext:b", kind, "base:per0", "base:b0")])}";
            });
    }

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R11.3, R19.7**
    /// A residency that extends past the definite death of its resident is a warning (SFC-WORLD-007): the view is still built, the record is
    /// kept as authored, and the person is never a living resident at or after the death. Ownership and tenancy of a dead person, and a
    /// residency that ends at or before the death, give no warning.
    /// </summary>
    [Fact]
    public void Property_6_a_residency_past_a_death_is_a_warning_that_does_not_block_the_view()
    {
        Gen.Int.Sample(
            seed =>
            {
                var r = new Random(seed);
                var kind = (RelationshipKind)r.Next(3);
                var rel = RandomRel(r, "ext:r", kind, "base:per2", "base:b0");
                var result = BuildRelationships([rel], terminate: true);
                if (!result.IsSuccess || result.Errors.Count != 0)
                {
                    return false;
                }

                var extendsPastDeath = Enumerable.Range((int)Per2Death, 60).Any(d => Valid(rel, d, true));
                var expectWarning = kind == RelationshipKind.Residency && extendsPastDeath;
                if (!result.Warnings.Select(w => w.Code).SequenceEqual(expectWarning ? [WorldDiagnosticCodes.ResidencyAfterDeath] : []))
                {
                    return false;
                }

                var original = result.View!.Relationships.Single().Original;
                var building = E(EntityKind.Building, "base:b0");
                for (var d = -4L; d <= 30; d++)
                {
                    var resident = result.View.ResidentsOf(building, T(d)).Any(p => p.Identity.Text == "base:per2");
                    var expectedResident = kind == RelationshipKind.Residency && Valid(rel, d, true) && d < Per2Death;
                    if (resident != expectedResident)
                    {
                        return false;
                    }
                }

                return original.Id.Value == "ext:r";
            },
            iter: Iterations,
            print: seed => $"seed {seed}: {DescribeRels([RandomRel(new Random(seed), "ext:r", (RelationshipKind)new Random(seed).Next(3), "base:per2", "base:b0")])}");
    }

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R11.3**
    /// One life record per person builds. Each further life record of the same person is one <c>SFC-WORLD-014</c> and nothing else (never
    /// <c>SFC-REF-004</c>, which is for a reused definition identifier), and no view is returned.
    /// </summary>
    [Fact]
    public void Property_6_a_person_has_at_most_one_life_record()
    {
        Gen.Int.Sample(
            seed =>
            {
                var r = new Random(seed);
                var count = r.Next(0, 5);
                var person = E(EntityKind.Person, "a:p");
                var package = Pkg("a", 1, "x") with
                {
                    Entities = [new EntityDefinition(person, EntityValidity.Always)],
                    Lives = Enumerable.Range(0, count).Select(_ => new PersonLifeRecord(person, new PersonLife(BirthRecord.Unknown, DeathRecord.NoDeathInTimeline))).ToList(),
                };
                var result = WorldView.Build([Lock("a", 1, "x")], [package]);
                return count <= 1
                    ? result.IsSuccess
                    : !result.IsSuccess && result.View is null
                        && result.Diagnostics.Count == count - 1
                        && result.Diagnostics.All(d => d.Code == WorldDiagnosticCodes.DuplicateLifeRecord);
            },
            iter: Iterations,
            print: seed => $"seed {seed}");
    }

    private static InstalledPackage PresencePackage(PersonLife? life, HistoricalPresence? presence) =>
        Pkg("a", 1, "x") with
        {
            Entities = [new EntityDefinition(E(EntityKind.Person, "a:p"), EntityValidity.Always, presence)],
            Lives = life is null ? [] : [new(E(EntityKind.Person, "a:p"), life)],
        };

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R11.3**
    /// A person whose authored presence is Deceased needs a life record that establishes a death or a deceased status (SFC-WORLD-001), an exact
    /// death date is not required. The presence is read only for that check: whichever presence is authored, every status and availability
    /// answer is the same as without a presence.
    /// </summary>
    [Fact]
    public void Property_6_presence_is_checked_against_the_life_record_and_never_changes_an_answer()
    {
        Gen.Int.Sample(
            seed =>
            {
                var r = new Random(seed);
                var life = RandomLife(r);
                for (var tries = 0; tries < 20 && LifeOracle.Worlds(life).Count == 0; tries++)
                {
                    life = RandomLife(r);
                }

                if (LifeOracle.Worlds(life).Count == 0)
                {
                    return true;
                }

                PersonLife? record = r.Next(5) == 0 ? null : life;
                var baseline = WorldView.Build([Lock("a", 1, "x")], [PresencePackage(record, null)]);
                if (!baseline.IsSuccess)
                {
                    return false;
                }

                foreach (var presence in Enum.GetValues<HistoricalPresence>())
                {
                    var establishes = record is not null
                        && (record.Death.Form is DeathForm.At or DeathForm.DateUnknown || record.Assertions.Any(a => a is KnownDeceasedAssertion));
                    var result = WorldView.Build([Lock("a", 1, "x")], [PresencePackage(record, presence)]);
                    if (presence == HistoricalPresence.Deceased && !establishes)
                    {
                        if (result.IsSuccess || Codes(result) != WorldDiagnosticCodes.PresenceInconsistentWithLife)
                        {
                            return false;
                        }

                        continue;
                    }

                    if (!result.IsSuccess)
                    {
                        return false;
                    }

                    for (var d = -4L; d <= 24; d++)
                    {
                        if (!result.View!.AllAt(T(d)).SequenceEqual(baseline.View!.AllAt(T(d)))
                            || result.View.LifeAt(E(EntityKind.Person, "a:p"), T(d)) != baseline.View.LifeAt(E(EntityKind.Person, "a:p"), T(d)))
                        {
                            return false;
                        }
                    }
                }

                return true;
            },
            iter: Iterations,
            print: seed => $"seed {seed}: {Describe(RandomLife(new Random(seed)))}");
    }

    /// <summary>
    /// Feature: stadens-fall, Property 6: Historical availability depends on world date and the content lock only.
    /// **Validates: Requirements R19.2**
    /// An entity definition that arrives without a validity (the content-loading boundary) is SFC-WORLD-006, one finding per such definition and
    /// no view. Explicit Always, interval and unknown are not errors. A definition without validity in a package outside the lock is not part of
    /// the world and is not reported.
    /// </summary>
    [Fact]
    public void Property_6_a_definition_without_validity_is_reported_and_explicit_validities_are_not()
    {
        Gen.Int.Sample(
            seed =>
            {
                var r = new Random(seed);
                var count = r.Next(1, 6);
                var definitions = new List<EntityDefinition>();
                var missing = new List<string>();
                for (var i = 0; i < count; i++)
                {
                    var id = E(EntityKind.Building, $"a:e{i}");
                    switch (r.Next(4))
                    {
                        case 0:
                            definitions.Add(new EntityDefinition(id, null));
                            missing.Add($"a:e{i}");
                            break;
                        case 1: definitions.Add(new EntityDefinition(id, EntityValidity.Always)); break;
                        case 2: definitions.Add(new EntityDefinition(id, EntityValidity.Unknown)); break;
                        default: definitions.Add(new EntityDefinition(id, EntityValidity.During(Between(r.Next(0, 5), r.Next(5, 10))))); break;
                    }
                }

                var outside = Pkg("z", 1, "z") with { Entities = [new EntityDefinition(E(EntityKind.Building, "z:e"), null)] };
                var result = WorldView.Build([Lock("a", 1, "x")], [Pkg("a", 1, "x") with { Entities = definitions }, outside]);
                if (missing.Count == 0)
                {
                    return result.IsSuccess && result.Diagnostics.Count == 0;
                }

                return !result.IsSuccess && result.View is null
                    && result.Diagnostics.All(d => d.Code == WorldDiagnosticCodes.MissingValidity)
                    && result.Diagnostics.Select(d => d.Subject).Order(StringComparer.Ordinal).SequenceEqual(missing.Order(StringComparer.Ordinal));
            },
            iter: Iterations,
            print: seed => $"seed {seed}");
    }
}