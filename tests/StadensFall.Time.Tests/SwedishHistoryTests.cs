using StadensFall.Core.Time;
using Xunit;
namespace StadensFall.Time.Tests;
/// <summary>
/// Swedish historical reference tests, 1900 to 1980 (contracts 7.3.2 and 7.9, Owner decision 2026-12-22).
/// Expected values are derived by hand from the IANA tz database release 2026f (<c>tzdata2026f.tar.gz</c>, SHA-256
/// 01B4A91C...3D), not from the code under test. Sources, with line numbers in the files of that tarball:
/// <code>
/// backzone 1561: Zone Europe/Stockholm  1:12:12 -    LMT   1879 Jan  1
/// backzone 1562:                        1:00:14 -    SET   1900 Jan  1 # Swedish Time
/// backzone 1563:                        1:00    -    CET   1916 May 14 23:00
/// backzone 1564:                        1:00    1:00 CEST  1916 Oct  1  1:00
/// backzone 1565:                        1:00    -    CET   1980
/// backzone 1566:                        1:00    EU   CE%sT
/// europe    586: Rule EU 1977 1980 - Apr Sun>=1  1:00u 1:00 S
/// europe    587: Rule EU 1977 only - Sep lastSun 1:00u 0 -
/// europe    588: Rule EU 1978 only - Oct  1      1:00u 0 -
/// europe    589: Rule EU 1979 1995 - Sep lastSun 1:00u 0 -
/// europe    590: Rule EU 1981 max  - Mar lastSun 1:00u 1:00 S
/// europe    591: Rule EU 1996 max  - Oct lastSun 1:00u 0 -
/// backzone 1535-1538 (comments): 1916 summer time began 1916-05-15 00:00 (clocks set at 05-14 23:00) and ended 1916-09-30 (law)
/// backzone 1550-1556 (comments): clocks set back at 1916-10-01 01:00 summer time (Dagens Nyheter, 1916-10-01)
/// </code>
/// Derivation. Line 1562 until 1900-01-01 00:00 SET (+01:00:14) = 1899-12-31T22:59:46Z, then CET +01:00 (line 1563).
/// Line 1563 ends 1916-05-14 23:00 CET = 22:00Z. Line 1564 (CEST +02:00) ends 1916-10-01 01:00 CEST = 1916-09-30T23:00Z.
/// Line 1565 is CET +01:00 until 1980-01-01 00:00 CET. From line 1566 the EU rules apply: 1980 summer time starts on the first Sunday
/// on or after 1 April (1980-04-06) at 01:00Z (line 586) and ends on the last Sunday of September (1980-09-28) at 01:00Z (line 589).
/// </summary>
public class SwedishHistoryTests
{
    private static ICivilTimeRules Rules => T.Rules;
    [Fact]
    public void Playable_start_1900_has_standard_time_plus_one_hour()
    {
        // Line 1562 ends 1900 Jan 1 00:00 SET = 1899-12-31T22:59:46Z; CET (+01:00) follows (line 1563).
        Assert.Equal(T.Off(1), Rules.OffsetAt(T.Utc("1899-12-31T23:00:00Z")));
        Assert.Equal(T.Off(1), Rules.OffsetAt(T.Utc("1899-12-31T22:59:59.999Z")));
        Assert.Equal(T.Off(1), Rules.OffsetAt(T.Utc("1900-01-01T00:00:00Z")));
        // Line 1562: before that, Swedish Time +01:00:14, with the real second-level offset (not Berlin's +00:53:28 LMT until 1893).
        Assert.Equal(UtcOffset.FromSeconds((3600) + 14), Rules.OffsetAt(T.Utc("1899-12-31T22:59:45Z")));
    }
    [Fact]
    public void Sweden_is_not_Berlin_before_1900()
    {
        // Line 1561/1562: Swedish Time +01:00:14 from 1879 (Berlin's data has +00:53:28 until 1893-03-31T23:06:32Z, +01:00 after).
        Assert.Equal(UtcOffset.FromSeconds(3600 + 14), Rules.OffsetAt(T.Utc("1890-01-01T00:00:00Z")));
        Assert.Equal(UtcOffset.FromSeconds((3600 + (12 * 60)) + 12), Rules.OffsetAt(T.Utc("1870-01-01T00:00:00Z"))); // line 1561, LMT 1:12:12
    }
    [Theory]
    [InlineData("1916-05-14T21:59:59.999Z", 1)] // last millisecond of CET (line 1563 ends 1916 May 14 23:00 CET = 22:00Z)
    [InlineData("1916-05-14T22:00:00Z", 2)]     // first instant of CEST (line 1564)
    [InlineData("1916-06-01T00:00:00Z", 2)]
    [InlineData("1916-09-30T22:59:59.999Z", 2)] // last millisecond of CEST (line 1564 ends 1916 Oct 1 1:00 CEST = 1916-09-30T23:00Z)
    [InlineData("1916-09-30T23:00:00Z", 1)]     // back to CET (line 1565)
    [InlineData("1916-10-01T00:00:00Z", 1)]
    public void The_summer_time_of_1916_runs_from_May_to_the_start_of_October(string utc, int expectedHours) =>
        Assert.Equal(T.Off(expectedHours), Rules.OffsetAt(T.Utc(utc)));
    [Theory]
    [InlineData("1917-06-01T00:00:00Z")] // Berlin (and the old embedded data) has +02:00 here (summer time 1917-04-16..09-17)
    [InlineData("1918-06-01T00:00:00Z")] // Berlin: +02:00
    [InlineData("1919-06-01T00:00:00Z")]
    [InlineData("1930-07-01T00:00:00Z")]
    [InlineData("1940-06-01T00:00:00Z")] // Berlin: +02:00 (1940-04-01 onwards)
    [InlineData("1943-06-01T00:00:00Z")] // Berlin: +02:00
    [InlineData("1944-06-01T00:00:00Z")]
    [InlineData("1945-06-01T00:00:00Z")] // Berlin: +03:00 (Soviet zone, 1945-05-24) and the old embedded data: +03:00
    [InlineData("1946-06-01T00:00:00Z")]
    [InlineData("1947-06-01T00:00:00Z")]
    [InlineData("1948-06-01T00:00:00Z")]
    [InlineData("1949-06-01T00:00:00Z")]
    [InlineData("1950-06-01T00:00:00Z")]
    [InlineData("1960-07-01T00:00:00Z")]
    [InlineData("1970-07-01T00:00:00Z")]
    [InlineData("1979-06-01T00:00:00Z")]
    [InlineData("1979-12-31T22:59:59.999Z")] // line 1565: CET until 1980-01-01 00:00 CET = 1979-12-31T23:00Z
    public void There_is_no_summer_time_between_1917_and_1979_line_1565(string utc) =>
        Assert.Equal(T.Off(1), Rules.OffsetAt(T.Utc(utc)));
    [Fact]
    public void Every_month_of_1917_to_1979_is_plus_one_hour()
    {
        for (var year = 1917; year <= 1979; year++)
        {
            for (var month = 1; month <= 12; month++)
            {
                var instant = T.Utc(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{year:0000}-{month:00}-15T12:00:00Z"));
                Assert.Equal(T.Off(1), Rules.OffsetAt(instant));
            }
        }
    }
    [Theory]
    [InlineData("1980-01-01T00:00:00Z", 1)]
    [InlineData("1980-04-06T00:59:59.999Z", 1)] // line 586: first Sunday on or after 1 April 1980 is 6 April, 01:00Z
    [InlineData("1980-04-06T01:00:00Z", 2)]
    [InlineData("1980-06-01T00:00:00Z", 2)]
    [InlineData("1980-09-28T00:59:59.999Z", 2)] // line 589: last Sunday of September 1980 is 28 September, 01:00Z
    [InlineData("1980-09-28T01:00:00Z", 1)]
    [InlineData("1980-12-31T23:00:00Z", 1)]
    public void The_EU_summer_time_starts_in_1980(string utc, int expectedHours) =>
        Assert.Equal(T.Off(expectedHours), Rules.OffsetAt(T.Utc(utc)));
    [Fact]
    public void The_local_times_around_the_1916_transitions_follow_the_data()
    {
        // Spring 1916: CET until local 23:00 on 14 May, then the clock shows 00:00 on 15 May (backzone 1535-1537). Local 14 May 23:00..23:59:59.999 does not exist.
        var gap = Assert.IsType<LocalTimeMapping.Nonexistent>(Rules.ResolveLocal(T.L(1916, 5, 14, 23, 30)));
        Assert.Equal(T.Utc("1916-05-14T22:00:00Z"), gap.Transition);
        Assert.Equal(T.Off(1), gap.OffsetBefore);
        Assert.Equal(T.Off(2), gap.OffsetAfter);
        // The hour after local 00:00 of 15 May is still a unique time (+02:00).
        var after = Assert.IsType<LocalTimeMapping.Unique>(Rules.ResolveLocal(T.L(1916, 5, 15, 0, 0)));
        Assert.Equal(T.Utc("1916-05-14T22:00:00Z"), after.Value.Instant);
        // Autumn 1916: the clocks were set back at 01:00 summer time, so local 00:00..00:59:59.999 on 1 October occurs twice (backzone 1550-1556).
        var overlap = Assert.IsType<LocalTimeMapping.Ambiguous>(Rules.ResolveLocal(T.L(1916, 10, 1, 0, 30)));
        Assert.Equal(new ZonedInstant(T.Utc("1916-09-30T22:30:00Z"), T.Off(2)), overlap.Earlier);
        Assert.Equal(new ZonedInstant(T.Utc("1916-09-30T23:30:00Z"), T.Off(1)), overlap.Later);
    }
    [Fact]
    public void A_summer_offset_in_a_year_without_summer_time_is_rejected()
    {
        // 1917-06-01T12:00+02:00 existed in Berlin, not in Sweden: the offset mismatch names +01:00.
        var result = Assert.IsType<ExactTimeResolution.OffsetMismatch>(Rules.ResolveExact(T.L(1917, 6, 1, 12), T.Off(2)));
        Assert.Equal([T.Off(1)], result.ValidOffsets);
        Assert.IsType<ExactTimeResolution.Resolved>(Rules.ResolveExact(T.L(1917, 6, 1, 12), T.Off(1)));
        // 1945: +03:00 is Berlin's Soviet-zone time and never Swedish.
        Assert.IsType<ExactTimeResolution.OffsetMismatch>(Rules.ResolveExact(T.L(1945, 6, 1, 12), T.Off(3)));
    }
    [Fact]
    public void The_start_of_day_follows_the_1916_data()
    {
        // 1916-06-01T00:00+02:00
        Assert.Equal(T.Utc("1916-05-31T22:00:00Z"), Rules.StartOfDay(T.D(1916, 6, 1)));
        // 1917-06-01T00:00+01:00 (no summer time)
        Assert.Equal(T.Utc("1917-05-31T23:00:00Z"), Rules.StartOfDay(T.D(1917, 6, 1)));
        // 1 October 1916 starts in the repeated hour: the first (earlier) midnight is +02:00.
        Assert.Equal(T.Utc("1916-09-30T22:00:00Z"), Rules.StartOfDay(T.D(1916, 10, 1)));
    }
}
