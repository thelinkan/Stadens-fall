using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Manifest;
using StadensFall.Content.Schema;
using StadensFall.Content.Validation;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// The three value forms of content contracts 7.4 and 1 rule 7 that the schemas of <c>defs</c> define: <c>time_value</c> (tagged), <c>time_bound</c> and
/// <c>interval</c>, and <c>text_ref</c>. No production kind carries them yet, so the tests use a test-only <c>location</c> kind schema that refers to them.
/// The tests are the contract-level checks of task 2.9. The kinds that use the forms bring their own tests at the content tasks.
/// </summary>
public sealed class TimeFormTests
{
    internal const string LocationKindSchema = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "$id": "urn:stadensfall:content:v1:kind:location",
          "type": "object",
          "additionalProperties": false,
          "required": ["id", "kind"],
          "properties": {
            "id": { "type": "string" },
            "kind": { "const": "location" },
            "when": { "$ref": "urn:stadensfall:content:v1:defs#/$defs/time_value" },
            "bound": { "$ref": "urn:stadensfall:content:v1:defs#/$defs/time_bound" },
            "span": { "$ref": "urn:stadensfall:content:v1:defs#/$defs/interval" },
            "text": { "$ref": "urn:stadensfall:content:v1:defs#/$defs/text_ref" }
          }
        }
        """;

    private static List<Diagnostic> Check(string members, bool withResource = true)
    {
        var catalogue = SchemaCatalogue.FromEmbedded(1).Combine(SchemaCatalogue.FromDocuments([LocationKindSchema]));
        var validator = new ContentValidator(TestSupport.Engine(), new CorvusSchemaValidator(catalogue), NodaTimeCivilTimeRules.Instance, ValidationProfile.Development, catalogue);
        var package = new TestPackage("test:pkg/places", PackageType.TownBase)
            .WithRawDefinitions("{\"definitions\":[{\"id\":\"test:location/square\",\"kind\":\"location\"," + members + "}]}");
        if (withResource)
        {
            package.Resource("resources/history.txt", "Torget.\n");
        }

        return validator.Validate([package.Build().Source]).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
    }

    private static string Only(string members)
    {
        var errors = Check(members);
        Assert.True(errors.Count > 0, "an error was expected");
        return errors[0].Code;
    }

    [Theory]
    [InlineData("\"when\":{\"exact\":\"2031-03-14T08:30:00+01:00\"}")]
    [InlineData("\"when\":{\"exact\":\"2031-03-14T07:30:00Z\"}")]
    [InlineData("\"when\":{\"date\":\"2031-03-14\"}")]
    [InlineData("\"when\":{\"date\":\"0001-01-01\"}")]
    [InlineData("\"when\":{\"date\":\"2199-12-31\"}")]
    [InlineData("\"when\":{\"date\":\"2096-02-29\"}")]
    [InlineData("\"when\":{\"month\":\"1750-06\"}")]
    [InlineData("\"when\":{\"year\":\"1650\"}")]
    [InlineData("\"when\":{\"approx\":{\"center\":\"2031-03-14T08:30:00+01:00\",\"tolerance_minutes\":30}}")]
    [InlineData("\"when\":{\"between\":[\"2031-03-14T08:00:00+01:00\",\"2031-03-14T09:00:00+01:00\"]}")]
    [InlineData("\"bound\":\"2031-03-14\"")]
    [InlineData("\"bound\":\"2031-03-14T08:30:00+01:00\"")]
    [InlineData("\"span\":{\"from\":\"2010-01-01\",\"to\":\"2011-01-01\"}")]
    [InlineData("\"span\":{\"from\":\"2010-01-01\"}")]
    [InlineData("\"span\":{\"to\":\"2011-01-01T00:00:00+01:00\"}")]
    [InlineData("\"text\":\"Ett kort stycke pÃ¥ svenska.\"")]
    [InlineData("\"text\":{\"resource\":\"resources/history.txt\"}")]
    public void Valid_forms_are_accepted(string members) => Assert.Empty(Check(members));

    [Theory]
    // an exact time without an offset, in a gap, with an offset that is not in force, and outside the playable range
    [InlineData("\"when\":{\"exact\":\"2031-03-14T08:30:00\"}", DiagnosticCodes.SchemaInvalidTime)]
    [InlineData("\"when\":{\"exact\":\"2031-03-30T02:30:00+01:00\"}", DiagnosticCodes.SchemaNonexistentLocalTime)]
    [InlineData("\"when\":{\"exact\":\"2031-03-14T08:30:00+05:00\"}", DiagnosticCodes.SchemaOffsetMismatch)]
    [InlineData("\"when\":{\"exact\":\"1899-12-31T23:59:59+01:00\"}", DiagnosticCodes.SchemaTimeOutOfRange)]
    // date, month and year: calendar, leap years and range
    [InlineData("\"when\":{\"date\":\"2031-02-30\"}", DiagnosticCodes.SchemaInvalidTime)]
    [InlineData("\"when\":{\"date\":\"1900-02-29\"}", DiagnosticCodes.SchemaInvalidTime)]
    [InlineData("\"when\":{\"date\":\"2200-01-01\"}", DiagnosticCodes.SchemaTimeOutOfRange)]
    [InlineData("\"when\":{\"date\":\"0000-12-31\"}", DiagnosticCodes.SchemaTimeOutOfRange)]
    [InlineData("\"when\":{\"month\":\"2031-13\"}", DiagnosticCodes.SchemaInvalidTime)]
    [InlineData("\"when\":{\"year\":\"2200\"}", DiagnosticCodes.SchemaTimeOutOfRange)]
    // an uncertain interval and an interval need their bounds in order
    [InlineData("\"when\":{\"between\":[\"2031-03-14T09:00:00+01:00\",\"2031-03-14T08:00:00+01:00\"]}", DiagnosticCodes.SchemaInvalidInterval)]
    [InlineData("\"when\":{\"between\":[\"2031-03-14T08:00:00+01:00\",\"2031-03-14T08:00:00+01:00\"]}", DiagnosticCodes.SchemaInvalidInterval)]
    [InlineData("\"span\":{}", DiagnosticCodes.SchemaInvalidInterval)]
    [InlineData("\"span\":{\"from\":\"2011-01-01\",\"to\":\"2010-01-01\"}", DiagnosticCodes.SchemaInvalidInterval)]
    [InlineData("\"span\":{\"from\":\"2010-01-01\",\"to\":\"2010-01-01\"}", DiagnosticCodes.SchemaInvalidInterval)]
    [InlineData("\"bound\":\"2031-02-30\"", DiagnosticCodes.SchemaInvalidTime)]
    // shape: exactly one tagged member, tolerance range, unknown tag
    [InlineData("\"when\":{\"exact\":\"2031-03-14T08:30:00+01:00\",\"date\":\"2031-03-14\"}", DiagnosticCodes.SchemaViolation)]
    [InlineData("\"when\":{\"approx\":{\"center\":\"2031-03-14T08:30:00+01:00\",\"tolerance_minutes\":0}}", DiagnosticCodes.SchemaViolation)]
    [InlineData("\"when\":{\"around\":\"2031-03-14\"}", DiagnosticCodes.SchemaViolation)]
    [InlineData("\"when\":\"2031-03-14\"", DiagnosticCodes.SchemaViolation)]
    // a text resource that the package does not have
    [InlineData("\"text\":{\"resource\":\"resources/missing.txt\"}", DiagnosticCodes.FileMissingOrUnlisted)]
    public void Invalid_forms_are_rejected_with_the_code_of_the_contract(string members, string code) => Assert.Contains(code, Check(members).Select(e => e.Code));

    [Fact]
    public void An_inline_text_longer_than_the_limit_is_a_schema_violation_and_a_resource_reference_has_no_inline_text()
    {
        Assert.NotEmpty(Check("\"text\":\"" + new string('a', 70_000) + "\""));
        Assert.Equal(DiagnosticCodes.SchemaViolation, Only("\"text\":{\"resource\":\"resources/history.txt\",\"inline\":\"x\"}"));
    }
}
