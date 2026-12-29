using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;
using StadensFall.Content.Validation;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>The layered content validator: loader, dependency, identity, reference and historical layers (task 2.9).</summary>
public sealed class ContentValidatorTests
{
    // ---- builders ---------------------------------------------------------------------------------------------------------------------

    private static ContentValidator Validator(ValidationProfile profile = ValidationProfile.Development, SchemaCatalogue? catalogue = null)
    {
        var effective = catalogue ?? SchemaCatalogue.FromEmbedded(1);
        return new ContentValidator(TestSupport.Engine(), new CorvusSchemaValidator(effective), NodaTimeCivilTimeRules.Instance, profile, effective);
    }

    private static string Raw(string definition) => "{\"definitions\":[" + definition + "]}";

    private static InMemoryPackageSource Mystery(string package, string mystery, int revision, string? start, string? deadline, string extra = "")
    {
        var members = new List<string> { $"\"id\":\"{mystery}\"", "\"kind\":\"mystery\"" };
        if (start is not null)
        {
            members.Add($"\"start\":\"{start}\"");
        }

        if (deadline is not null)
        {
            members.Add($"\"deadline\":\"{deadline}\"");
        }

        if (extra.Length > 0)
        {
            members.Add(extra);
        }

        return new TestPackage(package, PackageType.Mystery, revision).WithRawDefinitions(Raw("{" + string.Join(",", members) + "}")).Build().Source;
    }

    private sealed record Entry(string Mystery, string Package, params int[] Revisions);

    private static InMemoryPackageSource Campaign(int revision, int compatibleSince, params Entry[] entries) =>
        Campaign("test:pkg/campaign", revision, compatibleSince, entries);

    private static InMemoryPackageSource Campaign(string package, int revision, int compatibleSince, params Entry[] entries)
    {
        var list = string.Join(",", entries.Select(e => $"{{\"mystery\":\"{e.Mystery}\",\"package\":\"{e.Package}\",\"supported_revisions\":[{string.Join(",", e.Revisions)}]}}"));
        return new TestPackage(package, PackageType.Campaign, revision, compatibleSince)
            .WithRawDefinitions(Raw($"{{\"entries\":[{list}],\"id\":\"test:campaign/official\",\"kind\":\"campaign_sequence\"}}"))
            .Build().Source;
    }

    private static List<Diagnostic> Errors(ContentValidationResult result) => result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    private static IEnumerable<string> ErrorCodes(ContentValidationResult result) => Errors(result).Select(d => d.Code);

    private const string Case1Start = "2031-01-15T08:00:00+01:00";
    private const string Case1Deadline = "2031-02-15T08:00:00+01:00";
    private const string Case2Start = "2031-03-15T08:00:00+01:00";
    private const string Case2Deadline = "2031-04-15T08:00:00+02:00";

    private static InMemoryPackageSource Case1(int revision = 1, string start = Case1Start, string deadline = Case1Deadline) =>
        Mystery("test:pkg/case-001", "test:mystery/case-001", revision, start, deadline);

    private static InMemoryPackageSource Case2(int revision = 1, string start = Case2Start, string deadline = Case2Deadline) =>
        Mystery("test:pkg/case-002", "test:mystery/case-002", revision, start, deadline);

    private static Entry E1(params int[] revisions) => new("test:mystery/case-001", "test:pkg/case-001", revisions);

    private static Entry E2(params int[] revisions) => new("test:mystery/case-002", "test:pkg/case-002", revisions);

    // ---- chronology (R20, contracts 8.4) ---------------------------------------------------------------------------------------------------

    [Fact]
    public void A_valid_sequence_has_no_errors()
    {
        var result = Validator().Validate([Case1(), Case2(), Campaign(1, 1, E1(1), E2(1))]);
        Assert.Empty(Errors(result));
        Assert.Equal(3, result.Candidates.Count);
        Assert.Equal(3, result.UsablePackages.Count);
    }

    [Fact]
    public void The_order_is_the_position_in_the_sequence_and_never_the_identifiers_or_the_install_order()
    {
        // The ids sort in the opposite order of the cases. The sequence is the only owner of order.
        var first = Mystery("test:pkg/zzz", "test:mystery/zzz", 1, Case1Start, Case1Deadline);
        var second = Mystery("test:pkg/aaa", "test:mystery/aaa", 1, Case2Start, Case2Deadline);
        var campaign = Campaign(1, 1, new Entry("test:mystery/zzz", "test:pkg/zzz", 1), new Entry("test:mystery/aaa", "test:pkg/aaa", 1));
        Assert.Empty(Errors(Validator().Validate([second, campaign, first])));

        var swapped = Campaign(1, 1, new Entry("test:mystery/aaa", "test:pkg/aaa", 1), new Entry("test:mystery/zzz", "test:pkg/zzz", 1));
        Assert.Contains(DiagnosticCodes.HistSuccessorNotAfterPredecessor, ErrorCodes(Validator().Validate([first, second, swapped])));
    }

    [Fact]
    public void A_successor_that_starts_exactly_at_the_predecessor_deadline_is_rejected_and_one_millisecond_later_is_not()
    {
        var equal = Validator().Validate([Case1(), Case2(start: Case1Deadline), Campaign(1, 1, E1(1), E2(1))]);
        var error = Assert.Single(Errors(equal), d => d.Code == DiagnosticCodes.HistSuccessorNotAfterPredecessor);
        Assert.Contains("case-001", error.Message, StringComparison.Ordinal);
        Assert.Contains("case-002", error.Message, StringComparison.Ordinal);
        Assert.Single(error.Related);

        // No global minimum margin (R20.4): one millisecond is enough.
        var later = Validator().Validate([Case1(), Case2(start: "2031-02-15T08:00:00.001+01:00"), Campaign(1, 1, E1(1), E2(1))]);
        Assert.Empty(Errors(later));
    }

    [Fact]
    public void The_successor_rule_holds_across_every_supported_predecessor_revision()
    {
        // Revision 1 of case 1 ends before case 2 starts. Revision 2 ends after it. Both are supported.
        var result = Validator().Validate(
        [
            Case1(1),
            Case1(2, deadline: "2031-03-20T08:00:00+01:00"),
            Case2(),
            Campaign(1, 1, E1(1, 2), E2(1)),
        ]);
        var error = Assert.Single(Errors(result), d => d.Code == DiagnosticCodes.HistSuccessorNotAfterPredecessor);
        Assert.Contains("revision 2", error.Message, StringComparison.Ordinal);

        // Supporting only revision 1 is fine.
        Assert.Empty(Errors(Validator().Validate([Case1(1), Case1(2, deadline: "2031-03-20T08:00:00+01:00"), Case2(), Campaign(1, 1, E1(1), E2(1))])));
    }

    [Fact]
    public void The_successor_rule_also_holds_across_every_supported_successor_revision()
    {
        var result = Validator().Validate([Case1(), Case2(1), Case2(2, start: "2031-02-01T08:00:00+01:00"), Campaign(1, 1, E1(1), E2(1, 2))]);
        Assert.Contains(DiagnosticCodes.HistSuccessorNotAfterPredecessor, ErrorCodes(result));
    }

    [Fact]
    public void A_deadline_not_after_the_start_is_HIST_002_and_a_missing_window_is_HIST_001()
    {
        Assert.Contains(DiagnosticCodes.HistDeadlineNotAfterStart, ErrorCodes(Validator().Validate([Case1(deadline: Case1Start)])));
        Assert.Contains(DiagnosticCodes.HistDeadlineNotAfterStart, ErrorCodes(Validator().Validate([Case1(deadline: "2031-01-01T08:00:00+01:00")])));
        var missing = Validator().Validate([Mystery("test:pkg/case-001", "test:mystery/case-001", 1, Case1Start, null)]);
        var error = Assert.Single(Errors(missing));
        Assert.Equal(DiagnosticCodes.HistMissingWindow, error.Code);
        Assert.Equal("/definitions/0/deadline", error.Subject.Pointer);
    }

    [Fact]
    public void An_instant_without_an_offset_is_reported_by_the_annotation_check_with_its_pointer()
    {
        var result = Validator().Validate([Case1(start: "2031-01-15T08:00:00")]);
        var error = Assert.Single(Errors(result), d => d.Code == DiagnosticCodes.SchemaInvalidTime);
        Assert.Equal("/definitions/0/start", error.Subject.Pointer);
        Assert.Equal("test:pkg/case-001", error.Subject.PackageId);
        Assert.Equal("test:mystery/case-001", error.Subject.EntityId);
    }

    [Fact]
    public void A_mystery_has_no_order_member()
    {
        var source = Mystery("test:pkg/case-001", "test:mystery/case-001", 1, Case1Start, Case1Deadline, "\"order\":1");
        var error = Assert.Single(Errors(Validator().Validate([source])));
        Assert.Equal(DiagnosticCodes.SchemaNullOrUnknownMember, error.Code);
        Assert.Equal("/definitions/0/order", error.Subject.Pointer);
    }

    // ---- sequence shape (8.3, 8.4) -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_sequence_entry_that_does_not_resolve_is_reported_with_the_right_code()
    {
        var unknownMystery = Campaign(1, 1, new Entry("test:mystery/other", "test:pkg/case-001", 1));
        Assert.Contains(DiagnosticCodes.HistInvalidSequence, ErrorCodes(Validator().Validate([Case1(), unknownMystery])));

        var notInstalledRevision = Campaign(1, 1, E1(1, 2));
        Assert.Contains(DiagnosticCodes.DepRevisionUnavailable, ErrorCodes(Validator().Validate([Case1(), notInstalledRevision])));

        var emptyEntries = Campaign(1, 1);
        Assert.Contains(DiagnosticCodes.HistInvalidSequence, ErrorCodes(Validator().Validate([emptyEntries])));

        var wrongType = Campaign(1, 1, new Entry("test:mystery/x", "test:pkg/campaign", 1));
        Assert.Contains(DiagnosticCodes.HistInvalidSequence, ErrorCodes(Validator().Validate([wrongType])));
    }

    [Fact]
    public void A_mystery_or_package_in_two_entries_and_a_repeated_or_unordered_revision_are_reported()
    {
        Assert.Contains(DiagnosticCodes.HistDuplicateOrUnlistedEntry, ErrorCodes(Validator().Validate([Case1(), Campaign(1, 1, E1(1), E1(1))])));
        Assert.Contains(DiagnosticCodes.HistDuplicateOrUnlistedEntry, ErrorCodes(Validator().Validate([Case1(), Campaign(1, 1, E1(1, 1))])));
        Assert.Contains(DiagnosticCodes.HistInvalidSequence, ErrorCodes(Validator().Validate([Case1(), Case1(2), Campaign(1, 1, E1(2, 1))])));
    }

    [Fact]
    public void An_installed_mystery_that_the_sequence_does_not_name_is_a_warning()
    {
        var result = Validator().Validate([Case1(), Case2(), Campaign(1, 1, E1(1))]);
        Assert.Empty(Errors(result));
        var warning = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.HistDuplicateOrUnlistedEntry);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal("test:mystery/case-002", warning.Subject.EntityId);
    }

    [Fact]
    public void Two_campaign_packages_are_a_second_sequence()
    {
        var other = Campaign("test:pkg/other-campaign", 1, 1, E1(1));
        Assert.Contains(DiagnosticCodes.HistInvalidSequence, ErrorCodes(Validator().Validate([Case1(), Campaign(1, 1, E1(1)), other])));
    }

    [Fact]
    public void A_later_sequence_revision_may_only_append_and_keep_every_supported_revision()
    {
        var baseline = Campaign(1, 1, E1(1), E2(1));
        var appended = Campaign(2, 1, E1(1), E2(1), new Entry("test:mystery/case-003", "test:pkg/case-003", 1));
        var case3 = Mystery("test:pkg/case-003", "test:mystery/case-003", 1, "2031-05-15T08:00:00+02:00", "2031-06-15T08:00:00+02:00");
        Assert.Empty(Errors(Validator().Validate([Case1(), Case2(), case3, baseline, appended])));

        var replaced = Campaign(2, 1, E2(1), E1(1));
        Assert.Contains(DiagnosticCodes.HistSequenceNotAppendOnly, ErrorCodes(Validator().Validate([Case1(), Case2(), baseline, replaced])));

        var removed = Campaign(2, 1, E1(1));
        Assert.Contains(DiagnosticCodes.HistSequenceNotAppendOnly, ErrorCodes(Validator().Validate([Case1(), Case2(), baseline, removed])));

        var wider = Campaign(1, 1, E1(1, 2), E2(1));
        var narrower = Campaign(2, 1, E1(2), E2(1));
        var shrunk = Validator().Validate([Case1(1), Case1(2, deadline: "2031-02-20T08:00:00+01:00"), Case2(), wider, narrower]);
        Assert.Contains(DiagnosticCodes.HistSupportedRevisionsShrank, ErrorCodes(shrunk));
    }

    [Fact]
    public void A_sequence_revision_that_declares_no_compatibility_is_not_compared_with_the_earlier_one()
    {
        var baseline = Campaign(1, 1, E1(1), E2(1));
        var incompatible = Campaign(2, 2, E2(1), E1(1));
        Assert.DoesNotContain(DiagnosticCodes.HistSequenceNotAppendOnly, ErrorCodes(Validator().Validate([Case1(), Case2(), baseline, incompatible])));
    }

    // ---- determinism and layering ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_result_does_not_depend_on_the_order_of_the_sources()
    {
        InMemoryPackageSource[] Build() => [Case1(1), Case1(2, deadline: "2031-03-20T08:00:00+01:00"), Case2(), Campaign(1, 1, E1(1, 2), E2(1))];
        var forward = Validator().Validate(Build());
        var backward = Validator().Validate(Enumerable.Reverse(Build()));
        Assert.Equal(forward.Diagnostics.Select(d => (d.Code, d.Message, d.Subject)), backward.Diagnostics.Select(d => (d.Code, d.Message, d.Subject)));
    }

    [Fact]
    public void A_package_that_does_not_load_is_reported_and_the_others_are_still_checked()
    {
        var broken = new InMemoryPackageSource().Add("manifest.json", "{ not json");
        var result = Validator().Validate([broken, Case1(deadline: Case1Start)]);
        Assert.Contains(DiagnosticCodes.FileSyntax, ErrorCodes(result));
        Assert.Contains(DiagnosticCodes.HistDeadlineNotAfterStart, ErrorCodes(result));
        Assert.Single(result.Candidates);
        Assert.Empty(result.UsablePackages); // the valid package is inert candidate data while the installed set has an error
    }

    [Fact]
    public void Discovery_finds_package_roots_below_a_content_directory()
    {
        var root = new InMemoryPackageSource();
        foreach (var (directory, source) in new[] { ("mysteries/one", Case1()), ("mysteries/two", Case2()), ("campaign", Campaign(1, 1, E1(1), E2(1))) })
        {
            foreach (var entry in source.ListFiles())
            {
                root.Add(directory + "/" + entry.Path, source.ReadFile(entry.Path, long.MaxValue));
            }
        }

        root.Add("README.md", "text");
        var result = Validator().ValidateContentRoot(root);
        Assert.Empty(Errors(result));
        Assert.Equal(3, result.Candidates.Count);
        Assert.Empty(Errors(Validator().ValidateContentRoot(new InMemoryPackageSource().Add("README.md", "no packages"))));
    }

    // ---- kind schema of the sequence -------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_campaign_sequence_schema_is_closed()
    {
        var source = new TestPackage("test:pkg/campaign", PackageType.Campaign)
            .WithRawDefinitions(Raw("{\"entries\":[{\"extra\":1,\"mystery\":\"test:mystery/a\",\"package\":\"test:pkg/a\",\"supported_revisions\":[1]}],\"id\":\"test:campaign/official\",\"kind\":\"campaign_sequence\"}"))
            .Build().Source;
        var result = TestSupport.Loader().Load(source);
        Assert.Null(result.Package);
        var error = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.SchemaNullOrUnknownMember);
        Assert.Equal("/definitions/0/entries/0/extra", error.Subject.Pointer);
    }

    // ---- identifiers and references ------------------------------------------------------------------------------------------------------------------

    private const string HouseholdKindSchema = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "$id": "urn:stadensfall:content:v1:kind:household",
          "type": "object",
          "additionalProperties": true,
          "properties": {
            "head": { "type": "string", "x-sf-ref": ["person"] },
            "members": { "type": "array", "items": { "type": "string", "x-sf-ref": ["person"] } },
            "home": { "type": "string", "x-sf-ref": ["premises"] },
            "landlord": { "type": "string", "x-sf-ref": ["person"] },
            "owner": { "type": "object", "x-sf-ref": ["person", "business"], "properties": { "kind": { "type": "string" }, "id": { "type": "string" } } },
            "manifest": { "type": "string", "x-sf-type": "resource_path" },
            "package": { "type": "string", "x-sf-ref": ["package"] }
          }
        }
        """;

    private static ContentValidator WithHousehold(ValidationProfile profile = ValidationProfile.Development) =>
        Validator(profile, SchemaCatalogue.FromEmbedded(1).Combine(SchemaCatalogue.FromDocuments([HouseholdKindSchema])));

    private static InMemoryPackageSource Town(string package, string definitions, int revision = 1, params string[] dependsOn)
    {
        var builder = new TestPackage(package, PackageType.TownBase, revision).WithRawDefinitions(definitions);
        foreach (var dependency in dependsOn)
        {
            builder.DependsOn(dependency, 1);
        }

        return builder.Build().Source;
    }

    private static string Person(string id) => $"{{\"id\":\"{id}\",\"kind\":\"person\",{TestSupport.PersonMembersJson}}}";

    private static string Household(string id, string members) => $"{{\"id\":\"{id}\",\"kind\":\"household\",{members}}}";

    [Fact]
    public void A_reference_resolves_to_a_definition_of_an_allowed_kind_in_the_dependency_closure()
    {
        var basePackage = Town("test:pkg/base", Raw(Person("test:person/anna") + "," + "{\"id\":\"test:premises/home\",\"kind\":\"premises\"}"));
        var extension = Town("test:pkg/ext", Raw(Household("test:household/h", "\"head\":\"test:person/anna\",\"home\":\"test:premises/home\"")), 1, "test:pkg/base");
        Assert.Empty(Errors(WithHousehold().Validate([extension, basePackage])));
    }

    [Fact]
    public void A_missing_reference_is_SFC_REF_001_and_a_reference_of_the_wrong_kind_is_SFC_REF_002()
    {
        var basePackage = Town("test:pkg/base", Raw(Person("test:person/anna")));
        var missing = Town("test:pkg/ext", Raw(Household("test:household/h", "\"head\":\"test:person/nobody\"")), 1, "test:pkg/base");
        var error = Assert.Single(Errors(WithHousehold().Validate([basePackage, missing])));
        Assert.Equal(DiagnosticCodes.RefMissing, error.Code);
        Assert.Equal("/definitions/0/head", error.Subject.Pointer);

        var wrong = Town("test:pkg/ext", Raw(Household("test:household/h", "\"home\":\"test:person/anna\"")), 1, "test:pkg/base");
        Assert.Equal(DiagnosticCodes.RefWrongKind, Assert.Single(Errors(WithHousehold().Validate([basePackage, wrong]))).Code);
    }

    [Fact]
    public void A_target_outside_the_dependency_closure_does_not_resolve_even_when_it_is_installed()
    {
        var basePackage = Town("test:pkg/base", Raw(Person("test:person/anna")));
        var unrelated = Town("test:pkg/ext", Raw(Household("test:household/h", "\"head\":\"test:person/anna\"")));
        var error = Assert.Single(Errors(WithHousehold().Validate([basePackage, unrelated])));
        Assert.Equal(DiagnosticCodes.RefMissing, error.Code);
        Assert.Contains("closure", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_reference_that_is_missing_because_a_dependency_was_rejected_says_so_and_relates_the_dependency_entry()
    {
        // base defines anna twice, so it does not load (SFC-REF-004); ext declares it as a dependency and refers to anna.
        var rejected = Town("test:pkg/base", Raw(Person("test:person/anna") + "," + Person("test:person/anna")));
        var ext = Town("test:pkg/ext", Raw(Household("test:household/h", "\"head\":\"test:person/anna\"")), 1, "test:pkg/base");
        var errors = Errors(WithHousehold().Validate([rejected, ext]));

        Assert.Single(errors, e => e.Code == DiagnosticCodes.RefDuplicateDefinition);
        Assert.Single(errors, e => e.Code == DiagnosticCodes.DepMissing);
        var missing = Assert.Single(errors, e => e.Code == DiagnosticCodes.RefMissing);
        Assert.Equal("test:pkg/ext", missing.Subject.PackageId);
        Assert.Equal("/definitions/0/head", missing.Subject.Pointer);
        Assert.Equal(
            "The reference 'test:person/anna' resolves to no definition of kind person in the dependency closure of 'test:pkg/ext'. Dependency 'test:pkg/base' was rejected (see SFC-DEP-001 and the load errors of that package), which may be why the reference cannot be resolved. Fix the dependency and run validation again.",
            missing.Message);
        var related = Assert.Single(missing.Related);
        Assert.Equal("rejected_dependency", related.Role);
        Assert.Equal("test:pkg/ext", related.Location.PackageId);
        Assert.Equal("manifest.json", related.Location.File);
        Assert.Equal("/dependencies/0", related.Location.Pointer);
    }

    [Fact]
    public void A_reference_that_is_missing_because_a_dependency_is_not_installed_says_so_with_its_own_role()
    {
        var ext = Town("test:pkg/ext", Raw(Household("test:household/h", "\"head\":\"test:person/anna\"")), 1, "test:pkg/base");
        var errors = Errors(WithHousehold().Validate([ext]));
        var missing = Assert.Single(errors, e => e.Code == DiagnosticCodes.RefMissing);
        Assert.Contains("Dependency 'test:pkg/base' is not installed (see SFC-DEP-001), which may be why the reference cannot be resolved. Install or fix the dependency and run validation again.", missing.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("rejected", missing.Message, StringComparison.Ordinal);
        Assert.Equal("missing_dependency", Assert.Single(missing.Related).Role);
    }

    [Fact]
    public void An_ordinary_unresolved_reference_keeps_the_ordinary_wording_without_a_dependency_relation()
    {
        var basePackage = Town("test:pkg/base", Raw(Person("test:person/anna")));
        var ext = Town("test:pkg/ext", Raw(Household("test:household/h", "\"head\":\"test:person/nobody\"")), 1, "test:pkg/base");
        var missing = Assert.Single(Errors(WithHousehold().Validate([basePackage, ext])), e => e.Code == DiagnosticCodes.RefMissing);
        Assert.Equal("The reference 'test:person/nobody' resolves to no definition of kind person in the dependency closure of 'test:pkg/ext'.", missing.Message);
        Assert.Empty(missing.Related);
    }

    [Fact]
    public void A_reference_inside_an_array_is_checked_and_an_absent_optional_reference_is_information()
    {
        var basePackage = Town("test:pkg/base", Raw(Person("test:person/anna")));
        var ext = Town("test:pkg/ext", Raw(Household("test:household/h", "\"members\":[\"test:person/anna\",\"test:person/ghost\"]")), 1, "test:pkg/base");
        var result = WithHousehold().Validate([basePackage, ext]);
        var error = Assert.Single(Errors(result));
        Assert.Equal("/definitions/0/members/1", error.Subject.Pointer);
        var info = result.Diagnostics.Where(d => d.Code == DiagnosticCodes.RefOptionalAbsent).ToList();
        Assert.NotEmpty(info);
        Assert.All(info, d => Assert.Equal(DiagnosticSeverity.Info, d.Severity));
        Assert.Contains(info, d => d.Subject.Pointer == "/definitions/0/landlord");
    }

    [Fact]
    public void A_typed_reference_object_must_name_the_kind_of_its_target()
    {
        var basePackage = Town("test:pkg/base", Raw(Person("test:person/anna")));
        string Owner(string kind) => Raw(Household("test:household/h", $"\"owner\":{{\"id\":\"test:person/anna\",\"kind\":\"{kind}\"}}"));
        Assert.Empty(Errors(WithHousehold().Validate([basePackage, Town("test:pkg/ext", Owner("person"), 1, "test:pkg/base")])));
        Assert.Contains(DiagnosticCodes.RefWrongKind, ErrorCodes(WithHousehold().Validate([basePackage, Town("test:pkg/ext", Owner("business"), 1, "test:pkg/base")])));
        Assert.Contains(DiagnosticCodes.RefWrongKind, ErrorCodes(WithHousehold().Validate([basePackage, Town("test:pkg/ext", Owner("household"), 1, "test:pkg/base")])));
    }

    [Fact]
    public void A_reference_to_a_package_resolves_to_a_package_of_the_closure()
    {
        var basePackage = Town("test:pkg/base", Raw(Person("test:person/anna")));
        string Pkg(string target) => Raw(Household("test:household/h", $"\"package\":\"{target}\""));
        Assert.Empty(Errors(WithHousehold().Validate([basePackage, Town("test:pkg/ext", Pkg("test:pkg/base"), 1, "test:pkg/base")])));
        Assert.Contains(DiagnosticCodes.RefMissing, ErrorCodes(WithHousehold().Validate([basePackage, Town("test:pkg/ext", Pkg("test:pkg/base"))])));
    }

    [Fact]
    public void A_generated_identity_and_an_invalid_identifier_in_a_reference_are_reported()
    {
        var gen = Raw(Household("test:household/h", "\"head\":\"gen:0123456789abcdef0123456789abcdef:1\""));
        Assert.Contains(DiagnosticCodes.RefGeneratedIdentity, ErrorCodes(WithHousehold().Validate([Town("test:pkg/ext", gen)])));
        var bad = Raw(Household("test:household/h", "\"head\":\"Not An Id\""));
        Assert.Contains(DiagnosticCodes.SchemaInvalidIdentifier, ErrorCodes(WithHousehold().Validate([Town("test:pkg/ext", bad)])));
    }

    [Fact]
    public void A_generated_identity_as_a_definition_id_is_SFC_REF_006()
    {
        var source = Town("test:pkg/base", Raw("{\"id\":\"gen:0123456789abcdef0123456789abcdef:7\",\"kind\":\"person\"," + TestSupport.PersonMembersJson + "}"));
        Assert.Contains(DiagnosticCodes.RefGeneratedIdentity, ErrorCodes(Validator().Validate([source])));
    }

    [Fact]
    public void An_identifier_defined_in_two_packages_without_a_merge_rule_names_both_definitions()
    {
        var a = Town("test:pkg/a", Raw(Person("test:person/anna")));
        var b = Town("test:pkg/b", Raw(Person("test:person/anna")));
        var error = Assert.Single(Errors(Validator().Validate([a, b])), d => d.Code == DiagnosticCodes.RefDuplicateDefinition);
        Assert.Single(error.Related);
        Assert.NotEqual(error.Subject.PackageId, error.Related[0].Location.PackageId);
    }

    // ---- SFC-REF-003: a reference to an identifier that is defined more than once (Owner decision of task 2.10, contracts 3.2) ----------------------------------

    private static string AnnaReferences => Raw(Household("test:household/h", "\"head\":\"test:person/anna\",\"members\":[\"test:person/anna\"],\"owner\":{\"kind\":\"person\",\"id\":\"test:person/anna\"}"));

    [Fact]
    public void A_reference_to_an_identifier_defined_twice_is_ambiguous_once_per_reference_and_is_never_reported_as_missing()
    {
        var a = Town("test:pkg/a", Raw(Person("test:person/anna")));
        var b = Town("test:pkg/b", Raw(Person("test:person/anna")));
        var ext = Town("test:pkg/ext", AnnaReferences, 1, "test:pkg/a", "test:pkg/b");
        var errors = Errors(WithHousehold().Validate([a, b, ext]));

        // The duplicate definitions are reported once, as before.
        Assert.Single(errors, d => d.Code == DiagnosticCodes.RefDuplicateDefinition);

        // Every one of the three references (a string, an array item and a typed object) is ambiguous exactly once, names the reference and both definitions.
        var ambiguous = errors.Where(d => d.Code == DiagnosticCodes.RefAmbiguous).ToList();
        Assert.Equal(["/definitions/0/head", "/definitions/0/members/0", "/definitions/0/owner/id"], ambiguous.Select(d => d.Subject.Pointer).Order(StringComparer.Ordinal));
        Assert.All(ambiguous, d =>
        {
            Assert.Equal("test:pkg/ext", d.Subject.PackageId);
            Assert.Contains("test:person/anna", d.Message, StringComparison.Ordinal);
            Assert.Equal(["test:pkg/a", "test:pkg/b"], d.Related.Select(r => r.Location.PackageId).Order(StringComparer.Ordinal));
            Assert.All(d.Related, r => Assert.Equal("conflicting_definition", r.Role));
        });

        Assert.DoesNotContain(errors, d => d.Code == DiagnosticCodes.RefMissing);
        Assert.Equal(4, errors.Count);
    }

    [Fact]
    public void An_ambiguous_reference_is_independent_of_the_order_in_which_the_packages_are_installed()
    {
        var a = Town("test:pkg/a", Raw(Person("test:person/anna")));
        var b = Town("test:pkg/b", Raw(Person("test:person/anna")));
        var ext = Town("test:pkg/ext", AnnaReferences, 1, "test:pkg/a", "test:pkg/b");
        string Fingerprint(IEnumerable<InMemoryPackageSource> sources) =>
            string.Join(";", Errors(WithHousehold().Validate(sources)).Select(d => $"{d.Code}@{d.Subject.PackageId}{d.Subject.Pointer}:{string.Join(",", d.Related.Select(r => r.Location.PackageId).Order(StringComparer.Ordinal))}").Order(StringComparer.Ordinal));
        Assert.Equal(Fingerprint([a, b, ext]), Fingerprint([ext, b, a]));
        // Swapping which package holds which definition (here the same text) changes nothing either.
        Assert.Equal(Fingerprint([a, b, ext]), Fingerprint([b, a, ext]));
    }

    [Fact]
    public void A_contested_identifier_that_no_definition_in_the_closure_defines_is_still_a_missing_reference()
    {
        // ext depends on neither package that defines anna, so the reference does not resolve inside its closure: SFC-REF-001 as for any target outside it.
        var a = Town("test:pkg/a", Raw(Person("test:person/anna")));
        var b = Town("test:pkg/b", Raw(Person("test:person/anna")));
        var ext = Town("test:pkg/ext", Raw(Household("test:household/h", "\"head\":\"test:person/anna\"")));
        var errors = Errors(WithHousehold().Validate([a, b, ext]));
        Assert.Single(errors, d => d.Code == DiagnosticCodes.RefMissing);
        Assert.DoesNotContain(errors, d => d.Code == DiagnosticCodes.RefAmbiguous);
    }

    [Fact]
    public void A_resolvable_reference_is_not_ambiguous_and_the_other_identifier_still_resolves()
    {
        var a = Town("test:pkg/a", Raw(Person("test:person/anna") + "," + Person("test:person/bob")));
        var b = Town("test:pkg/b", Raw(Person("test:person/anna")));
        var ext = Town("test:pkg/ext", Raw(Household("test:household/h", "\"head\":\"test:person/bob\"")), 1, "test:pkg/a", "test:pkg/b");
        var errors = Errors(WithHousehold().Validate([a, b, ext]));
        Assert.Equal([DiagnosticCodes.RefDuplicateDefinition], errors.Select(d => d.Code));
    }

    [Fact]
    public void A_resource_path_field_must_name_a_resource_of_the_package()
    {
        string Text(string path) => Raw(Household("test:household/h", $"\"manifest\":\"{path}\""));
        var present = new TestPackage("test:pkg/base").WithRawDefinitions(Text("resources/a.txt")).Resource("resources/a.txt", "text\n").Build().Source;
        Assert.Empty(Errors(WithHousehold().Validate([present])));
        var absent = new TestPackage("test:pkg/base").WithRawDefinitions(Text("resources/b.txt")).Resource("resources/a.txt", "text\n").Build().Source;
        Assert.Contains(DiagnosticCodes.FileMissingOrUnlisted, ErrorCodes(WithHousehold().Validate([absent])));
    }

    // ---- the content tool (verify.ps1 runs it) ---------------------------------------------------------------------------------------------------------

    private static (int Code, string Output, string Error) RunTool(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = StadensFall.ContentTool.ContentToolCli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private static string WriteTemp(Action<string> fill)
    {
        var root = Path.Combine(Path.GetTempPath(), "stadensfall-validate-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        fill(root);
        return root;
    }

    private static void Write(string root, string directory, InMemoryPackageSource source)
    {
        foreach (var entry in source.ListFiles())
        {
            var full = Path.Combine(root, directory, entry.Path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, source.ReadFile(entry.Path, long.MaxValue));
        }
    }

    [Fact]
    public void The_tool_validates_a_content_directory_and_exits_with_the_result()
    {
        var empty = WriteTemp(root => File.WriteAllText(Path.Combine(root, "README.md"), "no packages"));
        var good = WriteTemp(root =>
        {
            Write(root, "mysteries/one", Case1());
            Write(root, "mysteries/two", Case2());
            Write(root, "campaign", Campaign(1, 1, E1(1), E2(1)));
        });
        var bad = WriteTemp(root =>
        {
            Write(root, "mysteries/one", Case1(deadline: Case1Start));
        });
        try
        {
            Assert.Equal(0, RunTool("validate", empty).Code);
            var accepted = RunTool("validate", good);
            Assert.Equal(0, accepted.Code);
            Assert.Contains("3 candidate package(s) parsed, 3 usable package(s)", accepted.Output, StringComparison.Ordinal);
            var rejected = RunTool("validate", bad);
            Assert.Equal(1, rejected.Code);
            Assert.Contains(DiagnosticCodes.HistDeadlineNotAfterStart, rejected.Error, StringComparison.Ordinal);
            Assert.Equal(2, RunTool("validate", Path.Combine(empty, "missing")).Code);
            Assert.Equal(2, RunTool("validate").Code);
        }
        finally
        {
            foreach (var directory in new[] { empty, good, bad })
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    // ---- release profile (contracts 3.1) -----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Reserved_namespaces_are_rejected_in_the_release_profile_only()
    {
        InMemoryPackageSource Source(string ns) => new TestPackage($"{ns}:pkg/base").Defines("person", $"{ns}:person/anna").Build().Source;
        foreach (var ns in new[] { "test", "test.fixture", "engine", "core", "system" })
        {
            Assert.DoesNotContain(DiagnosticCodes.RefReservedNamespace, ErrorCodes(Validator().Validate([Source(ns)])));
            var release = Validator(ValidationProfile.Release).Validate([Source(ns)]);
            Assert.Equal(2, release.Diagnostics.Count(d => d.Code == DiagnosticCodes.RefReservedNamespace));
        }

        Assert.DoesNotContain(DiagnosticCodes.RefReservedNamespace, ErrorCodes(Validator(ValidationProfile.Release).Validate([Source("acme")])));
        Assert.DoesNotContain(DiagnosticCodes.RefReservedNamespace, ErrorCodes(Validator(ValidationProfile.Release).Validate([Source("stadensfall")])));
    }
}
