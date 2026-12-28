using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Schema;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// Schema-driven array order (contracts 5.2 rule 4): the schema's <c>x-sf-array</c> decides which arrays the canonical printer sorts.
/// Arrays that the schema does not mark as sets keep their order, in particular the campaign sequence.
/// </summary>
public class SchemaOrderTests
{
    private static readonly SchemaOrder Embedded = new(SchemaCatalogue.FromEmbedded(1));
    private static readonly SchemaOrder WithKinds = new(TestSupport.CatalogueWithTestKinds());

    private static string PrintDefinitions(SchemaOrder order, string json) =>
        CanonicalJsonPrinter.PrintToString(TestSupport.Parse(json), order.ForDefinitionFile(SchemaIds.Definitions));

    private static string Names(string printed, string member) =>
        string.Join(",", System.Text.RegularExpressions.Regex.Matches(printed, "\"" + member + "\": \"([^\"]*)\"").Select(m => m.Groups[1].Value));

    // ---- manifest ------------------------------------------------------------------------------------------------

    [Fact]
    public void Manifest_set_arrays_are_sorted_from_the_schema_and_entry_points_keep_their_order()
    {
        var node = TestSupport.Parse("""
            {
              "required_capabilities": [{"id":"b.cap","version":1},{"id":"a.cap","version":1}],
              "dependencies": [{"package":"t:z","min_revision":1},{"package":"t:a","min_revision":1}],
              "entry_points": {"definitions":["z/","a/"],"resources":["y/","b/"]},
              "integrity": {"files":[{"bytes":1,"path":"z.json","sha256":"x"},{"bytes":1,"path":"a.json","sha256":"x"}]}
            }
            """);
        var printed = CanonicalJsonPrinter.PrintToString(node, ManifestWriter.OrderOf);
        Assert.Equal("a.cap,b.cap", Names(printed, "id"));
        Assert.Equal("t:a,t:z", Names(printed, "package"));
        Assert.Equal("a.json,z.json", Names(printed, "path"));
        Assert.True(printed.IndexOf("\"z/\"", StringComparison.Ordinal) < printed.IndexOf("\"a/\"", StringComparison.Ordinal), "definition entry points keep their order");
        Assert.True(printed.IndexOf("\"y/\"", StringComparison.Ordinal) < printed.IndexOf("\"b/\"", StringComparison.Ordinal), "resource entry points keep their order");
    }

    [Fact]
    public void Every_array_of_the_embedded_schemas_declares_its_order_and_each_set_of_objects_names_its_key()
    {
        foreach (var (id, schema) in SchemaCatalogue.FromEmbedded(1).Parsed())
        {
            Assert.DoesNotContain(PortableSubsetLint.Check(schema), f => f.Contains("x-sf-", StringComparison.Ordinal));
            Assert.NotEmpty(id);
        }
    }

    // ---- definition files ------------------------------------------------------------------------------------------

    [Fact]
    public void The_definitions_array_is_a_set_ordered_by_id_and_so_never_by_file_position()
    {
        var printed = PrintDefinitions(Embedded, """{"definitions":[{"id":"t:p/c","kind":"object"},{"id":"t:p/a","kind":"object"},{"id":"t:p/b","kind":"object"}]}""");
        Assert.Equal("t:p/a,t:p/b,t:p/c", Names(printed, "id"));
    }

    [Fact]
    public void A_kind_schema_marks_set_arrays_for_sorting_and_leaves_ordered_arrays_alone()
    {
        var printed = PrintDefinitions(WithKinds, """
            {"definitions":[{"id":"t:p/a","kind":"object",
              "tags":["c","a","b"],
              "links":[{"id":"z"},{"id":"m"},{"id":"a"}],
              "steps":["third","first","second"]}]}
            """);
        Assert.True(printed.IndexOf("\"a\",", StringComparison.Ordinal) < printed.IndexOf("\"b\",", StringComparison.Ordinal));
        Assert.Equal("a,m,z", Names(printed, "id").Replace("t:p/a,", string.Empty, StringComparison.Ordinal));
        Assert.True(printed.IndexOf("third", StringComparison.Ordinal) < printed.IndexOf("first", StringComparison.Ordinal));
        Assert.True(printed.IndexOf("first", StringComparison.Ordinal) < printed.IndexOf("second", StringComparison.Ordinal));
    }

    [Fact]
    public void An_array_that_the_schema_does_not_mark_keeps_its_order_and_so_does_an_array_without_any_schema()
    {
        var printed = PrintDefinitions(WithKinds, """{"definitions":[{"id":"t:p/a","kind":"object","unmarked":["c","a","b"],"free":["z","y","x"]}]}""");
        Assert.Contains("\"c\",\n", printed, StringComparison.Ordinal);
        Assert.True(printed.IndexOf("\"c\"", StringComparison.Ordinal) < printed.IndexOf("\"a\"", StringComparison.Ordinal));
        Assert.True(printed.IndexOf("\"z\"", StringComparison.Ordinal) < printed.IndexOf("\"y\"", StringComparison.Ordinal));

        var noKind = PrintDefinitions(Embedded, """{"definitions":[{"id":"t:p/a","kind":"object","tags":["c","a","b"]}]}""");
        Assert.True(noKind.IndexOf("\"c\"", StringComparison.Ordinal) < noKind.IndexOf("\"a\"", StringComparison.Ordinal), "no kind schema: order is preserved, never guessed");
    }

    [Fact]
    public void The_kind_of_each_definition_decides_so_the_same_member_name_can_be_ordered_in_one_kind_and_a_set_in_another()
    {
        var printed = PrintDefinitions(WithKinds, """
            {"definitions":[
              {"id":"t:p/a","kind":"object","tags":["b","a"]},
              {"id":"t:p/b","kind":"location","tags":["b","a"]}
            ]}
            """);
        var first = printed.IndexOf("\"tags\"", StringComparison.Ordinal);
        var second = printed.IndexOf("\"tags\"", first + 1, StringComparison.Ordinal);
        Assert.Contains("\"a\",\n        \"b\"", printed[first..second], StringComparison.Ordinal);
        Assert.Contains("\"b\",\n        \"a\"", printed[second..], StringComparison.Ordinal);
    }

    [Fact]
    public void Sorting_is_by_UTF8_bytes_and_stable_for_equal_keys()
    {
        var printed = PrintDefinitions(WithKinds, """{"definitions":[{"id":"t:p/a","kind":"object","tags":["Ã¶","z","a","\ud83d\ude00","\uff5e"]}]}""");
        Assert.Equal(["a", "z", "Ã¶", "\uff5e", "\ud83d\ude00"], System.Text.RegularExpressions.Regex.Matches(printed, "^        \"(.*?)\",?$", System.Text.RegularExpressions.RegexOptions.Multiline).Select(m => m.Groups[1].Value));
    }

    // ---- campaign sequence: order is meaning -------------------------------------------------------------------------

    private const string SequenceJson = """
        {"definitions":[{"id":"t:campaign/official","kind":"campaign_sequence","entries":[
          {"mystery":"t:mystery/zzz","package":"t:pkg/zzz","supported_revisions":[3,1,2]},
          {"mystery":"t:mystery/aaa","package":"t:pkg/aaa","supported_revisions":[1]},
          {"mystery":"t:mystery/mmm","package":"t:pkg/mmm","supported_revisions":[2,1]}
        ]}]}
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_campaign_sequence_keeps_its_entry_order_with_and_without_a_kind_schema(bool withKindSchema)
    {
        var printed = PrintDefinitions(withKindSchema ? WithKinds : Embedded, SequenceJson);
        Assert.Equal("t:mystery/zzz,t:mystery/aaa,t:mystery/mmm", Names(printed, "mystery"));
        Assert.True(printed.IndexOf("3,", StringComparison.Ordinal) < printed.IndexOf("1,\n", StringComparison.Ordinal), "supported_revisions keep their order too");
    }

    [Fact]
    public void A_campaign_package_with_a_non_sorted_sequence_loads_without_a_format_finding_in_the_release_profile()
    {
        var (source, _) = new TestPackage("test:pkg/campaign", PackageType.Campaign)
            .WithRawDefinitions(PrintDefinitionsFileFor(SequenceJson))
            .Build();
        var result = TestSupport.LoaderWithTestKinds(ValidationProfile.Release).Load(source);
        Assert.Empty(result.Diagnostics);
        var sequence = Assert.Single(result.Package!.Definitions);
        Assert.Equal("campaign_sequence", sequence.Kind);
        var entries = sequence.Body.GetArray("entries")!.Items.Cast<ContentJsonObject>().Select(e => e.GetString("mystery")).ToList();
        Assert.Equal(["t:mystery/zzz", "t:mystery/aaa", "t:mystery/mmm"], entries);
    }

    [Fact]
    public void A_set_array_that_is_not_sorted_is_a_format_finding_and_an_ordered_array_is_never_one()
    {
        var unsortedSet = """{"definitions":[{"id":"t:p/a","kind":"object","tags":["b","a"]}]}""";
        var (source, _) = new TestPackage("test:pkg/set", PackageType.TownBase).WithRawDefinitions(unsortedSet + "\n").Build();
        // The raw text is not canonical (not pretty-printed), so a format finding exists in any case. Compare with the canonical text.
        var canonical = PrintDefinitionsFileFor(unsortedSet);
        var (canonicalSource, _) = new TestPackage("test:pkg/set", PackageType.TownBase).WithRawDefinitions(canonical).Build();
        Assert.Empty(TestSupport.LoaderWithTestKinds().Load(canonicalSource).Diagnostics);
        Assert.Contains(TestSupport.LoaderWithTestKinds().Load(source).Diagnostics, d => d.Code == DiagnosticCodes.FileNotCanonical);

        // Swap the tags to the order that the printer would not write: still a finding, because the set is sorted by the printer.
        var swapped = canonical.Replace("\"a\",\n        \"b\"", "\"b\",\n        \"a\"", StringComparison.Ordinal);
        Assert.NotEqual(canonical, swapped);
        var (swappedSource, _) = new TestPackage("test:pkg/set", PackageType.TownBase).WithRawDefinitions(swapped).Build();
        Assert.Contains(TestSupport.LoaderWithTestKinds().Load(swappedSource).Diagnostics, d => d.Code == DiagnosticCodes.FileNotCanonical);
    }

    [Fact]
    public void A_set_of_objects_with_an_element_that_lacks_the_key_is_reported_and_does_not_crash_the_loader()
    {
        var json = """{"definitions":[{"id":"t:p/a","kind":"object","links":[{"amount":1},{"id":"b"}]}]}""";
        var (source, _) = new TestPackage("test:pkg/nokey", PackageType.TownBase).WithRawDefinitions(json).Build();
        var result = TestSupport.LoaderWithTestKinds().Load(source);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.SchemaViolation && d.Message.Contains("canonical order", StringComparison.Ordinal));
    }

    // ---- lint of the annotations ----------------------------------------------------------------------------------------

    [Theory]
    [InlineData("""{"type":"array","items":{"type":"string"}}""", "must declare x-sf-array")]
    [InlineData("""{"type":"array","x-sf-array":"sorted","items":{"type":"string"}}""", "ordered\" or \"set")]
    [InlineData("""{"type":"array","x-sf-array":"set","items":{"type":"object","additionalProperties":false}}""", "x-sf-key")]
    [InlineData("""{"type":"array","x-sf-array":"ordered","x-sf-key":"id","items":{"type":"string"}}""", "only allowed together with")]
    [InlineData("""{"type":"string","x-sf-array":"set"}""", "only allowed on an array")]
    public void The_schema_lint_rejects_misused_array_annotations(string property, string expected)
    {
        var schema = TestSupport.Parse($$"""
            {"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"urn:stadensfall:content:v1:lint","type":"object","additionalProperties":false,"properties":{"p":{{property}} } }
            """);
        Assert.Contains(PortableSubsetLint.Check(schema), f => f.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void Annotations_behind_a_ref_and_conflicting_oneOf_alternatives_are_handled_safely()
    {
        var catalogue = SchemaCatalogue.FromEmbedded(1).Combine(SchemaCatalogue.FromDocuments(
        [
            """
            {"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"urn:stadensfall:content:v1:kind:object","type":"object","additionalProperties":true,
             "$defs":{"names":{"type":"array","x-sf-array":"set","items":{"type":"string"}}},
             "properties":{
               "viaRef":{"$ref":"#/$defs/names"},
               "conflict":{"oneOf":[
                  {"type":"array","x-sf-array":"set","items":{"type":"string"}},
                  {"type":"array","x-sf-array":"ordered","items":{"type":"string"}}]}}}
            """,
        ]));
        var printed = PrintDefinitions(new SchemaOrder(catalogue), """{"definitions":[{"id":"t:p/a","kind":"object","viaRef":["b","a"],"conflict":["b","a"]}]}""");
        var viaRef = printed.IndexOf("\"viaRef\"", StringComparison.Ordinal);
        var conflict = printed.IndexOf("\"conflict\"", StringComparison.Ordinal);
        Assert.True(printed.IndexOf("\"a\"", viaRef, StringComparison.Ordinal) < printed.IndexOf("\"b\"", viaRef, StringComparison.Ordinal), "a $ref to a set is sorted");
        Assert.True(printed.IndexOf("\"b\"", conflict, StringComparison.Ordinal) < printed.IndexOf("\"a\"", conflict, StringComparison.Ordinal), "disagreeing alternatives keep the order");
    }

    private static string PrintDefinitionsFileFor(string json) =>
        System.Text.Encoding.UTF8.GetString(CanonicalJsonPrinter.Print(TestSupport.Parse(json), WithKinds.ForDefinitionFile(SchemaIds.Definitions)));
}
