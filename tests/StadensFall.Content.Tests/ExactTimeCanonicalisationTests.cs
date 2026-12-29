using StadensFall.Content.Diagnostics;
using StadensFall.Content.Json;
using StadensFall.Content.Loading;
using StadensFall.Content.Packaging;
using StadensFall.Content.Schema;
using StadensFall.Content.Validation;
using StadensFall.Core.Time;
using StadensFall.Time;
using Xunit;

namespace StadensFall.Content.Tests;

/// <summary>
/// The canonical print of exact times (contracts 5.2 rule 7 and 7.4, task 2.14, Owner decision 2026-12-29): Stockholm local time with the offset in force, never <c>Z</c>,
/// only for schema-identified exact times, and an invalid value is reported and never corrected. The generated retest is in
/// <see cref="ContentRoundTripPropertyTests"/> (Property 4). The expected values below are literals derived from the pinned Stockholm-2 rules
/// (<c>SwedishHistoryTests</c> and <c>ModernGoldenTableTests</c> in the time test project), not from the code under test.
/// </summary>
public sealed class ExactTimeCanonicalisationTests
{
    private const string Definitions = "definitions/definitions.json";

    private static readonly SchemaCatalogue Catalogue = SchemaCatalogue.FromEmbedded(1).Combine(SchemaCatalogue.FromDocuments([TimeFormTests.LocationKindSchema]));

    private static PackageCanonicaliser Canonicaliser() => new(new CorvusSchemaValidator(Catalogue), NodaTimeCivilTimeRules.Instance, Catalogue);

    private static ContentValidator Validator(ValidationProfile profile) =>
        new(TestSupport.Engine(), new CorvusSchemaValidator(Catalogue), NodaTimeCivilTimeRules.Instance, profile, Catalogue);

    // The Release profile reserves the namespace 'test' (SFC-REF-005, a reference-layer rule), so the format check is read from the loader, which owns SFC-FILE-007.
    private static List<Diagnostic> Load(InMemoryPackageSource source, ValidationProfile profile) =>
        new ContentLoader(TestSupport.Engine(), new CorvusSchemaValidator(Catalogue), NodaTimeCivilTimeRules.Instance, profile: profile, catalogue: Catalogue).Load(source).Diagnostics.ToList();

    private static InMemoryPackageSource Package(string members, string id = "l0") =>
        new TestPackage("test:pkg/places")
            .WithRawDefinitions("{\"definitions\":[{\"id\":\"test:location/" + id + "\",\"kind\":\"location\"," + members + "}]}")
            .Resource("resources/history.txt", "Torget.\n")
            .Build().Source;

    private static ContentJsonObject Definition(CanonicalisationResult result)
    {
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Message)));
        var read = ContentJsonReader.Read(result.Files[Definitions]);
        Assert.True(read.IsSuccess);
        return (ContentJsonObject)((ContentJsonObject)read.Root!).GetArray("definitions")!.Items[0];
    }

    private static string Exact(string spelling) => Definition(Canonicaliser().Canonicalise(Package("\"when\":{\"exact\":\"" + spelling + "\"}"))).GetObject("when")!.GetString("exact")!;

    // Winter time, summer time, the historical Swedish offsets of Stockholm-2 and the playable range edges.
    [Theory]
    [InlineData("2031-03-14T08:30:00Z", "2031-03-14T09:30:00+01:00")]
    [InlineData("2031-03-14T08:30:00.000Z", "2031-03-14T09:30:00+01:00")]
    [InlineData("2031-03-14T09:30:00+01:00", "2031-03-14T09:30:00+01:00")]
    [InlineData("2031-03-14T09:30:00.0+01:00", "2031-03-14T09:30:00+01:00")]
    [InlineData("2031-03-14T08:30:00.5Z", "2031-03-14T09:30:00.500+01:00")]
    [InlineData("2031-03-14T09:30:00.500+01:00", "2031-03-14T09:30:00.500+01:00")]
    [InlineData("2031-07-01T10:00:00Z", "2031-07-01T12:00:00+02:00")]
    [InlineData("2031-07-01T12:00:00.25+02:00", "2031-07-01T12:00:00.250+02:00")]
    [InlineData("1916-06-01T00:00:00Z", "1916-06-01T02:00:00+02:00")] // summer time of 1916 (backzone 1563-1564)
    [InlineData("1916-05-14T22:00:00Z", "1916-05-15T00:00:00+02:00")] // first instant of CEST: the clock shows 00:00 on 15 May
    [InlineData("1916-09-30T23:00:00Z", "1916-10-01T00:00:00+01:00")] // back to CET
    [InlineData("1917-06-01T00:00:00Z", "1917-06-01T01:00:00+01:00")] // no summer time (Berlin data had +02:00)
    [InlineData("1945-06-01T00:00:00Z", "1945-06-01T01:00:00+01:00")] // never +03:00
    [InlineData("1980-04-06T01:00:00Z", "1980-04-06T03:00:00+02:00")] // first EU summer time
    [InlineData("1899-12-31T23:00:00Z", "1900-01-01T00:00:00+01:00")] // start of the playable range
    [InlineData("2199-12-31T22:59:59.999Z", "2199-12-31T23:59:59.999+01:00")] // end of the playable range
    public void An_exact_time_is_printed_as_Stockholm_local_time_with_the_offset_in_force(string authored, string expected) =>
        Assert.Equal(expected, Exact(authored));

    // The repeated autumn hour: the offset disambiguates and is preserved (contracts 7.4 point 4).
    [Theory]
    [InlineData("2031-10-26T02:30:00+02:00", "2031-10-26T02:30:00+02:00")]
    [InlineData("2031-10-26T02:30:00+01:00", "2031-10-26T02:30:00+01:00")]
    [InlineData("2031-10-26T00:30:00Z", "2031-10-26T02:30:00+02:00")]
    [InlineData("2031-10-26T01:30:00Z", "2031-10-26T02:30:00+01:00")]
    public void The_ambiguous_autumn_hour_keeps_the_offset_that_belongs_to_its_instant(string authored, string expected) =>
        Assert.Equal(expected, Exact(authored));

    [Fact]
    public void Equivalent_spellings_of_one_instant_give_byte_identical_files()
    {
        var spellings = new[] { "2031-03-14T08:30:00.5Z", "2031-03-14T08:30:00.50Z", "2031-03-14T09:30:00.500+01:00", "2031-03-14T09:30:00.5+01:00" };
        var files = spellings.Select(s => Canonicaliser().Canonicalise(Package("\"when\":{\"exact\":\"" + s + "\"}"))).ToList();
        Assert.All(files, r => Assert.True(r.Succeeded));
        Assert.All(files, r => Assert.True(files[0].Files[Definitions].AsSpan().SequenceEqual(r.Files[Definitions])));
        Assert.All(files, r => Assert.True(files[0].Files["manifest.json"].AsSpan().SequenceEqual(r.Files["manifest.json"])));
    }

    // Only the schema-identified exact times are normalised.
    [Fact]
    public void Only_exact_times_are_normalised_and_text_dates_and_tolerances_are_not()
    {
        var text = "2031-03-14T08:30:00Z";
        var definition = Definition(Canonicaliser().Canonicalise(Package(
            "\"bound\":\"2031-03-14T08:30:00Z\",\"span\":{\"from\":\"2031-03-14\",\"to\":\"2031-03-15T08:30:00.5Z\"},\"text\":\"" + text + "\",\"when\":{\"approx\":{\"center\":\"2031-03-14T08:30:00Z\",\"tolerance_minutes\":30}}")));
        Assert.Equal("2031-03-14T09:30:00+01:00", definition.GetString("bound"));
        Assert.Equal("2031-03-14", definition.GetObject("span")!.GetString("from")); // a date-form time_bound is the start of that local day
        Assert.Equal("2031-03-15T09:30:00.500+01:00", definition.GetObject("span")!.GetString("to"));
        Assert.Equal(text, definition.GetString("text")); // text that merely looks like a timestamp
        var approx = definition.GetObject("when")!.GetObject("approx")!;
        Assert.Equal("2031-03-14T09:30:00+01:00", approx.GetString("center"));
        Assert.Equal("30", ((ContentJsonNumber)approx.Get("tolerance_minutes")!).Token);

        var between = Definition(Canonicaliser().Canonicalise(Package("\"when\":{\"between\":[\"2031-03-14T08:30:00Z\",\"2031-03-14T09:30:00Z\"]}")));
        Assert.Equal(["2031-03-14T09:30:00+01:00", "2031-03-14T10:30:00+01:00"], between.GetObject("when")!.GetArray("between")!.Items.Select(i => ((ContentJsonString)i).Value));

        foreach (var (form, written) in new[]
        {
            ("\"when\":{\"date\":\"2031-03-14\"}", "\"date\": \"2031-03-14\""),
            ("\"when\":{\"month\":\"2031-03\"}", "\"month\": \"2031-03\""),
            ("\"when\":{\"year\":\"2031\"}", "\"year\": \"2031\""),
            ("\"bound\":\"2031-03-14\"", "\"bound\": \"2031-03-14\""),
        })
        {
            var result = Canonicaliser().Canonicalise(Package(form));
            Assert.True(result.Succeeded);
            Assert.Contains(written, System.Text.Encoding.UTF8.GetString(result.Files[Definitions]), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// What an approximate <c>when</c> form means (Owner decision 6, contracts 7.4): the member names of the form and of <c>approx</c>, the tolerance token, and the authored time read
    /// from them (precision and possible range). The form is read with the pinned rules, never from the text of the centre. A form that is not <c>approx</c> gives <c>null</c>.
    /// </summary>
    internal static (string[] FormMembers, string[] ApproxMembers, string ToleranceToken, TimePrecision Precision, TimeKnown Range)? ApproximateMeaning(ContentJsonObject definition)
    {
        if (definition.GetObject("when") is not { } when || when.GetObject("approx") is not { } approx)
        {
            return null;
        }

        var centre = InstantParser.Parse(approx.GetString("center")!, NodaTimeCivilTimeRules.Instance);
        Assert.True(centre.Succeeded);
        var tolerance = (ContentJsonNumber)approx.Get("tolerance_minutes")!;
        var authored = AuthoredTime.Approximate(centre.Instant!.Value, checked((int)tolerance.AsInt64()));
        return (when.Members.Select(m => m.Key).ToArray(), approx.Members.Select(m => m.Key).ToArray(), tolerance.Token, authored.Precision, authored.ToTimeKnown(NodaTimeCivilTimeRules.Instance));
    }

    // Owner decision 6: only the centre string of an approximate time is normalised. The approximation stays an approximation.
    [Theory]
    [InlineData("2031-03-14T08:30:00Z", 30, "2031-03-14T09:30:00+01:00")]
    [InlineData("2031-07-01T10:00:00.5Z", 1440, "2031-07-01T12:00:00.500+02:00")]
    [InlineData("2031-10-26T01:30:00Z", 1, "2031-10-26T02:30:00+01:00")]
    public void An_approximate_time_keeps_its_tolerance_form_and_precision_and_only_its_centre_is_normalised(string centre, int tolerance, string expectedCentre)
    {
        var source = Package("\"when\":{\"approx\":{\"center\":\"" + centre + "\",\"tolerance_minutes\":" + tolerance + "}}");
        var original = ReadDefinition(source);
        var authored = ApproximateMeaning(original);
        var canonical = Definition(Canonicaliser().Canonicalise(source));
        var after = ApproximateMeaning(canonical);

        Assert.NotNull(authored);
        Assert.NotNull(after);
        Assert.Equal(expectedCentre, canonical.GetObject("when")!.GetObject("approx")!.GetString("center"));
        Assert.Equal(authored.Value.FormMembers, after.Value.FormMembers); // still { "approx": ... }, not "exact"
        Assert.Equal(["center", "tolerance_minutes"], after.Value.ApproxMembers);
        Assert.Equal(authored.Value.ToleranceToken, after.Value.ToleranceToken);
        Assert.Equal(tolerance.ToString(System.Globalization.CultureInfo.InvariantCulture), after.Value.ToleranceToken);
        Assert.Equal(TimePrecision.Approximate, authored.Value.Precision);
        Assert.Equal(TimePrecision.Approximate, after.Value.Precision);
        Assert.Equal(authored.Value.Range, after.Value.Range); // the same possible range: the same instant at the centre, the same tolerance
        Assert.NotEqual(after.Value.Range.Earliest, after.Value.Range.Latest); // not an exact observation
    }

    private static ContentJsonObject ReadDefinition(InMemoryPackageSource source)
    {
        var read = ContentJsonReader.Read(source.ReadFile(Definitions, long.MaxValue));
        Assert.True(read.IsSuccess);
        return (ContentJsonObject)((ContentJsonObject)read.Root!).GetArray("definitions")!.Items[0];
    }

    // An invalid authored value is reported with the code of the contract. Nothing is produced and nothing is corrected.
    [Theory]
    [InlineData("2031-03-14T08:30:00+02:00", "SFC-SCHEMA-007")] // winter: the offset in force is +01:00
    [InlineData("2031-07-01T12:00:00+01:00", "SFC-SCHEMA-007")] // summer: the offset in force is +02:00
    [InlineData("1917-06-01T02:00:00+02:00", "SFC-SCHEMA-007")] // no summer time in 1917
    [InlineData("1945-06-01T03:00:00+03:00", "SFC-SCHEMA-007")] // never +03:00
    [InlineData("2031-03-30T02:30:00+01:00", "SFC-SCHEMA-008")] // spring gap 02:00 to 03:00 on 2031-03-30
    [InlineData("2031-03-30T02:30:00+02:00", "SFC-SCHEMA-008")]
    [InlineData("2031-03-14T08:30:00", "SFC-SCHEMA-005")] // no offset
    [InlineData("2031-03-14t08:30:00Z", "SFC-SCHEMA-005")]
    [InlineData("2031-03-14T08:30:00.1234Z", "SFC-SCHEMA-005")]
    [InlineData("2031-03-14T08:30:00-00:00", "SFC-SCHEMA-005")]
    [InlineData("2031-03-14T24:00:00Z", "SFC-SCHEMA-005")]
    [InlineData("1899-12-31T22:59:59.999Z", "SFC-SCHEMA-006")] // one millisecond before the playable range
    [InlineData("2199-12-31T23:00:00Z", "SFC-SCHEMA-006")] // 2200-01-01T00:00+01:00
    public void An_invalid_exact_time_is_reported_and_never_corrected(string authored, string code)
    {
        var source = Package("\"when\":{\"exact\":\"" + authored + "\"}");
        var result = Canonicaliser().Canonicalise(source);
        Assert.False(result.Succeeded);
        var finding = Assert.Single(result.Diagnostics, d => d.Code == code);
        Assert.Equal("/definitions/0/when/exact", finding.Subject.Pointer);
        Assert.Empty(result.Files);
        Assert.Empty(result.ChangedPaths);

        // The validator agrees on the code.
        Assert.Contains(Validator(ValidationProfile.Development).Validate([source]).Diagnostics, d => d.Code == code && d.Severity == DiagnosticSeverity.Error);
    }

    // The format check of the Release profile (SFC-FILE-007) expects the canonical spelling of exact times.
    [Fact]
    public void The_release_profile_reports_a_Z_spelling_as_not_canonical_and_accepts_the_canonical_one()
    {
        // Same structure and the canonical layout; only the spelling of the instant differs.
        string Raw(string instant) => "{\n  \"definitions\": [\n    {\n      \"id\": \"test:location/l0\",\n      \"kind\": \"location\",\n      \"when\": {\n        \"exact\": \"" + instant + "\"\n      }\n    }\n  ]\n}\n";
        InMemoryPackageSource Build(string instant) => new TestPackage("test:pkg/places").WithRawDefinitions(Raw(instant)).Build().Source;

        var finding = Assert.Single(Load(Build("2031-03-14T08:30:00Z"), ValidationProfile.Release), d => d.Code == DiagnosticCodes.FileNotCanonical);
        Assert.Equal(DiagnosticSeverity.Error, finding.Severity);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(Load(Build("2031-03-14T08:30:00Z"), ValidationProfile.Development), d => d.Code == DiagnosticCodes.FileNotCanonical).Severity);

        Assert.Empty(Load(Build("2031-03-14T09:30:00+01:00"), ValidationProfile.Release));
    }

    [Fact]
    public void The_canonical_package_is_a_fixed_point()
    {
        var first = Canonicaliser().Canonicalise(Package("\"when\":{\"exact\":\"2031-10-26T01:30:00.25Z\"}"));
        Assert.True(first.Succeeded);
        var packed = new InMemoryPackageSource();
        foreach (var (path, bytes) in first.Files)
        {
            packed.Add(path, bytes);
        }

        var second = Canonicaliser().Canonicalise(packed);
        Assert.True(second.Succeeded);
        Assert.Empty(second.ChangedPaths);
        Assert.Empty(Load(packed, ValidationProfile.Release));
    }
}
