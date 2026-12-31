using StadensFall.Content.Diagnostics;
using StadensFall.Content.Validation;
using StadensFall.Core.Time;
using Xunit;
using StadensFall.Time;
namespace StadensFall.Content.Tests;

/// <summary>The authored <c>instant</c> of contracts 7.4 and 7.8, against the pinned Stockholm-2 rules.</summary>
public sealed class InstantParserTests
{
    private static InstantParseResult Parse(string text) => InstantParser.Parse(text, NodaTimeCivilTimeRules.Instance);

    [Theory]
    [InlineData("2031-03-14T08:30:00Z")]
    [InlineData("2031-01-15T08:00:00+01:00")]
    [InlineData("2031-07-01T08:00:00+02:00")]
    public void A_valid_instant_is_accepted(string text) => Assert.True(Parse(text).Succeeded, Parse(text).Message);

    [Fact]
    public void The_grammar_patterns_use_the_linear_time_engine_and_no_wall_clock_timeout()
    {
        // Regression of the M01 gate: a 1 second match timeout threw RegexMatchTimeoutException on valid input under heavy parallel load.
        foreach (var name in new[] { "WithOffset", "WithoutOffset" })
        {
            var field = typeof(InstantParser).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var regex = Assert.IsType<System.Text.RegularExpressions.Regex>(field!.GetValue(null));
            Assert.Equal(System.Text.RegularExpressions.Regex.InfiniteMatchTimeout, regex.MatchTimeout);
            Assert.True(regex.Options.HasFlag(System.Text.RegularExpressions.RegexOptions.NonBacktracking));
        }
    }

    [Fact]
    public void A_very_long_fraction_is_rejected_without_an_exception_and_in_linear_time()
    {
        var result = Parse("2031-01-15T08:00:00." + new string('1', 200_000) + "Z");
        Assert.False(result.Succeeded);
        Assert.Equal(DiagnosticCodes.SchemaInvalidTime, result.Code);
    }

    [Fact]
    public void Z_and_the_stockholm_offset_denote_the_same_instant() =>
        Assert.Equal(Parse("2031-01-15T07:00:00Z").Instant, Parse("2031-01-15T08:00:00+01:00").Instant);

    [Fact]
    public void A_fraction_of_one_to_three_digits_is_milliseconds()
    {
        var whole = Parse("2031-01-15T08:00:00Z").Instant!.Value;
        Assert.Equal(whole.Milliseconds + 500, Parse("2031-01-15T08:00:00.5Z").Instant!.Value.Milliseconds);
        Assert.Equal(whole.Milliseconds + 123, Parse("2031-01-15T08:00:00.123Z").Instant!.Value.Milliseconds);
    }

    [Theory]
    [InlineData("2031-01-15T08:00:00")]
    [InlineData("2031-01-15T08:00:00.1234Z")]
    [InlineData("2031-01-15T24:00:00Z")]
    [InlineData("2031-01-15T23:59:60Z")]
    [InlineData("2031-02-29T08:00:00Z")]
    [InlineData("2100-02-29T08:00:00Z")]
    [InlineData("2031-01-15t08:00:00Z")]
    [InlineData("2031-01-15T08:00:00z")]
    [InlineData("2031-01-15T08:00Z")]
    [InlineData("2031-01-15T08:00:00-00:00")]
    [InlineData("2031-01-15T08:00:00+24:00")]
    [InlineData("2031-01-15")]
    [InlineData("")]
    public void Anything_that_is_not_the_grammar_is_SFC_SCHEMA_005(string text)
    {
        var result = Parse(text);
        Assert.False(result.Succeeded);
        Assert.Equal(DiagnosticCodes.SchemaInvalidTime, result.Code);
    }

    [Fact]
    public void A_missing_offset_names_the_candidate_offsets_of_an_ambiguous_local_time()
    {
        var result = Parse("2010-10-31T02:30:00");
        Assert.Equal(DiagnosticCodes.SchemaInvalidTime, result.Code);
        Assert.Contains("ambiguous", result.Message, StringComparison.Ordinal);
        Assert.Contains("+02:00", result.Message, StringComparison.Ordinal);
        Assert.Contains("+01:00", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_ambiguous_local_time_is_disambiguated_only_by_its_offset()
    {
        var summer = Parse("2010-10-31T02:30:00+02:00");
        var winter = Parse("2010-10-31T02:30:00+01:00");
        Assert.True(summer.Succeeded && winter.Succeeded);
        Assert.Equal(3_600_000, winter.Instant!.Value.Milliseconds - summer.Instant!.Value.Milliseconds);
    }

    [Fact]
    public void A_wrong_offset_is_SFC_SCHEMA_007_and_names_the_offset_in_force()
    {
        var result = Parse("2031-01-15T08:00:00+02:00");
        Assert.Equal(DiagnosticCodes.SchemaOffsetMismatch, result.Code);
        Assert.Contains("+01:00", result.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticCodes.SchemaOffsetMismatch, Parse("2031-01-15T08:00:00+00:00").Code);
    }

    [Fact]
    public void A_local_time_in_the_spring_gap_is_SFC_SCHEMA_008()
    {
        Assert.Equal(DiagnosticCodes.SchemaNonexistentLocalTime, Parse("2010-03-28T02:30:00+01:00").Code);
        Assert.Equal(DiagnosticCodes.SchemaNonexistentLocalTime, Parse("2010-03-28T02:30:00+02:00").Code);
    }

    [Fact]
    public void The_playable_range_is_1900_to_2199_and_outside_it_is_SFC_SCHEMA_006()
    {
        Assert.Equal(WorldInstant.PlayableStart, Parse("1900-01-01T00:00:00+01:00").Instant);
        Assert.Equal(WorldInstant.PlayableEnd, Parse("2199-12-31T23:59:59.999+01:00").Instant);
        Assert.Equal(DiagnosticCodes.SchemaTimeOutOfRange, Parse("1899-12-31T23:59:59.999+01:00").Code);
        Assert.Equal(DiagnosticCodes.SchemaTimeOutOfRange, Parse("2200-01-01T00:00:00+01:00").Code);
        Assert.Equal(DiagnosticCodes.SchemaTimeOutOfRange, Parse("0001-01-01T00:00:00Z").Code);
        Assert.True(Parse("1899-12-31T23:59:59Z").Succeeded, "1899-12-31T23:59:59Z is 1900-01-01T00:59:59+01:00, inside the range");
    }
}
