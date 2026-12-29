using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using StadensFall.Core.World;
using Xunit;
using static StadensFall.Core.Tests.WorldTestSupport;

namespace StadensFall.Core.Tests;

/// <summary>Examples for the world availability contract (contracts section 14, task 2.13). The properties are in <see cref="WorldAvailabilityPropertyTests"/>.</summary>
public class WorldAvailabilityTests
{
    private static LifeEvaluation Status(PersonLife life, long date) => life.StatusAt(T(date));

    [Fact]
    public void At_the_exact_instant_of_death_the_person_is_no_longer_living()
    {
        var life = new PersonLife(BirthRecord.At(T(0)), DeathRecord.At(T(100)));
        Assert.Equal(LifeStatus.Alive, Status(life, 99).Status);
        Assert.Equal(new LifeEvaluation(LifeStatus.Dead, AvailabilityReason.Deceased), Status(life, 100));
        Assert.Equal(LifeStatus.Dead, Status(life, 101).Status);
        Assert.Equal(LifeStatus.NotYetBorn, Status(life, -1).Status);
        Assert.Equal(LifeStatus.Alive, Status(life, 0).Status);
    }

    [Fact]
    public void Validity_is_half_open()
    {
        var validity = EntityValidity.During(Between(5, 10));
        Assert.Equal(ValidityStatus.NotYetValid, validity.At(T(4)));
        Assert.Equal(ValidityStatus.Valid, validity.At(T(5)));
        Assert.Equal(ValidityStatus.Valid, validity.At(T(9)));
        Assert.Equal(ValidityStatus.NoLongerValid, validity.At(T(10)));
        Assert.NotEqual(EntityValidity.Always, EntityValidity.Unknown);
        Assert.Equal(ValidityStatus.Unknown, EntityValidity.Unknown.At(T(0)));
    }

    [Fact]
    public void Unknown_birth_unknown_death_date_and_unknown_status_are_three_different_answers()
    {
        var unknownBirth = new PersonLife(BirthRecord.Unknown, DeathRecord.At(T(50)));
        var unknownDeathDate = new PersonLife(BirthRecord.At(T(0)), DeathRecord.DateUnknown);
        var unknownStatus = new PersonLife(BirthRecord.At(T(0)), DeathRecord.StatusUnknown);
        Assert.Equal(AvailabilityReason.BirthDateUnknown, Status(unknownBirth, 10).Reason);
        Assert.Equal(AvailabilityReason.DeathDateUnknown, Status(unknownDeathDate, 10).Reason);
        Assert.Equal(AvailabilityReason.LifeStatusUnknown, Status(unknownStatus, 10).Reason);
    }

    [Fact]
    public void An_unknown_birth_does_not_exclude_a_person_with_no_death_in_the_timeline_or_a_covering_alive_assertion()
    {
        Assert.Equal(LifeStatus.Alive, Status(new PersonLife(BirthRecord.Unknown, DeathRecord.NoDeathInTimeline), 5).Status);
        var assertedAlive = new PersonLife(BirthRecord.Unknown, DeathRecord.StatusUnknown, [LifeAssertion.KnownAlive(Range(3, 8))]);
        Assert.Equal(LifeStatus.Alive, Status(assertedAlive, 5).Status);
        Assert.Equal(LifeStatus.Undetermined, Status(assertedAlive, 20).Status);
    }

    [Fact]
    public void An_alive_assertion_decides_without_a_known_death_date_and_implies_the_earlier_dates_back_to_birth()
    {
        var life = new PersonLife(BirthRecord.At(T(0)), DeathRecord.DateUnknown, [LifeAssertion.KnownAlive(Range(10, 20))]);
        Assert.Equal(LifeStatus.Alive, Status(life, 15).Status);
        Assert.Equal(LifeStatus.Alive, Status(life, 12).Status);
        Assert.Equal(LifeStatus.Alive, Status(life, 3).Status);
        Assert.Equal(AvailabilityReason.DeathDateUnknown, Status(life, 21).Reason);
    }

    [Fact]
    public void A_known_deceased_instant_makes_the_person_dead_from_then_without_a_death_date()
    {
        var life = new PersonLife(BirthRecord.At(T(0)), DeathRecord.DateUnknown, [LifeAssertion.KnownDeceasedBy(T(30))]);
        Assert.Equal(LifeStatus.Undetermined, Status(life, 29).Status);
        Assert.Equal(LifeStatus.Dead, Status(life, 30).Status);
        Assert.Equal(LifeStatus.Dead, Status(life, 31).Status);
    }

    [Fact]
    public void A_birth_range_that_contains_the_date_is_undetermined_not_alive()
    {
        var life = new PersonLife(BirthRecord.Between(Range(10, 20)), DeathRecord.NoDeathInTimeline);
        Assert.Equal(LifeStatus.NotYetBorn, Status(life, 9).Status);
        Assert.Equal(new LifeEvaluation(LifeStatus.Undetermined, AvailabilityReason.BirthRangeStraddlesDate), Status(life, 15));
        Assert.Equal(LifeStatus.Alive, Status(life, 20).Status);
        var covered = new PersonLife(life.Birth, life.Death, [LifeAssertion.KnownAlive(Range(15, 15))]);
        Assert.Equal(LifeStatus.Alive, Status(covered, 15).Status);
    }

    [Fact]
    public void Contradicting_life_statements_are_inconsistent()
    {
        var aliveAfterDeath = new PersonLife(BirthRecord.At(T(0)), DeathRecord.At(T(10)), [LifeAssertion.KnownAlive(Range(10, 10))]);
        var deceasedBeforeAlive = new PersonLife(BirthRecord.At(T(0)), DeathRecord.DateUnknown, [LifeAssertion.KnownDeceasedBy(T(5)), LifeAssertion.KnownAlive(Range(5, 9))]);
        var deceasedWithoutDeath = new PersonLife(BirthRecord.At(T(0)), DeathRecord.NoDeathInTimeline, [LifeAssertion.KnownDeceasedBy(T(5))]);
        var diedBeforeBirth = new PersonLife(BirthRecord.At(T(10)), DeathRecord.At(T(5)));
        Assert.All([aliveAfterDeath, deceasedBeforeAlive, deceasedWithoutDeath, diedBeforeBirth], l => Assert.NotEmpty(l.Inconsistencies()));
        Assert.Empty(new PersonLife(BirthRecord.At(T(0)), DeathRecord.At(T(10)), [LifeAssertion.KnownAlive(Range(9, 9))]).Inconsistencies());

        var person = Def(EntityKind.Person, "a:p", EntityValidity.Always);
        var result = WorldView.Build([Lock("a", 1, "x")], [Pkg("a", 1, "x") with { Entities = [person], Lives = [new(person.Id, aliveAfterDeath)] }]);
        Assert.False(result.IsSuccess);
        Assert.Equal(WorldDiagnosticCodes.InconsistentLifeRecord, Codes(result));
    }

    [Fact]
    public void A_second_life_record_for_one_person_is_world_014_and_never_a_reused_identifier()
    {
        var person = Def(EntityKind.Person, "a:p", EntityValidity.Always);
        var life = new PersonLife(BirthRecord.Unknown, DeathRecord.NoDeathInTimeline);

        var one = WorldView.Build([Lock("a", 1, "x")], [Pkg("a", 1, "x") with { Entities = [person], Lives = [new(person.Id, life)] }]);
        Assert.True(one.IsSuccess);

        var two = WorldView.Build([Lock("a", 1, "x")], [Pkg("a", 1, "x") with { Entities = [person], Lives = [new(person.Id, life), new(person.Id, life)] }]);
        Assert.False(two.IsSuccess);
        Assert.Equal("SFC-WORLD-014", Codes(two));
        Assert.DoesNotContain(two.Diagnostics, d => d.Code == "SFC-REF-004");
    }

    [Fact]
    public void A_missing_life_record_is_undetermined_and_a_deceased_person_stays_identifiable()
    {
        var withoutRecord = Def(EntityKind.Person, "a:nolife", EntityValidity.Always);
        var dead = Def(EntityKind.Person, "a:dead", EntityValidity.Always);
        var package = Pkg("a", 1, "x") with
        {
            Entities = [withoutRecord, dead],
            Lives = [new(dead.Id, new PersonLife(BirthRecord.At(T(0)), DeathRecord.At(T(10))))],
        };
        var view = WorldView.Build([Lock("a", 1, "x")], [package]).View!;
        Assert.Equal(new EntityAvailability(withoutRecord.Id, AvailabilityState.Undetermined, AvailabilityReason.NoLifeRecord), view.AvailabilityAt(withoutRecord.Id, T(5)));
        Assert.Equal(new EntityAvailability(dead.Id, AvailabilityState.Unavailable, AvailabilityReason.Deceased), view.AvailabilityAt(dead.Id, T(10)));
        Assert.Contains(dead.Id, view.Entities);
        Assert.DoesNotContain(withoutRecord.Id, view.AvailableAt(T(5)));
        Assert.Contains(view.UndeterminedAt(T(5)), a => a.Entity == withoutRecord.Id && a.Reason == AvailabilityReason.NoLifeRecord);
        Assert.Contains(dead.Id, view.AvailableAt(T(5)));
        Assert.DoesNotContain(dead.Id, view.AvailableAt(T(10)));
    }

    [Fact]
    public void Unavailable_and_undetermined_entities_are_both_outside_the_available_set_with_their_reasons()
    {
        var future = Def(EntityKind.Building, "a:future", EntityValidity.During(TimeIntervalFrom(10)));
        var past = Def(EntityKind.Building, "a:past", EntityValidity.During(Core.Time.TimeInterval.EndingBefore(T(3))));
        var unknown = Def(EntityKind.Building, "a:unknown", EntityValidity.Unknown);
        var always = Def(EntityKind.Building, "a:always", EntityValidity.Always);
        var view = WorldView.Build([Lock("a", 1, "x")], [Pkg("a", 1, "x") with { Entities = [future, past, unknown, always] }]).View!;
        Assert.Equal([always.Id], view.AvailableAt(T(5)));
        Assert.Equal(AvailabilityReason.NotYetValid, view.AvailabilityAt(future.Id, T(5))!.Reason);
        Assert.Equal(AvailabilityReason.NoLongerValid, view.AvailabilityAt(past.Id, T(5))!.Reason);
        Assert.Equal(AvailabilityState.Undetermined, view.AvailabilityAt(unknown.Id, T(5))!.State);
        Assert.Equal(2, view.UnavailableAt(T(5)).Count);
        Assert.Single(view.UndeterminedAt(T(5)));
    }

    private static Core.Time.TimeInterval TimeIntervalFrom(long from) => Core.Time.TimeInterval.StartingAt(T(from));

    [Fact]
    public void A_termination_is_a_separate_record_and_the_original_is_not_edited()
    {
        var original = new DatedRelationship(A("ext:own"), RelationshipKind.Ownership, E(EntityKind.Person, "base:per0"), E(EntityKind.Building, "base:b0"), TimeIntervalFrom(0), ValueSource.Authored);
        var ext = Pkg("ext", 1, "e", "base") with { Relationships = [original], Terminations = [new(A("ext:own"), T(10))] };
        var view = WorldView.Build([Lock("base", 1, "b"), Lock("ext", 1, "e")], [BaseForRelationships(), ext]).View!;
        Assert.Single(view.RelationshipsAt(RelationshipKind.Ownership, T(9)));
        Assert.Empty(view.RelationshipsAt(RelationshipKind.Ownership, T(10)));
        Assert.Empty(view.RelationshipsAt(RelationshipKind.Tenancy, T(9)));
        Assert.Same(original, view.Relationships.Single().Original);
        Assert.Equal(TimeIntervalFrom(0), view.Relationships.Single().Original.Validity);
    }

    private static InstalledPackage BaseForRelationships() =>
        Pkg("base", 1, "b") with
        {
            Entities = [Def(EntityKind.Building, "base:b0", EntityValidity.Always), Def(EntityKind.Person, "base:per0", EntityValidity.Always), Def(EntityKind.Household, "base:hh0", EntityValidity.Always)],
            Lives = [new(E(EntityKind.Person, "base:per0"), new PersonLife(BirthRecord.Unknown, DeathRecord.NoDeathInTimeline))],
        };

    [Fact]
    public void Ownership_tenancy_and_residency_are_independent_and_shared_ownership_is_allowed()
    {
        var person = E(EntityKind.Person, "base:per0");
        var building = E(EntityKind.Building, "base:b0");
        DatedRelationship Make(string id, RelationshipKind kind) => new(A($"ext:{id}"), kind, person, building, TimeIntervalFrom(0), ValueSource.Authored);
        var ext = Pkg("ext", 1, "e", "base") with { Relationships = [Make("own1", RelationshipKind.Ownership), Make("own2", RelationshipKind.Ownership) with { Holder = E(EntityKind.Household, "base:hh0") }, Make("rent", RelationshipKind.Tenancy)] };
        var view = WorldView.Build([Lock("base", 1, "b"), Lock("ext", 1, "e")], [BaseForRelationships(), ext]).View!;
        Assert.Equal(2, view.RelationshipsAt(RelationshipKind.Ownership, T(1)).Count);
        Assert.Single(view.RelationshipsAt(RelationshipKind.Tenancy, T(1)));
        Assert.Empty(view.RelationshipsAt(RelationshipKind.Residency, T(1)));
        Assert.Empty(view.ResidentsOf(building, T(1)));
    }

    [Fact]
    public void Types_that_carry_world_state_are_marked_not_for_player_projection()
    {
        var types = typeof(WorldView).Assembly.GetTypes()
            .Where(t => t.Namespace == "StadensFall.Core.World" && t.IsPublic && !t.IsEnum && !t.IsInterface && !(t.IsAbstract && t.IsSealed))
            .ToList();
        Assert.NotEmpty(types);
        Assert.All(types, t => Assert.True(Attribute.IsDefined(t, typeof(NotForPlayerProjectionAttribute), inherit: true), t.Name));
    }

    [Fact]
    public void An_empty_lock_gives_an_empty_view_and_a_missing_locked_package_gives_none()
    {
        Assert.Empty(WorldView.Build([], [Pkg("a", 1, "x")]).View!.Entities);
        var result = WorldView.Build([Lock("a", 2, "x")], [Pkg("a", 1, "x")]);
        Assert.Null(result.View);
        Assert.Equal(WorldDiagnosticCodes.LockedRevisionUnavailable, Codes(result));
    }

    // ==== one positive and one negative example for every SFC-WORLD code =====================================================

    private static WorldViewResult BuildPerson(PersonLife? life, HistoricalPresence? presence) =>
        WorldView.Build(
            [Lock("a", 1, "x")],
            [Pkg("a", 1, "x") with
            {
                Entities = [new EntityDefinition(E(EntityKind.Person, "a:p"), EntityValidity.Always, presence)],
                Lives = life is null ? [] : [new(E(EntityKind.Person, "a:p"), life)],
            }]);

    [Fact]
    public void World_001_a_deceased_presence_needs_a_life_record_that_establishes_a_death_but_no_exact_date()
    {
        var birth = BirthRecord.At(T(0));
        PersonLife[] establishing =
        [
            new(birth, DeathRecord.DateUnknown),
            new(birth, DeathRecord.At(T(5))),
            new(birth, DeathRecord.Between(Range(4, 9))),
            new(birth, DeathRecord.StatusUnknown, [LifeAssertion.KnownDeceasedBy(T(7))]),
        ];
        Assert.All(establishing, life => Assert.True(BuildPerson(life, HistoricalPresence.Deceased).IsSuccess));

        PersonLife?[] notEstablishing =
        [
            new PersonLife(birth, DeathRecord.NoDeathInTimeline),
            new PersonLife(birth, DeathRecord.StatusUnknown),
            null,
        ];
        Assert.All(notEstablishing, life =>
        {
            var result = BuildPerson(life, HistoricalPresence.Deceased);
            Assert.Null(result.View);
            Assert.Equal(WorldDiagnosticCodes.PresenceInconsistentWithLife, Codes(result));
            Assert.Equal("SFC-WORLD-001", result.Diagnostics.Single().Code);
        });

        // The presence is only checked, never used: a living person who is presented as deceased is not made dead by the presence.
        Assert.True(BuildPerson(new PersonLife(birth, DeathRecord.NoDeathInTimeline), HistoricalPresence.PermanentResident).IsSuccess);
        var life = BuildPerson(new PersonLife(birth, DeathRecord.DateUnknown), HistoricalPresence.PermanentResident).View!;
        Assert.Equal(LifeStatus.Undetermined, life.LifeAt(E(EntityKind.Person, "a:p"), T(5))!.Status);
    }

    private static InstalledPackage Relationships(params (string Id, RelationshipKind Kind, string Holder, long From, long? To)[] records) =>
        Pkg("ext", 1, "e", "base") with
        {
            Relationships = records.Select(x => new DatedRelationship(
                A(x.Id), x.Kind, E(EntityKind.Person, x.Holder), E(EntityKind.Building, "base:b0"),
                x.To is { } to ? Between(x.From, to) : TimeIntervalFrom(x.From), ValueSource.Authored)).ToList(),
        };

    private static InstalledPackage Base() =>
        Pkg("base", 1, "b") with
        {
            Entities =
            [
                Def(EntityKind.Building, "base:b0", EntityValidity.Always),
                Def(EntityKind.Person, "base:per0", EntityValidity.Always),
                Def(EntityKind.Person, "base:per1", EntityValidity.Always),
            ],
            Lives =
            [
                new(E(EntityKind.Person, "base:per0"), new PersonLife(BirthRecord.Unknown, DeathRecord.NoDeathInTimeline)),
                new(E(EntityKind.Person, "base:per1"), new PersonLife(BirthRecord.At(T(-100)), DeathRecord.At(T(10)))),
            ],
        };

    private static WorldViewResult BuildRelationships(InstalledPackage ext) =>
        WorldView.Build([Lock("base", 1, "b"), Lock("ext", 1, "e")], [Base(), ext]);

    [Fact]
    public void World_003_an_overlap_of_one_kind_party_and_place_is_rejected_and_a_termination_or_a_neighbour_is_not()
    {
        var overlapping = BuildRelationships(Relationships(("ext:a", RelationshipKind.Tenancy, "base:per0", 0, 10), ("ext:b", RelationshipKind.Tenancy, "base:per0", 9, null)));
        Assert.Null(overlapping.View);
        Assert.Equal("SFC-WORLD-003", Codes(overlapping));

        // Half-open neighbours, another kind and another party coexist.
        Assert.True(BuildRelationships(Relationships(("ext:a", RelationshipKind.Tenancy, "base:per0", 0, 10), ("ext:b", RelationshipKind.Tenancy, "base:per0", 10, null))).IsSuccess);
        Assert.True(BuildRelationships(Relationships(("ext:a", RelationshipKind.Tenancy, "base:per0", 0, null), ("ext:b", RelationshipKind.Ownership, "base:per0", 0, null))).IsSuccess);
        Assert.True(BuildRelationships(Relationships(("ext:a", RelationshipKind.Tenancy, "base:per0", 0, null), ("ext:b", RelationshipKind.Tenancy, "base:per1", 0, null))).IsSuccess);

        // The check uses the effective validity: a termination of the first before the second starts removes the overlap.
        var records = Relationships(("ext:a", RelationshipKind.Tenancy, "base:per0", 0, null), ("ext:b", RelationshipKind.Tenancy, "base:per0", 5, null));
        Assert.Equal("SFC-WORLD-003", Codes(BuildRelationships(records)));
        Assert.True(BuildRelationships(records with { Terminations = [new(A("ext:a"), T(5))] }).IsSuccess);
        Assert.Equal("SFC-WORLD-003", Codes(BuildRelationships(records with { Terminations = [new(A("ext:a"), T(6))] })));
    }

    [Fact]
    public void World_005_an_interior_binding_must_lie_within_its_building_validity()
    {
        InstalledPackage Package(EntityValidity binding) =>
            Pkg("base", 1, "b") with
            {
                Entities = [Def(EntityKind.Building, "base:b", EntityValidity.During(Between(5, 20))), Def(EntityKind.Premises, "base:inside", EntityValidity.Always)],
                Interiors = [new InteriorBinding(E(EntityKind.Building, "base:b"), E(EntityKind.Premises, "base:inside"), binding, ValueSource.Authored)],
            };

        var inside = WorldView.Build([Lock("base", 1, "b")], [Package(EntityValidity.During(Between(8, 20)))]);
        Assert.True(inside.IsSuccess);
        Assert.Empty(inside.View!.InteriorsOf(E(EntityKind.Building, "base:b"), T(7)));
        Assert.Single(inside.View.InteriorsOf(E(EntityKind.Building, "base:b"), T(8)));
        Assert.Equal("SFC-WORLD-005", Codes(WorldView.Build([Lock("base", 1, "b")], [Package(EntityValidity.During(Between(4, 20)))])));
        Assert.Equal("SFC-WORLD-005", Codes(WorldView.Build([Lock("base", 1, "b")], [Package(EntityValidity.Always)])));
    }

    [Fact]
    public void An_interior_is_premises_only_and_a_building_without_an_interior_is_valid()
    {
        var package = Pkg("base", 1, "b") with
        {
            Entities = [Def(EntityKind.Building, "base:b", EntityValidity.Always), Def(EntityKind.Location, "base:place", EntityValidity.Always)],
            Interiors = [new InteriorBinding(E(EntityKind.Building, "base:b"), E(EntityKind.Location, "base:place"), EntityValidity.During(TimeIntervalFrom(0)), ValueSource.Authored)],
        };
        var result = WorldView.Build([Lock("base", 1, "b")], [package]);
        Assert.Equal("SFC-REF-002", Codes(result));
        Assert.True(WorldView.Build([Lock("base", 1, "b")], [package with { Interiors = [] }]).IsSuccess);
    }

    [Fact]
    public void World_006_a_definition_without_validity_is_reported_at_the_loading_boundary()
    {
        var missing = WorldView.Build([Lock("a", 1, "x")], [Pkg("a", 1, "x") with { Entities = [new EntityDefinition(E(EntityKind.Building, "a:b"), null)] }]);
        Assert.Null(missing.View);
        Assert.Equal("SFC-WORLD-006", Codes(missing));
        Assert.True(WorldView.Build([Lock("a", 1, "x")], [Pkg("a", 1, "x") with { Entities = [Def(EntityKind.Building, "a:b", EntityValidity.Unknown)] }]).IsSuccess);
    }

    [Fact]
    public void World_007_a_residency_past_a_death_is_a_warning_with_a_view_and_never_a_living_resident()
    {
        var building = E(EntityKind.Building, "base:b0");
        var past = BuildRelationships(Relationships(("ext:r", RelationshipKind.Residency, "base:per1", 0, null)));
        Assert.True(past.IsSuccess);
        Assert.Empty(past.Errors);
        Assert.Equal("SFC-WORLD-007", past.Warnings.Single().Code);
        Assert.Equal(WorldSeverity.Warning, past.Warnings.Single().Severity);
        Assert.Single(past.View!.RelationshipsAt(RelationshipKind.Residency, T(11)));
        Assert.Contains(E(EntityKind.Person, "base:per1"), past.View.ResidentsOf(building, T(9)));
        Assert.DoesNotContain(E(EntityKind.Person, "base:per1"), past.View.ResidentsOf(building, T(10)));

        var ends = BuildRelationships(Relationships(("ext:r", RelationshipKind.Residency, "base:per1", 0, 10)));
        Assert.True(ends.IsSuccess);
        Assert.Empty(ends.Warnings);
        Assert.Empty(BuildRelationships(Relationships(("ext:r", RelationshipKind.Tenancy, "base:per1", 0, null))).Warnings);
    }

    [Fact]
    public void World_008_to_011_the_termination_and_identifier_checks_have_their_own_codes()
    {
        var record = Relationships(("ext:r", RelationshipKind.Tenancy, "base:per0", 5, 20));
        Assert.True(BuildRelationships(record with { Terminations = [new(A("ext:r"), T(10))] }).IsSuccess);
        Assert.Equal("SFC-WORLD-008", Codes(BuildRelationships(record with { Terminations = [new(A("ext:r"), T(5))] })));
        Assert.Equal("SFC-WORLD-009", Codes(BuildRelationships(record with { Terminations = [new(A("ext:r"), T(20))] })));
        Assert.Equal("SFC-WORLD-010", Codes(BuildRelationships(record with { Terminations = [new(A("ext:r"), T(10)), new(A("ext:r"), T(11))] })));
        Assert.Equal("SFC-REF-001", Codes(BuildRelationships(record with { Terminations = [new(A("ext:nothing"), T(10))] })));
        var twice = Relationships(("ext:r", RelationshipKind.Tenancy, "base:per0", 0, 5), ("ext:r", RelationshipKind.Ownership, "base:per1", 0, 5));
        Assert.Equal("SFC-WORLD-011", Codes(BuildRelationships(twice)));
    }

    [Fact]
    public void World_012_and_013_the_lock_must_be_closed_and_list_each_package_once()
    {
        var packages = new[] { Pkg("base", 1, "b"), Pkg("ext", 1, "e", "base") };
        Assert.True(WorldView.Build([Lock("base", 1, "b"), Lock("ext", 1, "e")], packages).IsSuccess);
        Assert.Equal("SFC-WORLD-012", Codes(WorldView.Build([Lock("ext", 1, "e")], packages)));
        Assert.Equal("SFC-WORLD-013", Codes(WorldView.Build([Lock("base", 1, "b"), Lock("base", 1, "b")], packages)));
    }

    [Fact]
    public void Residency_has_a_person_as_party_and_the_place_is_a_building_or_premises()
    {
        var household = new DatedRelationship(A("ext:r"), RelationshipKind.Residency, E(EntityKind.Household, "base:hh"), E(EntityKind.Building, "base:b0"), TimeIntervalFrom(0), ValueSource.Authored);
        var owner = household with { Id = A("ext:o"), Kind = RelationshipKind.Ownership };
        var onLocation = owner with { Id = A("ext:l"), Target = E(EntityKind.Location, "base:loc") };
        WorldViewResult Build(DatedRelationship record) => WorldView.Build(
            [Lock("base", 1, "b"), Lock("ext", 1, "e")],
            [
                Base() with { Entities = [.. Base().Entities, Def(EntityKind.Household, "base:hh", EntityValidity.Always), Def(EntityKind.Location, "base:loc", EntityValidity.Always)] },
                Pkg("ext", 1, "e", "base") with { Relationships = [record] },
            ]);

        Assert.Equal("SFC-REF-002", Codes(Build(household)));
        Assert.True(Build(owner).IsSuccess);
        Assert.Equal("SFC-REF-002", Codes(Build(onLocation)));
    }
}