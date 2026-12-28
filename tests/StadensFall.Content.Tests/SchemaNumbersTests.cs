using System.Text.RegularExpressions;
using CsCheck;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Schema;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// Schema-aware integer and decimal tokens (contracts 5.1, Owner clarification B): a field is integer-only unless its schema declares
/// <c>x-sf-type: decimal</c> with <c>x-sf-scale</c> (1 to 9). Excess digits are rejected, never rounded, and nothing is converted through a floating-point type.
/// </summary>
public class SchemaNumbersTests
{
    private static readonly SchemaNumbers Numbers = new(new SchemaOrder(TestSupport.CatalogueWithTestKinds()));

    private static IReadOnlyList<Diagnostic> Check(string personMembers)
    {
        var root = TestSupport.Parse($$"""{"definitions":[{"id":"t:p/a","kind":"object",{{personMembers}}}]}""");
        return Numbers.CheckDefinitionFile(root, SchemaIds.Definitions, DiagnosticLocation.None);
    }

    [Theory]
    [InlineData("\"weight\": 0")]
    [InlineData("\"weight\": 1")]
    [InlineData("\"weight\": 1.5")]
    [InlineData("\"weight\": 1.50")]
    [InlineData("\"weight\": 1.000")]
    [InlineData("\"weight\": 1.2300")]
    [InlineData("\"weight\": 2.00")]
    [InlineData("\"weight\": 0.000000000")]
    [InlineData("\"precise\": 0.123000000")]
    [InlineData("\"links\": [{\"id\": \"x\", \"amount\": 1.5000}]")]
    [InlineData("\"links\": [{\"id\": \"x\", \"amount\": 1.50}]")]
    [InlineData("\"weight\": -70.25")]
    [InlineData("\"weight\": 9007199254740991.99")]
    [InlineData("\"precise\": 0.123456789")]
    [InlineData("\"precise\": 9007199254740991.123456789")]
    [InlineData("\"count\": 0")]
    [InlineData("\"count\": -9007199254740991")]
    [InlineData("\"count\": 9007199254740991")]
    [InlineData("\"links\": [{\"id\": \"x\", \"amount\": 12.5}]")]
    public void Valid_integer_and_decimal_tokens_are_accepted_at_the_boundaries(string members) => Assert.Empty(Check(members));

    [Theory]
    [InlineData("\"weight\": 1.234", "3 significant fractional digits")]
    [InlineData("\"weight\": 1.005", "3 significant fractional digits")]
    [InlineData("\"weight\": 0.999", "3 significant fractional digits")]
    [InlineData("\"weight\": 1.2340", "3 significant fractional digits")]
    [InlineData("\"links\": [{\"id\": \"x\", \"amount\": 1.51}]", "2 significant fractional digits")]
    [InlineData("\"links\": [{\"id\": \"x\", \"amount\": 1.510}]", "2 significant fractional digits")]
    [InlineData("\"links\": [{\"id\": \"x\", \"amount\": 1.25}]", "2 significant fractional digits")]
    [InlineData("\"count\": 1.0", "integer")]
    [InlineData("\"count\": 1.00", "integer")]
    [InlineData("\"count\": 2.5", "integer")]
    [InlineData("\"count\": -0.5", "integer")]
    [InlineData("\"unknown_field\": 0.5", "integer")]
    [InlineData("\"steps\": [1.0]", "integer")]
    public void Excess_digits_and_fractions_in_integer_fields_are_schema_010_and_name_the_rule(string members, string fragment)
    {
        var finding = Assert.Single(Check(members));
        Assert.Equal(DiagnosticCodes.SchemaNumberForm, finding.Code);
        Assert.Contains(fragment, finding.Message, StringComparison.Ordinal);
        Assert.StartsWith("/definitions/0/", finding.Subject.Pointer, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rejected_value_is_never_rounded_and_the_message_does_not_offer_a_rounded_value()
    {
        var finding = Assert.Single(Check("\"weight\": 1.239"));
        Assert.Contains("never rounded", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("1.24", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1e2")]
    [InlineData("1E2")]
    [InlineData("1.5e1")]
    [InlineData("-0")]
    [InlineData("-0.0")]
    [InlineData(".5")]
    [InlineData("5.")]
    [InlineData("+1")]
    [InlineData("01")]
    [InlineData("00.5")]
    [InlineData("9007199254740992")]
    [InlineData("0.1234567891")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    public void Tokens_outside_the_grammar_are_rejected_by_the_reader_for_every_field(string token)
    {
        var read = ContentJsonReader.Read(TestSupport.Bytes($$"""{"definitions":[{"id":"t:p/a","kind":"object","weight":{{token}}}]}"""));
        Assert.False(read.IsSuccess);
        Assert.NotNull(read.Error);
    }

    [Fact]
    public void Excess_fractional_digits_at_the_reader_are_schema_010_too()
    {
        var read = ContentJsonReader.Read(TestSupport.Bytes("""{"definitions":[{"id":"t:p/a","kind":"object","precise":0.1234567891}]}"""));
        Assert.Equal(DiagnosticCodes.SchemaNumberForm, read.Error!.Code);
    }

    [Fact]
    public void Decimals_are_exact_System_Decimal_values_with_no_rounding()
    {
        var number = ContentJsonNumber.TryCreate("9007199254740991.123456789", out var created, out _) ? created! : throw new InvalidOperationException();
        Assert.Equal(9007199254740991.123456789m, number.AsDecimal());
        Assert.Equal("9007199254740991.123456789", number.ToCanonicalText());

        // 0.1 + 0.2 is the standard floating-point trap. With decimals it is exactly 0.3.
        Assert.Equal(ContentJsonNumber.FromDecimal(0.3m).AsDecimal(), ContentJsonNumber.FromDecimal(0.1m).AsDecimal() + ContentJsonNumber.FromDecimal(0.2m).AsDecimal());
        Assert.Equal("2", ContentJsonNumber.TryCreate("2.0", out var two, out _) ? two!.ToCanonicalText() : null);
        Assert.Equal("1.1", ContentJsonNumber.TryCreate("1.10", out var oneTen, out _) ? oneTen!.ToCanonicalText() : null);
        Assert.Throws<ArgumentOutOfRangeException>(() => ContentJsonNumber.FromDecimal(0.1234567891m));
    }

    [Fact]
    public void Printing_a_decimal_is_a_pure_function_of_its_value()
    {
        // Generated as (mantissa, scale 0 to 9), never as a double (contracts 5.1 rule 4).
        Gen.Long[0, ContentJsonNumber.MaxInteger].Select(Gen.Int[0, 9]).Sample(pair =>
        {
            var value = ScaleDown(pair.Item1, pair.Item2);
            var printed = ContentJsonNumber.FromDecimal(value).ToCanonicalText();
            var reparsed = ContentJsonNumber.TryCreate(printed, out var parsed, out _) ? parsed! : throw new InvalidOperationException(printed);
            Assert.Equal(value, reparsed.AsDecimal());
            Assert.Equal(printed, reparsed.ToCanonicalText());
            if (printed.Contains('.'))
            {
                Assert.NotEqual('0', printed[^1]);
            }
        }, iter: 500);
    }
    private static decimal ScaleDown(long mantissa, int scale)
    {
        var value = (decimal)mantissa;
        for (var i = 0; i < scale; i++)
        {
            value /= 10m;
        }

        return value;
    }

    [Fact]
    public void The_content_project_never_uses_a_floating_point_type()
    {
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(TestSupport.RepositoryRoot(), "src", "StadensFall.Content"), "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            foreach (var (line, number) in File.ReadLines(file).Select((l, i) => (l.TrimStart(), i + 1)))
            {
                if (line.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                if (Regex.IsMatch(line, @"\b(double|float|Double|Single)\b|\bMath\.|GetDouble|TryGetDouble|\bdecimal\.ToDouble|ToSingle"))
                {
                    offenders.Add($"{Path.GetFileName(file)}:{number}: {line}");
                }
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void The_manifest_is_checked_against_its_schema_too_so_a_fractional_revision_is_rejected()
    {
        var root = TestSupport.Parse("""{"revision":1.0,"schema_version":1,"required_capabilities":[{"id":"a.b","version":2.5}],"engine":{"min_version":"0.1.0"}}""");
        var findings = Numbers.CheckDocument(root, SchemaIds.Manifest, DiagnosticLocation.None);
        Assert.Equal(["/required_capabilities/0/version", "/revision"], findings.Select(f => f.Subject.Pointer).Order(StringComparer.Ordinal));
        Assert.All(findings, f => Assert.Equal(DiagnosticCodes.SchemaNumberForm, f.Code));
    }
}
