using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;
using StadensFall.Content.Validation;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// Published-revision compatibility that needs no Content_Lock (contracts 4.3, task 2.9): a revision that declares <c>backward_compatible_since = k</c> is checked
/// against revision k (<c>SFC-REF-008</c>, <c>SFC-DEP-009</c>), and a published dependent that the declaration lets through must still validate against it. The
/// lock-dependent checks (<c>SFC-HIST-007</c>) are task 2.18.
/// </summary>
public sealed class RevisionCompatibilityTests
{
    private const string HouseholdKindSchema = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "$id": "urn:stadensfall:content:v1:kind:household",
          "type": "object",
          "additionalProperties": true,
          "properties": { "head": { "type": "string", "x-sf-ref": ["person"] } }
        }
        """;

    private static ContentValidator Validator(ValidationProfile profile = ValidationProfile.Development)
    {
        var catalogue = SchemaCatalogue.FromEmbedded(1).Combine(SchemaCatalogue.FromDocuments([HouseholdKindSchema]));
        return new ContentValidator(TestSupport.Engine(), new CorvusSchemaValidator(catalogue), NodaTimeCivilTimeRules.Instance, profile, catalogue);
    }

    private static string Raw(params string[] definitions) => "{\"definitions\":[" + string.Join(",", definitions) + "]}";

    private static string Person(string id) => $"{{\"id\":\"{id}\",\"kind\":\"person\",{TestSupport.PersonMembersJson}}}";

    private static string Household(string id, string head) => $"{{\"id\":\"{id}\",\"kind\":\"household\",\"head\":\"{head}\"}}";

    private static InMemoryPackageSource Basis(int revision, int compatibleSince, params string[] definitions) =>
        new TestPackage("test:pkg/base", PackageType.TownBase, revision, compatibleSince).WithRawDefinitions(Raw(definitions)).Build().Source;

    private static InMemoryPackageSource Dependent(int revision, string head) =>
        new TestPackage("test:pkg/d", PackageType.TownExtension, revision).DependsOn("test:pkg/base", 1).WithRawDefinitions(Raw(Household("test:household/h", head))).Build().Source;

    private static List<Diagnostic> Errors(ContentValidationResult result) => result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    [Fact]
    public void A_declaration_that_keeps_every_identifier_with_its_kind_is_verified()
    {
        var result = Validator().Validate([Basis(1, 1, Person("test:person/anna"), Person("test:person/bob")), Basis(2, 1, Person("test:person/anna"), Person("test:person/bob"), Person("test:person/carl"))]);
        Assert.Empty(Errors(result));
    }

    [Fact]
    public void A_removed_identifier_is_REF_008_for_that_identifier_and_makes_the_declaration_DEP_009()
    {
        var result = Validator().Validate([Basis(1, 1, Person("test:person/anna"), Person("test:person/bob")), Basis(2, 1, Person("test:person/anna"))]);
        var removed = Assert.Single(Errors(result), e => e.Code == DiagnosticCodes.RefIdentifierChangedKind);
        Assert.Contains("test:person/bob", removed.Message, StringComparison.Ordinal);
        Assert.Equal(2, removed.Subject.Revision);
        Assert.Contains(removed.Related, r => r.Role == "earlier_revision" && r.Location.Revision == 1);
        var declaration = Assert.Single(Errors(result), e => e.Code == DiagnosticCodes.DepCompatibilityNotVerified);
        Assert.Contains("1 identifier", declaration.Message, StringComparison.Ordinal);
        Assert.Equal("/backward_compatible_since", declaration.Subject.Pointer);
    }

    [Fact]
    public void An_identifier_that_changes_kind_is_REF_008()
    {
        var result = Validator().Validate([Basis(1, 1, Person("test:person/anna")), Basis(2, 1, "{\"id\":\"test:person/anna\",\"kind\":\"object\"}")]);
        var changed = Assert.Single(Errors(result), e => e.Code == DiagnosticCodes.RefIdentifierChangedKind);
        Assert.Contains("person", changed.Message, StringComparison.Ordinal);
        Assert.Contains("object", changed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_revision_that_declares_no_compatibility_may_drop_identifiers()
    {
        // backward_compatible_since equals the revision: "compatible with nothing earlier". The revision number is never evidence.
        Assert.Empty(Errors(Validator().Validate([Basis(1, 1, Person("test:person/anna"), Person("test:person/bob")), Basis(2, 2, Person("test:person/anna"))])));
    }

    [Fact]
    public void An_unavailable_compared_revision_cannot_be_verified_which_is_an_error_in_the_release_profile_only()
    {
        var onlyRevision3 = new TestPackage("test:pkg/base", PackageType.TownBase, 3, 1).Defines("person", "test:person/anna").Build().Source;
        Assert.Empty(Errors(Validator().Validate([onlyRevision3])));
        var release = Errors(Validator(ValidationProfile.Release).Validate([onlyRevision3]));
        Assert.Contains(release, e => e.Code == DiagnosticCodes.DepCompatibilityNotVerified && e.Message.Contains("cannot be verified", StringComparison.Ordinal));
    }

    [Fact]
    public void A_published_dependent_that_the_declaration_lets_through_must_still_validate_against_the_new_revision()
    {
        // dependent revision 1 uses bob. The new base revision declares compatibility and dropped bob. Dependent revision 2 is the chosen one and does not use bob.
        var result = Validator().Validate(
        [
            Basis(1, 1, Person("test:person/anna"), Person("test:person/bob")),
            Basis(2, 1, Person("test:person/anna")),
            Dependent(1, "test:person/bob"),
            Dependent(2, "test:person/anna"),
        ]);
        var errors = Errors(result);
        var failure = Assert.Single(errors, e => e.Code == DiagnosticCodes.DepCompatibilityNotVerified && e.Message.Contains("test:pkg/d", StringComparison.Ordinal));
        Assert.Contains("no longer validates", failure.Message, StringComparison.Ordinal);
        Assert.Equal("test:pkg/d", failure.Subject.PackageId);
        Assert.Equal(1, failure.Subject.Revision);
    }

    private static InMemoryPackageSource DependentWith(int revision, string head, Func<TestPackage, TestPackage> shape) =>
        shape(new TestPackage("test:pkg/d", PackageType.TownExtension, revision)).WithRawDefinitions(Raw(Household("test:household/h", head))).Build().Source;

    private static List<Diagnostic> DependentFindings(ContentValidationResult result, int dependentRevision) =>
        [.. Errors(result).Where(e => e.Code == DiagnosticCodes.DepCompatibilityNotVerified && e.Subject.PackageId == "test:pkg/d" && e.Subject.Revision == dependentRevision)];

    [Fact]
    public void A_dependent_that_the_resolver_would_exclude_is_still_checked_against_the_revision_its_range_admits()
    {
        // dependent revision 1 uses bob and also needs a package that is not installed, so the resolver cannot select it. The new base revision promises
        // compatibility with revision 1 and dropped bob. Revision 2 of the dependent is the selected one. The unrelated missing dependency of revision 1 must not\n        // let the incompatible revision 1 pass.
        var result = Validator().Validate(
        [
            Basis(1, 1, Person("test:person/anna"), Person("test:person/bob")),
            Basis(2, 1, Person("test:person/anna")),
            DependentWith(1, "test:person/bob", p => p.DependsOn("test:pkg/base", 1).DependsOn("test:pkg/not-installed", 1)),
            Dependent(2, "test:person/anna"),
        ]);
        var failure = Assert.Single(DependentFindings(result, 1));
        Assert.Contains("revision 2 of 'test:pkg/base'", failure.Message, StringComparison.Ordinal);
        Assert.Contains("Package 'test:pkg/d' revision 1", failure.Message, StringComparison.Ordinal);
        Assert.Contains(failure.Related, r => r.Role == "accepted_revision" && r.Location.PackageId == "test:pkg/base" && r.Location.Revision == 2);
    }

    [Fact]
    public void A_revision_that_a_still_newer_revision_shadows_is_checked_against_its_own_promise()
    {
        // Revision 3 restores bob, so the resolver gives dependent revision 1 revision 3 and everything validates there. Revision 2 still promised
        // compatibility with revision 1 and broke it. The finding names revision 2.
        var result = Validator().Validate(
        [
            Basis(1, 1, Person("test:person/anna"), Person("test:person/bob")),
            Basis(2, 1, Person("test:person/anna")),
            Basis(3, 1, Person("test:person/anna"), Person("test:person/bob")),
            Dependent(1, "test:person/bob"),
        ]);
        var failure = Assert.Single(DependentFindings(result, 1));
        Assert.Contains("revision 2 of 'test:pkg/base'", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_revision_that_makes_a_reference_of_a_published_dependent_ambiguous_breaks_the_promise_like_a_missing_target()
    {
        // Dependent revision 1 defines zed and refers to it. Base revision 2 declares compatibility and now also defines zed, so the reference is ambiguous in the
        // closure of dependent revision 1 (SFC-REF-003 is part of the trial, as SFC-REF-001 is). Dependent revision 2 is the chosen one and does not use zed.
        var firstDependent = new TestPackage("test:pkg/d", PackageType.TownExtension, 1).DependsOn("test:pkg/base", 1)
            .WithRawDefinitions(Raw(Person("test:person/zed"), Household("test:household/h", "test:person/zed"))).Build().Source;
        var result = Validator().Validate(
        [
            Basis(1, 1, Person("test:person/anna")),
            Basis(2, 1, Person("test:person/anna"), Person("test:person/zed")),
            firstDependent,
            Dependent(2, "test:person/anna"),
        ]);
        var failure = Assert.Single(DependentFindings(result, 1));
        Assert.Contains("ambiguous", failure.Message, StringComparison.Ordinal);
        Assert.Contains("revision 2 of 'test:pkg/base'", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_dependent_whose_declared_range_excludes_the_new_revision_makes_no_claim()
    {
        // max_revision 1: the declared range does not admit revision 2, so no promise of revision 2 concerns this dependent.
        var result = Validator().Validate(
        [
            Basis(1, 1, Person("test:person/anna"), Person("test:person/bob")),
            Basis(2, 1, Person("test:person/anna")),
            DependentWith(1, "test:person/bob", p => p.DependsOn("test:pkg/base", 1, 1)),
        ]);
        Assert.Empty(DependentFindings(result, 1));
    }

    [Fact]
    public void An_existing_defect_of_the_dependent_is_not_blamed_on_the_new_revision()
    {
        // The dependent refers to a person that no revision has. The same reference fails against revision 1, so revision 2 is not the cause.
        var result = Validator().Validate(
        [
            Basis(1, 1, Person("test:person/anna")),
            Basis(2, 1, Person("test:person/anna")),
            Dependent(1, "test:person/nobody"),
        ]);
        Assert.Empty(DependentFindings(result, 1));
        Assert.Contains(Errors(result), e => e.Code == DiagnosticCodes.RefMissing);
    }

    [Fact]
    public void A_dependent_is_not_accused_when_the_new_revision_does_not_declare_compatibility_with_it()
    {
        // Base revision 2 declares nothing (compatible since 2), so dependent revision 1 still resolves to base revision 1 and validates.
        var result = Validator().Validate(
        [
            Basis(1, 1, Person("test:person/anna"), Person("test:person/bob")),
            Basis(2, 2, Person("test:person/anna")),
            Dependent(1, "test:person/bob"),
            Dependent(2, "test:person/anna"),
        ]);
        Assert.Empty(Errors(result));
    }
}
