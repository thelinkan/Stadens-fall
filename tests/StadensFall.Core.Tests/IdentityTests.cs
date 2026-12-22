using CsCheck;
using StadensFall.Core.Identity;
using Xunit;

namespace StadensFall.Core.Tests;

public class IdentityTests
{
    private const string Career = "0123456789abcdef0123456789abcdef";
    private const string Branch = "fedcba9876543210fedcba9876543210";

    private static AuthoredId Id(string text) => AuthoredId.Parse(text).Value;

    private static EntityId Entity(EntityKind kind, string text) => EntityId.Authored(kind, Id(text));

    // ---- Authored grammar ----

    [Theory]
    [InlineData("stadensfall:person/anna-berg")]
    [InlineData("acme-studio:x")]
    [InlineData("stadensfall.extra:a/b/c-1")]
    [InlineData("a:1")]
    public void Valid_authored_identifiers_parse_and_print_back_unchanged(string text)
    {
        var parsed = AuthoredId.Parse(text);
        Assert.True(parsed.IsSuccess);
        Assert.Equal(text, parsed.Value.ToString());
    }

    [Theory]
    [InlineData("", IdentifierFailureReason.Empty)]
    [InlineData("Stadensfall:x", IdentifierFailureReason.Uppercase)]
    [InlineData("stadensfall:Anna", IdentifierFailureReason.Uppercase)]
    [InlineData("stadensfall:anna_berg", IdentifierFailureReason.InvalidCharacter)]
    [InlineData("stadensfall:anna--berg", IdentifierFailureReason.MisplacedHyphen)]
    [InlineData("stadensfall:-anna", IdentifierFailureReason.MisplacedHyphen)]
    [InlineData("stadensfall:anna-", IdentifierFailureReason.MisplacedHyphen)]
    [InlineData("stadensfall:a//b", IdentifierFailureReason.EmptyPart)]
    [InlineData("stadensfall:", IdentifierFailureReason.EmptyPart)]
    [InlineData(":x", IdentifierFailureReason.EmptyPart)]
    [InlineData("stadensfall.:x", IdentifierFailureReason.EmptyPart)]
    [InlineData("stadensfall", IdentifierFailureReason.MissingSeparator)]
    [InlineData("a:b:c", IdentifierFailureReason.MultipleSeparators)]
    [InlineData("stadensfall:åsa", IdentifierFailureReason.NonAscii)]
    [InlineData("stadensfall:anna berg", IdentifierFailureReason.Whitespace)]
    [InlineData(" stadensfall:x", IdentifierFailureReason.Whitespace)]
    [InlineData("stadensfall:x\n", IdentifierFailureReason.Whitespace)]
    [InlineData("stadensfall:a.b", IdentifierFailureReason.InvalidCharacter)]
    [InlineData("stadensfall/x:y", IdentifierFailureReason.InvalidCharacter)]
    public void Invalid_authored_identifiers_are_rejected_with_a_reason(string text, IdentifierFailureReason reason)
    {
        var parsed = AuthoredId.Parse(text);
        Assert.False(parsed.IsSuccess);
        Assert.Equal(reason, parsed.Failure.Reason);
        Assert.False(string.IsNullOrWhiteSpace(parsed.Failure.Message));
    }

    [Fact]
    public void Null_text_is_rejected()
    {
        Assert.Equal(IdentifierFailureReason.Empty, AuthoredId.Parse(null).Failure.Reason);
        Assert.False(AuthoredId.TryParse(null, out var id, out _));
        Assert.Null(id);
    }

    [Fact]
    public void Length_limits_apply_to_whole_identifier_and_to_parts()
    {
        var segment48 = new string('a', AuthoredId.MaxPartLength);
        Assert.True(AuthoredId.Parse($"x:{segment48}").IsSuccess);
        Assert.Equal(IdentifierFailureReason.PartTooLong, AuthoredId.Parse($"x:{segment48}a").Failure.Reason);

        var atLimit = "x:" + string.Join('/', Enumerable.Repeat(segment48, 2)) + "/" + new string('b', 128 - 2 - 48 * 2 - 2);
        Assert.Equal(AuthoredId.MaxLength, atLimit.Length);
        Assert.True(AuthoredId.Parse(atLimit).IsSuccess);
        Assert.Equal(IdentifierFailureReason.TooLong, AuthoredId.Parse(atLimit + "c").Failure.Reason);
    }

    [Fact]
    public void Generated_form_is_rejected_by_the_authored_parser()
    {
        var parsed = AuthoredId.Parse($"gen:{Career}:1");
        Assert.Equal(IdentifierFailureReason.GeneratedIdentity, parsed.Failure.Reason);
    }

    [Theory]
    [InlineData("/stadensfall/person/anna")]
    [InlineData("../anna")]
    [InlineData("..\\content\\anna.json")]
    [InlineData("C:\\content\\anna.json")]
    [InlineData("content/people/anna.json")]
    [InlineData("anna.json")]
    [InlineData("anna_berg.png")]
    [InlineData("Anna Berg")]
    [InlineData("Storgatan 12")]
    [InlineData("/root/Level/Anna")]
    [InlineData("res://models/anna.glb")]
    public void Paths_file_names_display_names_and_addresses_are_never_identifiers(string text)
    {
        Assert.False(AuthoredId.Parse(text).IsSuccess);
    }

    [Fact]
    public void Comparison_is_ordinal_and_equal_text_gives_equal_identifiers()
    {
        Assert.Equal(Id("a:b"), Id("a:b"));
        Assert.NotEqual(Id("a:b"), Id("a:c"));
        Assert.False(AuthoredId.Parse("A:b").IsSuccess);
    }

    [Fact]
    public void Namespace_and_local_part_are_exposed()
    {
        var id = Id("stadensfall.extra:person/anna");
        Assert.Equal("stadensfall.extra", id.Namespace);
        Assert.Equal("person/anna", id.Local);
    }

    [Theory]
    [InlineData("stadensfall:x", true, false, true)]
    [InlineData("stadensfall.extra:x", true, false, true)]
    [InlineData("test:x", true, true, false)]
    [InlineData("test.fixtures:x", true, true, false)]
    [InlineData("engine:x", true, true, false)]
    [InlineData("core:x", true, true, false)]
    [InlineData("system:x", true, true, false)]
    [InlineData("acme:x", false, false, false)]
    [InlineData("stadensfallx:x", false, false, false)]
    [InlineData("testing:x", false, false, false)]
    public void Reserved_namespaces_are_classified_as_data(string text, bool reserved, bool rejectedInRelease, bool officialOnly)
    {
        var id = Id(text);
        Assert.Equal(reserved, id.IsReservedNamespace);
        Assert.Equal(rejectedInRelease, ReservedNamespaces.IsRejectedInRelease(id.Namespace));
        Assert.Equal(officialOnly, ReservedNamespaces.IsOfficialOnly(id.Namespace));
    }

    // ---- Entity kinds ----

    [Fact]
    public void Kind_names_map_one_to_one_and_round_trip()
    {
        Assert.Equal(13, EntityKindNames.All.Count);
        Assert.Equal(13, EntityKindNames.All.Select(EntityKindNames.ToContentName).Distinct().Count());
        foreach (var kind in EntityKindNames.All)
        {
            Assert.True(EntityKindNames.TryParse(EntityKindNames.ToContentName(kind), out var back));
            Assert.Equal(kind, back);
        }

        Assert.Equal("premises", EntityKindNames.ToContentName(EntityKind.Premises));
        Assert.False(EntityKindNames.TryParse("Person", out _));
        Assert.False(EntityKindNames.TryParse("premise", out _));
        Assert.Equal(Enum.GetValues<EntityKind>().Length, EntityKindNames.All.Count);
    }

    // ---- Generated identities ----

    [Fact]
    public void Generated_id_round_trips_through_parse_and_print()
    {
        var text = $"gen:{Career}:1043";
        var parsed = GeneratedId.Parse(text);
        Assert.True(parsed.IsSuccess);
        Assert.Equal(1043, parsed.Value.Counter);
        Assert.Equal(Career, parsed.Value.Career.Value);
        Assert.Equal(text, parsed.Value.ToString());
        Assert.Equal($"gen:{Career}:{long.MaxValue}", GeneratedId.Parse($"gen:{Career}:{long.MaxValue}").Value.ToString());
    }

    [Theory]
    [InlineData("", IdentifierFailureReason.Empty)]
    [InlineData("stadensfall:x", IdentifierFailureReason.NotGeneratedForm)]
    [InlineData("gen:0123456789abcdef0123456789abcdef", IdentifierFailureReason.NotGeneratedForm)]
    [InlineData("gen:0123456789abcdef0123456789abcdef:1:2", IdentifierFailureReason.NotGeneratedForm)]
    [InlineData("gen:0123456789ABCDEF0123456789abcdef:1", IdentifierFailureReason.InvalidHex)]
    [InlineData("gen:0123456789abcdef:1", IdentifierFailureReason.InvalidHex)]
    [InlineData("gen:0123456789abcdef0123456789abcdef:0", IdentifierFailureReason.InvalidCounter)]
    [InlineData("gen:0123456789abcdef0123456789abcdef:01", IdentifierFailureReason.InvalidCounter)]
    [InlineData("gen:0123456789abcdef0123456789abcdef:-1", IdentifierFailureReason.InvalidCounter)]
    [InlineData("gen:0123456789abcdef0123456789abcdef:+1", IdentifierFailureReason.InvalidCounter)]
    [InlineData("gen:0123456789abcdef0123456789abcdef:", IdentifierFailureReason.InvalidCounter)]
    [InlineData("gen:0123456789abcdef0123456789abcdef:9223372036854775808", IdentifierFailureReason.InvalidCounter)]
    public void Invalid_generated_identifiers_are_rejected(string text, IdentifierFailureReason reason)
    {
        Assert.Equal(reason, GeneratedId.Parse(text).Failure.Reason);
    }

    [Fact]
    public void Generated_id_rejects_a_counter_below_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeneratedId(CareerId.Parse(Career).Value, 0));
    }

    [Fact]
    public void Persisted_key_carries_the_branch_next_to_the_identity()
    {
        var id = GeneratedId.Parse($"gen:{Career}:7").Value;
        var branch = BranchId.Parse(Branch).Value;
        var other = BranchId.Parse(Career).Value;
        var key = new GeneratedIdentityKey(id, branch);

        Assert.Equal(7, key.Counter);
        Assert.Equal(id.Career, key.Career);
        Assert.DoesNotContain(Branch, id.ToString(), StringComparison.Ordinal);
        Assert.NotEqual(key, new GeneratedIdentityKey(id, other));
        Assert.Equal(key, new GeneratedIdentityKey(GeneratedId.Parse($"gen:{Career}:7").Value, branch));
    }

    [Fact]
    public void Career_and_branch_ids_from_guid_use_lowercase_hex_without_dashes()
    {
        var guid = Guid.Parse("01234567-89AB-CDEF-0123-456789ABCDEF");
        Assert.Equal("0123456789abcdef0123456789abcdef", CareerId.FromGuid(guid).Value);
        Assert.True(BranchId.Parse(BranchId.FromGuid(guid).Value).IsSuccess);
    }

    // ---- EntityId ----

    [Fact]
    public void Entity_ids_differ_across_kinds_and_between_authored_and_generated()
    {
        Assert.Equal(Entity(EntityKind.Person, "a:x"), Entity(EntityKind.Person, "a:x"));
        Assert.NotEqual(Entity(EntityKind.Person, "a:x"), Entity(EntityKind.Building, "a:x"));
        Assert.NotEqual(Entity(EntityKind.Person, "a:x"), Entity(EntityKind.Person, "a:y"));

        var generated = EntityId.Generated(EntityKind.Person, GeneratedId.Parse($"gen:{Career}:1").Value);
        Assert.NotEqual(Entity(EntityKind.Person, "a:x"), generated);
        Assert.Equal(generated, EntityId.Generated(EntityKind.Person, GeneratedId.Parse($"gen:{Career}:1").Value));
        Assert.True(generated.Identity.IsGenerated);
        Assert.Equal($"gen:{Career}:1", generated.Identity.Text);
    }

    [Fact]
    public void Entity_id_rejects_an_undefined_kind()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Entity((EntityKind)999, "a:x"));
    }

    // ---- Template, instance, representation ----

    [Fact]
    public void Two_buildings_from_one_template_have_distinct_identities()
    {
        var template = new TemplateId(EntityKind.Building, Id("stadensfall:template/terraced-house"));
        var first = new EntityInstance(Entity(EntityKind.Building, "stadensfall:building/storgatan-a"), template);
        var second = new EntityInstance(Entity(EntityKind.Building, "stadensfall:building/storgatan-b"), template);

        Assert.Equal(first.Template, second.Template);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Instance_rejects_a_template_of_another_kind()
    {
        var template = new TemplateId(EntityKind.Vehicle, Id("stadensfall:template/car"));
        Assert.Throws<ArgumentException>(() => new EntityInstance(Entity(EntityKind.Building, "a:b"), template));
    }

    [Fact]
    public void Representation_reference_is_a_distinct_type_from_entity_id()
    {
        var representation = new RepresentationRef(Id("stadensfall:asset/terraced-house-model"));
        Assert.False(typeof(EntityId).IsAssignableFrom(representation.GetType()));
        Assert.False(typeof(RepresentationRef).IsAssignableFrom(typeof(EntityId)));
        Assert.False(typeof(EntityId).IsAssignableFrom(typeof(TemplateId)));
    }

    // ---- Reference<T> ----

    private sealed class FakeResolver(params (string Identity, EntityKind Kind)[] definitions) : IEntityResolver
    {
        public IReadOnlyList<EntityKind> FindDefinitions(EntityIdentity identity) =>
            definitions.Where(d => d.Identity == identity.Text).Select(d => d.Kind).ToArray();
    }

    private static Reference<PersonKind> PersonRef(string text) => Reference<PersonKind>.ParseAuthored(text).Value;

    [Fact]
    public void Reference_resolution_distinguishes_found_missing_wrong_kind_and_ambiguous()
    {
        var resolver = new FakeResolver(
            ("a:anna", EntityKind.Person),
            ("a:villa", EntityKind.Building),
            ("a:twin", EntityKind.Person),
            ("a:twin", EntityKind.Person));

        var found = PersonRef("a:anna").Resolve(resolver);
        Assert.Equal(ResolutionOutcome.Found, found.Outcome);
        Assert.Equal(Entity(EntityKind.Person, "a:anna"), found.Target);

        Assert.Equal(ResolutionOutcome.Missing, PersonRef("a:nobody").Resolve(resolver).Outcome);

        var wrong = PersonRef("a:villa").Resolve(resolver);
        Assert.Equal(ResolutionOutcome.WrongKind, wrong.Outcome);
        Assert.Equal([EntityKind.Building], wrong.ActualKinds);
        Assert.Equal(EntityKind.Person, wrong.ExpectedKind);

        var ambiguous = PersonRef("a:twin").Resolve(resolver);
        Assert.Equal(ResolutionOutcome.Ambiguous, ambiguous.Outcome);
        Assert.Equal(2, ambiguous.ActualKinds.Count);
    }

    [Fact]
    public void Resolution_depends_only_on_the_supplied_scope()
    {
        var reference = PersonRef("a:anna");
        Assert.True(reference.Resolve(new FakeResolver(("a:anna", EntityKind.Person))).IsFound);
        Assert.Equal(ResolutionOutcome.Missing, reference.Resolve(new FakeResolver()).Outcome);
    }

    [Fact]
    public void Omitted_optional_reference_is_not_an_error_but_omitted_required_is()
    {
        var omitted = ReferenceResolution.Resolve<PersonKind>(null, new FakeResolver());
        Assert.Equal(ResolutionOutcome.Omitted, omitted.Outcome);
        Assert.False(omitted.IsError(ReferenceRequirement.Optional));
        Assert.True(omitted.IsError(ReferenceRequirement.Required));

        var missing = PersonRef("a:nobody").Resolve(new FakeResolver());
        Assert.True(missing.IsError(ReferenceRequirement.Optional));
        Assert.True(missing.IsError(ReferenceRequirement.Required));
    }

    [Fact]
    public void Reference_requires_matching_kind_and_the_authored_grammar()
    {
        Assert.Throws<ArgumentException>(() => new Reference<PersonKind>(Entity(EntityKind.Building, "a:villa")));
        Assert.Equal(EntityKind.Person, PersonRef("a:anna").Kind);
        Assert.False(Reference<PersonKind>.ParseAuthored("Anna Berg").IsSuccess);
        Assert.Equal(IdentifierFailureReason.GeneratedIdentity, Reference<PersonKind>.ParseAuthored($"gen:{Career}:1").Failure.Reason);
    }

    // ---- Person dimensions ----

    [Fact]
    public void Person_dimensions_vary_independently()
    {
        var id = Entity(EntityKind.Person, "a:anna");
        var all = from provenance in Enum.GetValues<PersonProvenance>()
                  from presence in Enum.GetValues<HistoricalPresence>()
                  from recurrence in Enum.GetValues<NarrativeRecurrence>()
                  select new PersonProfile(id, provenance, presence, recurrence);
        Assert.Equal(3 * 5 * 3, all.Distinct().Count());
    }

    [Fact]
    public void Person_profile_requires_a_person_identity()
    {
        Assert.Throws<ArgumentException>(() => new PersonProfile(
            Entity(EntityKind.Building, "a:villa"), PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.NewlyIntroduced));
    }

    [Fact]
    public void Case_involvement_is_per_case_and_does_not_change_the_person()
    {
        var personId = Entity(EntityKind.Person, "a:anna");
        var profile = new PersonProfile(personId, PersonProvenance.Authored, HistoricalPresence.PermanentResident, NarrativeRecurrence.RecurringAuthored);
        var before = profile with { };

        var caseOne = Entity(EntityKind.Mystery, "a:case-one");
        var caseTwo = Entity(EntityKind.Mystery, "a:case-two");
        var witness = new CaseInvolvement(caseOne, personId, InvolvementRole.Witness);
        var suspect = new CaseInvolvement(caseTwo, personId, InvolvementRole.Suspect);
        var alsoVictim = new CaseInvolvement(caseOne, personId, InvolvementRole.Victim);

        Assert.Equal(before, profile);
        Assert.Equal(profile.Id, witness.PersonId);
        Assert.NotEqual(witness, suspect);
        Assert.NotEqual(witness, alsoVictim);
        Assert.DoesNotContain(typeof(PersonProfile).GetProperties(), p => p.PropertyType == typeof(CaseInvolvement) || p.PropertyType == typeof(InvolvementRole));
    }

    [Fact]
    public void Case_involvement_checks_kinds()
    {
        var person = Entity(EntityKind.Person, "a:anna");
        var mystery = Entity(EntityKind.Mystery, "a:case-one");
        Assert.Throws<ArgumentException>(() => new CaseInvolvement(person, person, InvolvementRole.Witness));
        Assert.Throws<ArgumentException>(() => new CaseInvolvement(mystery, mystery, InvolvementRole.Witness));
    }

    // ---- Properties ----

    private static readonly Gen<string> Word = Gen.String[Gen.Char["abcxyz0189"], 1, 6];

    private static readonly Gen<string> Part =
        Word.List[1, 3].Select(words => string.Join('-', words));

    private static readonly Gen<string> AuthoredText =
        Gen.Select(Part.List[1, 3], Part.List[1, 3], (ns, local) => string.Join('.', ns) + ":" + string.Join('/', local));

    [Fact]
    public void Property_any_valid_authored_identifier_prints_back_identically()
    {
        AuthoredText.Sample(text =>
        {
            var parsed = AuthoredId.Parse(text);
            return parsed.IsSuccess && parsed.Value.ToString() == text;
        }, iter: 200);
    }

    [Fact]
    public void Property_any_valid_generated_identifier_round_trips()
    {
        Gen.Select(Gen.Guid, Gen.Long[1, long.MaxValue], (guid, counter) =>
            new GeneratedId(CareerId.FromGuid(guid), counter).ToString())
            .Sample(text =>
            {
                var parsed = GeneratedId.Parse(text);
                return parsed.IsSuccess && parsed.Value.ToString() == text && !AuthoredId.Parse(text).IsSuccess;
            }, iter: 200);
    }
}
