using StadensFall.Content.Diagnostics;
using StadensFall.Content.Loading;
using StadensFall.Content.Schema;
using StadensFall.Content.Validation;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// M01 post-gate review (2026-12-30), diagnostic-count aggregation (Owner decision 5): when more than 100 diagnostics of one code originate inside a single package, the
/// per-code cap of contracts 9.3 applies in the layer that produced them, and the number omitted must still reach the final result of <see cref="ContentValidator"/>
/// (kept plus dropped is the number produced, dropped is produced minus 100).
/// </summary>
public sealed class DiagnosticCountAggregationTests
{
    private const int Produced = 150;

    private static ContentValidator Validator()
    {
        var catalogue = SchemaCatalogue.FromEmbedded(1);
        return new ContentValidator(TestSupport.Engine(), new CorvusSchemaValidator(catalogue), NodaTimeCivilTimeRules.Instance, ValidationProfile.Development, catalogue);
    }

    private static ContentValidationResult ValidateOnePackage(IEnumerable<string> definitions)
    {
        var (source, _) = new TestPackage("test:pkg/many").WithRawDefinitions("{\"definitions\":[" + string.Join(",", definitions) + "]}").Build();
        return Validator().Validate([source]);
    }

    // A single package in which 150 identifiers are each defined twice: the loader reports one SFC-REF-004 per identifier, with its own collector.
    [Fact]
    public void The_omitted_count_of_a_duplicate_definition_code_produced_in_one_package_reaches_the_final_result()
    {
        var result = ValidateOnePackage(Enumerable.Range(0, Produced).SelectMany(i => Enumerable.Repeat($"{{\"id\":\"test:thing/t{i}\",\"kind\":\"building\"}}", 2)));
        AssertAccurate(result, DiagnosticCodes.RefDuplicateDefinition);
        Assert.Equal(Produced - 100, result.DroppedPerCode[DiagnosticCodes.RefDuplicateDefinition]);
    }

    // Two packages that define the same 150 identifiers with no merge rule: the merge step (a layer with its own collector) reports one SFC-REF-004 per identifier.
    [Fact]
    public void The_omitted_count_of_a_code_produced_by_the_merge_layer_reaches_the_final_result()
    {
        var definitions = "{\"definitions\":[" + string.Join(",", Enumerable.Range(0, Produced).Select(i => $"{{\"id\":\"test:thing/t{i}\",\"kind\":\"building\"}}")) + "]}";
        var first = new TestPackage("test:pkg/one").WithRawDefinitions(definitions).Build().Source;
        var second = new TestPackage("test:pkg/two").WithRawDefinitions(definitions).Build().Source;
        var result = Validator().Validate([first, second]);
        AssertAccurate(result, DiagnosticCodes.RefDuplicateDefinition);
        Assert.Equal(Produced - 100, result.DroppedPerCode[DiagnosticCodes.RefDuplicateDefinition]);
    }

    // A single package whose 150 definitions all fail the same schema check: the loader reports them with its own collector.
    [Fact]
    public void The_omitted_count_of_a_code_produced_by_the_loader_in_one_package_reaches_the_final_result()
    {
        var result = ValidateOnePackage(Enumerable.Range(0, Produced).Select(i => $"{{\"id\":\"test:thing/t{i}\",\"kind\":\"no_such_kind\"}}"));
        var code = Assert.Single(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Code).Distinct());
        AssertAccurate(result, code);
    }

    private static void AssertAccurate(ContentValidationResult result, string code)
    {
        Assert.Equal(100, result.Diagnostics.Count(d => d.Code == code));
        Assert.True(result.DroppedPerCode.TryGetValue(code, out var dropped), $"No omitted count was reported for {code}.");
        Assert.True(dropped > 0);
        Assert.Empty(result.UsablePackages);
    }
}
