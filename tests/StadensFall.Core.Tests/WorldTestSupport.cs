using StadensFall.Core.Identity;
using StadensFall.Core.Time;
using StadensFall.Core.World;

namespace StadensFall.Core.Tests;

/// <summary>Builders and independent oracles for the world availability tests (task 2.13, Property 6).</summary>
internal static class WorldTestSupport
{
    public static AuthoredId A(string text) => AuthoredId.Parse(text).Value!;

    public static EntityId E(EntityKind kind, string text) => EntityId.Authored(kind, A(text));

    public static WorldInstant T(long milliseconds) => new(milliseconds);

    public static TimeInterval Between(long from, long to) => TimeInterval.Between(T(from), T(to));

    public static TimeKnown Range(long earliest, long latest) => TimeKnown.Create(T(earliest), T(latest));

    public static InstalledPackage Pkg(string id, int revision, string digest, params string[] dependencies) =>
        new(A(PackageId(id)), revision, digest, dependencies.Select(d => PackageDependencyRef.Required(A(PackageId(d)))).ToList(), T(0));

    public static LockedPackage Lock(string id, int revision, string digest) => new(A(PackageId(id)), revision, digest);

    /// <summary>A short package name such as <c>base</c> becomes the authored identifier <c>pkg:base</c>. A full identifier is kept.</summary>
    public static string PackageId(string name) => name.Contains(':') ? name : "pkg:" + name;

    public static EntityDefinition Def(EntityKind kind, string id, EntityValidity validity) => new(E(kind, id), validity);

    public static string Codes(WorldViewResult result) =>
        string.Join(",", result.Diagnostics.Select(d => d.Code).Order(StringComparer.Ordinal));

    /// <summary>
    /// Independent oracle for the life status: enumerates the possible worlds (a birth instant and a death instant or never) over a small
    /// time domain that satisfy every statement of the record, and classifies each at the date. All worlds alive: Alive. All dead: Dead.
    /// All unborn: NotYetBorn. Otherwise Undetermined. The only special rule, taken from the Owner clarification, is that an unknown birth
    /// does not exclude a person for whom no death occurs in the timeline.
    /// </summary>
    internal static class LifeOracle
    {
        public const int Lo = -5;
        public const int Hi = 25;
        private const int Never = 100_000;

        public static List<(int Birth, int Death)> Worlds(PersonLife life)
        {
            var noDeath = life.Death.Form == DeathForm.NoDeathInTimeline;
            IEnumerable<int> births = life.Birth.Range is { } b
                ? Enumerable.Range((int)b.Earliest.Milliseconds, (int)(b.Latest.Milliseconds - b.Earliest.Milliseconds) + 1)
                : noDeath ? [Lo] : Enumerable.Range(Lo, Hi - Lo + 1);
            IEnumerable<int> deaths = life.Death.Form switch
            {
                DeathForm.NoDeathInTimeline => [Never],
                DeathForm.At => Enumerable.Range((int)life.Death.Range!.Value.Earliest.Milliseconds, (int)(life.Death.Range.Value.Latest.Milliseconds - life.Death.Range.Value.Earliest.Milliseconds) + 1),
                DeathForm.DateUnknown => Enumerable.Range(Lo, Hi - Lo + 1),
                _ => Enumerable.Range(Lo, Hi - Lo + 1).Append(Never),
            };
            var deathList = deaths.ToList();
            var worlds = new List<(int, int)>();
            foreach (var birth in births)
            {
                foreach (var death in deathList)
                {
                    if (birth > death)
                    {
                        continue;
                    }

                    var ok = true;
                    foreach (var assertion in life.Assertions)
                    {
                        ok &= assertion switch
                        {
                            KnownAliveAssertion a => birth <= a.During.Earliest.Milliseconds && death > a.During.Latest.Milliseconds,
                            KnownDeceasedAssertion d => death <= d.By.Milliseconds,
                            _ => true,
                        };
                    }

                    if (ok)
                    {
                        worlds.Add((birth, death));
                    }
                }
            }

            return worlds;
        }

        public static LifeStatus? Status(PersonLife life, long date)
        {
            var kinds = Worlds(life)
                .Select(w => w.Death <= date ? LifeStatus.Dead : w.Birth > date ? LifeStatus.NotYetBorn : LifeStatus.Alive)
                .Distinct()
                .ToList();
            return kinds.Count == 0 ? null : kinds.Count == 1 ? kinds[0] : LifeStatus.Undetermined;
        }
    }

    /// <summary>A random life record. Most are derived from a hidden true world (so they are consistent), the rest are arbitrary.</summary>
    public static PersonLife RandomLife(Random r)
    {
        BirthRecord birth;
        DeathRecord death;
        var assertions = new List<LifeAssertion>();
        if (r.Next(10) < 7)
        {
            var tb = r.Next(0, 21);
            var never = r.Next(4) == 0;
            var tv = never ? int.MaxValue : r.Next(tb, 25);
            birth = r.Next(4) == 0 ? BirthRecord.Unknown : BirthRecord.Between(Range(Math.Max(0, tb - r.Next(0, 4)), Math.Min(20, tb + r.Next(0, 4))));
            if (never)
            {
                death = r.Next(2) == 0 ? DeathRecord.NoDeathInTimeline : DeathRecord.StatusUnknown;
            }
            else if (tv > 20)
            {
                death = r.Next(2) == 0 ? DeathRecord.DateUnknown : DeathRecord.StatusUnknown;
            }
            else
            {
                death = r.Next(3) switch
                {
                    0 => DeathRecord.Between(Range(Math.Max(0, tv - r.Next(0, 4)), Math.Min(20, tv + r.Next(0, 4)))),
                    1 => DeathRecord.DateUnknown,
                    _ => DeathRecord.StatusUnknown,
                };
            }

            for (var i = r.Next(0, 4); i > 0; i--)
            {
                if (r.Next(3) == 0 && !never && tv <= 20)
                {
                    assertions.Add(LifeAssertion.KnownDeceasedBy(T(r.Next(tv, 21))));
                }
                else
                {
                    var x = r.Next(tb, 21);
                    var y = Math.Min(never ? 20 : tv - 1, 20);
                    if (x <= y)
                    {
                        assertions.Add(LifeAssertion.KnownAlive(Range(x, r.Next(x, y + 1))));
                    }
                }
            }
        }
        else
        {
            birth = r.Next(3) == 0 ? BirthRecord.Unknown : BirthRecord.Between(OrderedRange(r));
            death = r.Next(5) switch
            {
                0 => DeathRecord.NoDeathInTimeline,
                1 => DeathRecord.DateUnknown,
                2 => DeathRecord.StatusUnknown,
                _ => DeathRecord.Between(OrderedRange(r)),
            };
            for (var i = r.Next(0, 3); i > 0; i--)
            {
                assertions.Add(r.Next(2) == 0 ? LifeAssertion.KnownAlive(OrderedRange(r)) : LifeAssertion.KnownDeceasedBy(T(r.Next(0, 21))));
            }
        }

        return new PersonLife(birth, death, assertions);
    }

    private static TimeKnown OrderedRange(Random r)
    {
        var a = r.Next(0, 21);
        var b = r.Next(0, 21);
        return Range(Math.Min(a, b), Math.Max(a, b));
    }

    public static string Describe(PersonLife life) =>
        $"birth {(life.Birth.Range is { } b ? $"[{b.Earliest.Milliseconds},{b.Latest.Milliseconds}]" : "unknown")}, death {life.Death.Form}"
        + (life.Death.Range is { } d ? $"[{d.Earliest.Milliseconds},{d.Latest.Milliseconds}]" : string.Empty)
        + string.Concat(life.Assertions.Select(a => a switch
        {
            KnownAliveAssertion x => $", alive[{x.During.Earliest.Milliseconds},{x.During.Latest.Milliseconds}]",
            KnownDeceasedAssertion x => $", deceasedBy {x.By.Milliseconds}",
            _ => string.Empty,
        }));
}
