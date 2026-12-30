using StadensFall.Content.Json;
using StadensFall.Content.Schema;
using StadensFall.Core.Identity;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// Behaviour of the schema layer behind <see cref="ISchemaValidator"/>: the portable subset of content contracts section 6 evaluated by the selected
/// library (Corvus.Text.Json.Validator 5.8.18), diagnostics, offline resolution, the fixed configuration and the lint of the embedded schemas.
/// </summary>
public class SchemaLayerTests
{
    private const string DefsId = "urn:stadensfall:content:v1:test-defs";
    private const string RootId = "urn:stadensfall:content:v1:test-root";

    private static readonly string[] SchemaTexts =
    [
        """
        {"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"urn:stadensfall:content:v1:test-defs",
         "$defs":{"identifier":{"type":"string","maxLength":128,"x-sf-type":"identifier",
           "pattern":"^[a-z0-9]+(-[a-z0-9]+)*(\\.[a-z0-9]+(-[a-z0-9]+)*)*:[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*$"}}}
        """,
        """
        {"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"urn:stadensfall:content:v1:test-root",
         "type":"object","additionalProperties":false,"required":["id","kind","revision","rooms"],
         "properties":{
           "id":{"$ref":"urn:stadensfall:content:v1:test-defs#/$defs/identifier","x-sf-ref":["person"]},
           "kind":{"enum":["a","b"]},
           "fixed":{"const":3},
           "revision":{"type":"integer","minimum":1,"maximum":2147483647,"x-sf-type":"revision"},
           "code":{"type":"string","minLength":2,"maxLength":4,"pattern":"^[a-z]+$"},
           "rooms":{"type":"array","minItems":1,"maxItems":3,"uniqueItems":true,"x-sf-array":"set","items":{"type":"string","minLength":1,"maxLength":5}},
           "pair":{"type":"array","prefixItems":[{"type":"string"},{"type":"integer"}],"items":false},
           "shape":{"oneOf":[{"type":"string"},{"type":"integer"}]},
           "type":{"type":"string"}
         }}
        """,
    ];

    private const string Valid = """{"id":"stadensfall:person/x","kind":"a","revision":1,"rooms":["a","b"],"pair":["x",1],"shape":3,"code":"ab"}""";

    private static CorvusSchemaValidator Validator() => new(SchemaCatalogue.FromDocuments(SchemaTexts));

    private static SchemaValidationOutcome Check(string json) => Validator().Validate(RootId, TestSupport.Bytes(json));

    [Fact]
    public void A_valid_instance_is_valid_and_unknown_x_sf_annotations_do_not_fail_validation()
    {
        Assert.True(Check(Valid).IsValid);
    }

    public static TheoryData<string, string, string, string> FailingCases => new()
    {
        { """{"id":"stadensfall:person/x","extra":1,"kind":"a","revision":1,"rooms":["a"]}""", "/extra", "additionalProperties", "extra member" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":1}""", "/rooms", "required", "missing required member" },
        { """{"id":"stadensfall:person/x","kind":"z","revision":1,"rooms":["a"]}""", "/kind", "enum", "value outside the enum" },
        { """{"id":"stadensfall:person/x","kind":"a","fixed":4,"revision":1,"rooms":["a"]}""", "/fixed", "const", "const mismatch" },
        { """{"id":"Stadensfall:person/x","kind":"a","revision":1,"rooms":["a"]}""", "/id", "pattern", "upper case identifier through $ref into $defs" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":1,"rooms":["a"],"code":"abcde"}""", "/code", "maxLength", "maxLength" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":1,"rooms":["a"],"code":"a"}""", "/code", "minLength", "minLength" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":0,"rooms":["a"]}""", "/revision", "minimum", "minimum" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":2147483648,"rooms":["a"]}""", "/revision", "maximum", "maximum" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":"1","rooms":["a"]}""", "/revision", "type", "wrong type" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":1,"rooms":["a","toolong"]}""", "/rooms/1", "maxLength", "bad array item" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":1,"rooms":["a","a"]}""", "/rooms", "uniqueItems", "duplicate items" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":1,"rooms":[]}""", "/rooms", "minItems", "minItems" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":1,"rooms":["a","b","c","d"]}""", "/rooms", "maxItems", "maxItems" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":1,"rooms":["a"],"pair":["x","y"]}""", "/pair/1", "type", "prefixItems type mismatch" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":1,"rooms":["a"],"pair":["x",1,2]}""", "/pair/2", "items", "items false after prefixItems" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":1,"rooms":["a"],"shape":true}""", "/shape", "oneOf", "oneOf with no match" },
        { """{"id":"stadensfall:person/x","kind":"a","revision":1,"rooms":["a"],"type":5}""", "/type", "type", "a property named like a keyword is not mistaken for the keyword" },
    };

    [Theory]
    [MemberData(nameof(FailingCases))]
    public void Each_portable_keyword_failure_is_reported_with_pointer_and_keyword(string json, string pointer, string keyword, string label)
    {
        var outcome = Check(json);
        Assert.False(outcome.IsValid, label);
        Assert.Contains(outcome.Violations, v => v.Pointer == pointer && v.Keyword == keyword);
        Assert.All(outcome.Violations, v => Assert.Contains(v.Keyword, CorvusSchemaValidator.PortableKeywords));
    }

    [Fact]
    public void Type_integer_accepts_1_point_0_in_the_library_so_the_reader_must_enforce_number_tokens()
    {
        // Documents the finding of the dependency register: the schema layer cannot tell 1 from 1.0 (section 5.1).
        var json = Valid.Replace("\"revision\":1", "\"revision\":1.0", StringComparison.Ordinal);
        Assert.True(Check(json).IsValid);
        Assert.True(ContentJsonReader.Read(TestSupport.Bytes(json)).IsSuccess);
        Assert.False(((ContentJsonNumber)TestSupport.Parse(json).Get("revision")!).IsIntegerToken);
    }

    [Fact]
    public void Violations_are_deterministic_sorted_and_free_of_duplicates()
    {
        var json = """{"id":"X","kind":"z","revision":0,"rooms":["a","a"],"extra":1}""";
        var runs = Enumerable.Range(0, 3).Select(_ => Check(json).Violations).ToList();
        Assert.All(runs, run => Assert.Equal(runs[0], run));
        var keys = runs[0].Select(v => (v.Pointer, v.Keyword, v.SchemaLocation)).ToList();
        Assert.Equal(keys.Distinct().Count(), keys.Count);
        Assert.Equal(keys.OrderBy(k => k.Pointer, StringComparer.Ordinal).ThenBy(k => k.Keyword, StringComparer.Ordinal).ThenBy(k => k.SchemaLocation, StringComparer.Ordinal), keys);
    }

    [Fact]
    public void A_catastrophic_pattern_times_out_and_is_reported_as_a_violation_never_as_valid()
    {
        const string id = "urn:stadensfall:content:v1:test-redos";
        var validator = new CorvusSchemaValidator(SchemaCatalogue.FromDocuments(
        [
            """{"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"urn:stadensfall:content:v1:test-redos","type":"string","pattern":"^(a|aa)+\\1$"}""",
        ]));
        var outcome = validator.Validate(id, TestSupport.Bytes("\"" + new string('a', 60) + "b\""));
        Assert.False(outcome.IsValid);
        Assert.Equal("pattern", Assert.Single(outcome.Violations).Keyword);
    }

    [Fact]
    public void A_reference_outside_the_catalogue_is_never_fetched_from_the_file_system_or_network()
    {
        const string id = "urn:stadensfall:content:v1:test-remote";
        var catalogue = SchemaCatalogue.FromDocuments(
        [
            """{"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"urn:stadensfall:content:v1:test-remote","properties":{"x":{"$ref":"https://example.invalid/x.json"}}}""",
        ]);
        var validator = new CorvusSchemaValidator(catalogue);
        Assert.False(validator.AllowsExternalResolution);
        var exception = Assert.Throws<InvalidOperationException>(() => validator.Validate(id, TestSupport.Bytes("{}")));
        Assert.Contains("could not be compiled", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_validator_configuration_is_fixed_to_no_runtime_code_generation_and_no_external_resolution()
    {
        var validator = Validator();
        Assert.Equal("Disabled", validator.CodeGenerationMode);
        Assert.False(validator.AllowsExternalResolution);
    }

    [Fact]
    public void An_unknown_schema_id_is_a_programming_error()
    {
        Assert.Throws<ArgumentException>(() => Validator().Validate("urn:stadensfall:content:v1:nope", TestSupport.Bytes("{}")));
    }

    [Fact]
    public void Invalid_json_given_to_the_library_is_a_violation_and_never_valid()
    {
        var outcome = Check("{");
        Assert.False(outcome.IsValid);
    }

    // ---- embedded schemas (contracts section 1 rule 5 and section 6) -------------------------------------------------

    [Fact]
    public void The_schemas_of_version_1_are_embedded_in_the_assembly_and_match_the_files_in_the_repository()
    {
        var catalogue = SchemaCatalogue.FromEmbedded(1);
        Assert.Equal(
            new[] { SchemaIds.Defs, SchemaIds.Definitions, SchemaIds.Manifest }.Concat(new[] { "campaign_sequence", "mystery", "person", "attribute_vocabulary", "proposition", "narrative_entry", "cover_story", "case_relevance", "information_entry", "evidence_item", "origin_dependency", "case_evaluation", "template" }.Select(k => SchemaIds.ForKind(k))).Order(StringComparer.Ordinal),
            catalogue.Ids.Order(StringComparer.Ordinal));
        foreach (var file in Directory.EnumerateFiles(Path.Combine(TestSupport.RepositoryRoot(), "schemas", "content", "v1"), "*.schema.json"))
        {
            var parsed = TestSupport.Parse(File.ReadAllText(file));
            Assert.True(catalogue.TryGetDocument(parsed.GetString("$id")!, out var embedded));
            Assert.Equal(File.ReadAllBytes(file), embedded.ToArray());
        }
    }

    [Fact]
    public void Embedded_schemas_use_only_the_portable_subset()
    {
        foreach (var (id, schema) in SchemaCatalogue.FromEmbedded(1).Parsed())
        {
            Assert.True(PortableSubsetLint.Check(schema).Count == 0, $"{id}: {string.Join(" ", PortableSubsetLint.Check(schema))}");
        }
    }

    [Fact]
    public void The_lint_rejects_non_portable_keywords_remote_references_and_open_object_schemas()
    {
        var findings = PortableSubsetLint.Check(TestSupport.Parse(
            """
            {"$schema":"https://json-schema.org/draft-07/schema","$id":"urn:other:x",
             "type":"object","properties":{"a":{"$ref":"https://example.com/a.json"},"b":{"if":{},"type":"string"}}}
            """));
        Assert.Contains(findings, f => f.Contains("/$schema", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Contains("/$id", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Contains("no network", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Contains("'if'", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Contains("additionalProperties", StringComparison.Ordinal));
    }

    [Fact]
    public void The_lint_requires_a_scale_for_decimals_and_rejects_decimal_integer_combinations()
    {
        var findings = PortableSubsetLint.Check(TestSupport.Parse(
            """
            {"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"urn:stadensfall:content:v1:lint",
             "$defs":{"a":{"type":"number","x-sf-type":"decimal"},"b":{"type":"integer","x-sf-type":"decimal","x-sf-scale":2}}}
            """));
        Assert.Contains(findings, f => f.Contains("x-sf-scale", StringComparison.Ordinal));
        Assert.Contains(findings, f => f.Contains("type integer", StringComparison.Ordinal));
    }

    [Fact]
    public void The_definition_kinds_of_the_envelope_schema_equal_EntityKindNames_plus_the_non_entity_kinds()
    {
        var definitions = TestSupport.Parse(File.ReadAllText(Path.Combine(TestSupport.RepositoryRoot(), "schemas", "content", "v1", "definitions.schema.json")));
        var kinds = definitions.GetObject("properties")!.GetObject("definitions")!.GetObject("items")!.GetObject("properties")!.GetObject("kind")!
            .GetArray("enum")!.Items.Cast<ContentJsonString>().Select(s => s.Value).Order(StringComparer.Ordinal);
        var expected = EntityKindNames.All.Select(EntityKindNames.ToContentName)
            .Concat(["campaign_sequence", "template", "attribute_vocabulary", "proposition", "narrative_entry", "cover_story", "case_relevance", "information_entry", "evidence_item", "origin_dependency", "case_evaluation"]).Order(StringComparer.Ordinal);
        Assert.Equal(expected, kinds);
    }
}
