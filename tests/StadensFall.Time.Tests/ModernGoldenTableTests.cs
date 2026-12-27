using System.Globalization;
using StadensFall.Core.Time;
using Xunit;
namespace StadensFall.Time.Tests;
/// <summary>
/// The modern golden table for Europe/Stockholm (contracts 7.9, OD-15 Q1). The expected values are fixed literals derived from the
/// EU rule (tz database 2026f, europe lines 586-591): summer time starts at 01:00Z on the last Sunday of March (the first Sunday
/// of April in 1980) and ends at 01:00Z on the last Sunday of September until 1995 and of October from 1996. The same tests run on
/// Windows locally and on ubuntu-24.04 in CI and must give identical results (cross-platform identity is verified by that CI run).
/// </summary>
public class ModernGoldenTableTests
{
    private static ICivilTimeRules Rules => T.Rules;
    public static TheoryData<int, string, string> Transitions => new()
    {
        { 1980, "1980-04-06T01:00:00Z", "1980-09-28T01:00:00Z" },
        { 1981, "1981-03-29T01:00:00Z", "1981-09-27T01:00:00Z" },
        { 1995, "1995-03-26T01:00:00Z", "1995-09-24T01:00:00Z" },
        { 1996, "1996-03-31T01:00:00Z", "1996-10-27T01:00:00Z" },
        { 2010, "2010-03-28T01:00:00Z", "2010-10-31T01:00:00Z" },
        { 2024, "2024-03-31T01:00:00Z", "2024-10-27T01:00:00Z" },
        { 2031, "2031-03-30T01:00:00Z", "2031-10-26T01:00:00Z" },
        { 2100, "2100-03-28T01:00:00Z", "2100-10-31T01:00:00Z" },
        { 2199, "2199-03-31T01:00:00Z", "2199-10-27T01:00:00Z" },
    };
    [Theory]
    [MemberData(nameof(Transitions))]
    public void Both_transitions_belong_to_the_new_offset_and_one_millisecond_either_side_is_exact(int year, string springUtc, string autumnUtc)
    {
        Assert.Equal(year, int.Parse(springUtc[..4], CultureInfo.InvariantCulture));
        var spring = T.Utc(springUtc);
        var autumn = T.Utc(autumnUtc);
        Assert.Equal(T.Off(1), Rules.OffsetAt(spring.MinusMilliseconds(1)));
        Assert.Equal(T.Off(2), Rules.OffsetAt(spring));
        Assert.Equal(T.Off(2), Rules.OffsetAt(spring.PlusMilliseconds(1)));
        Assert.Equal(T.Off(2), Rules.OffsetAt(autumn.MinusMilliseconds(1)));
        Assert.Equal(T.Off(1), Rules.OffsetAt(autumn));
        Assert.Equal(T.Off(1), Rules.OffsetAt(autumn.PlusMilliseconds(1)));
    }
    [Theory]
    [MemberData(nameof(Transitions))]
    public void The_gap_and_the_overlap_of_every_listed_year_map_as_expected(int year, string springUtc, string autumnUtc)
    {
        var spring = T.Utc(springUtc);
        var autumn = T.Utc(autumnUtc);
        // Both changes happen at 01:00Z in every listed year (EU rule), so the gap and the overlap are local 02:00..02:59:59.999 on the Sunday.
        var springLocal = spring.PlusMilliseconds(3_600_000L); // 02:00 local before the change (01:00Z + 1h)
        var springDay = DayOf(springLocal);
        var gap = Assert.IsType<LocalTimeMapping.Nonexistent>(Rules.ResolveLocal(T.L(springDay.Year, springDay.Month, springDay.Day, 2, 30)));
        Assert.Equal(spring, gap.Transition);
        Assert.Equal(T.Off(1), gap.OffsetBefore);
        Assert.Equal(T.Off(2), gap.OffsetAfter);
        var autumnDay = DayOf(autumn.PlusMilliseconds(3_600_000L)); // local date at 02:00 CET after the change
        var overlap = Assert.IsType<LocalTimeMapping.Ambiguous>(Rules.ResolveLocal(T.L(autumnDay.Year, autumnDay.Month, autumnDay.Day, 2, 30)));
        Assert.Equal(new ZonedInstant(autumn.MinusMilliseconds(30 * 60_000L), T.Off(2)), overlap.Earlier);
        Assert.Equal(new ZonedInstant(autumn.PlusMilliseconds(30 * 60_000L), T.Off(1)), overlap.Later);
        Assert.True(year >= 1980);
    }
    private static (int Year, int Month, int Day) DayOf(WorldInstant instantAsLocalEpoch)
    {
        Assert.True(CivilDateTime.TryFromLocalEpochMilliseconds(instantAsLocalEpoch.Milliseconds, out var local));
        return (local.Date.Year, local.Date.Month, local.Date.Day);
    }
    [Fact]
    public void The_2010_spring_gap_matches_the_task_2_1_probe()
    {
        Assert.IsType<LocalTimeMapping.Unique>(Rules.ResolveLocal(T.L(2010, 3, 28, 1, 59, 59)));
        Assert.IsType<LocalTimeMapping.Nonexistent>(Rules.ResolveLocal(T.L(2010, 3, 28, 2, 0, 0)));
        Assert.IsType<LocalTimeMapping.Nonexistent>(Rules.ResolveLocal(T.L(2010, 3, 28, 2, 30, 0)));
        Assert.IsType<LocalTimeMapping.Nonexistent>(Rules.ResolveLocal(T.L(2010, 3, 28, 2, 59, 59, 999)));
        var after = Assert.IsType<LocalTimeMapping.Unique>(Rules.ResolveLocal(T.L(2010, 3, 28, 3, 0, 0)));
        Assert.Equal(new ZonedInstant(new WorldInstant(1_269_738_000_000L), T.Off(2)), after.Value);
    }
    [Fact]
    public void The_2010_autumn_overlap_matches_the_task_2_1_probe()
    {
        Assert.Equal(T.Off(2), Assert.IsType<LocalTimeMapping.Unique>(Rules.ResolveLocal(T.L(2010, 10, 31, 1, 59, 59))).Value.Offset);
        var overlap = Assert.IsType<LocalTimeMapping.Ambiguous>(Rules.ResolveLocal(T.L(2010, 10, 31, 2, 30, 0)));
        Assert.Equal(new ZonedInstant(new WorldInstant(1_288_485_000_000L), T.Off(2)), overlap.Earlier); // 2010-10-31T00:30:00Z
        Assert.Equal(new ZonedInstant(new WorldInstant(1_288_488_600_000L), T.Off(1)), overlap.Later);   // 2010-10-31T01:30:00Z
        Assert.IsType<LocalTimeMapping.Ambiguous>(Rules.ResolveLocal(T.L(2010, 10, 31, 2, 0, 0)));
        Assert.IsType<LocalTimeMapping.Ambiguous>(Rules.ResolveLocal(T.L(2010, 10, 31, 2, 59, 59, 999)));
        Assert.Equal(T.Off(1), Assert.IsType<LocalTimeMapping.Unique>(Rules.ResolveLocal(T.L(2010, 10, 31, 3, 0, 0))).Value.Offset);
    }
    [Fact]
    public void Civil_days_are_23_24_or_25_hours_long()
    {
        // Spring 2024-03-31: 23 hours. Autumn 2024-10-27: 25 hours. An ordinary day: 24 hours. Leap day 2024-02-29: 24 hours.
        Assert.Equal(new WorldInstant(1_711_839_600_000L), Rules.StartOfDay(T.D(2024, 3, 31)));  // 2024-03-30T23:00Z
        Assert.Equal(new WorldInstant(1_711_922_400_000L), Rules.StartOfDay(T.D(2024, 4, 1)));   // 2024-03-31T22:00Z
        Assert.Equal(23 * 3_600_000L, Rules.StartOfDay(T.D(2024, 4, 1)).MillisecondsSince(Rules.StartOfDay(T.D(2024, 3, 31))));
        Assert.Equal(new WorldInstant(1_729_980_000_000L), Rules.StartOfDay(T.D(2024, 10, 27))); // 2024-10-26T22:00Z
        Assert.Equal(new WorldInstant(1_730_070_000_000L), Rules.StartOfDay(T.D(2024, 10, 28))); // 2024-10-27T23:00Z
        Assert.Equal(25 * 3_600_000L, Rules.StartOfDay(T.D(2024, 10, 28)).MillisecondsSince(Rules.StartOfDay(T.D(2024, 10, 27))));
        Assert.Equal(new WorldInstant(1_709_161_200_000L), Rules.StartOfDay(T.D(2024, 2, 29)));  // 2024-02-28T23:00Z
        Assert.Equal(new WorldInstant(1_709_247_600_000L), Rules.StartOfDay(T.D(2024, 3, 1)));   // 2024-02-29T23:00Z
        Assert.Equal(24 * 3_600_000L, Rules.StartOfDay(T.D(2024, 3, 1)).MillisecondsSince(Rules.StartOfDay(T.D(2024, 2, 29))));
    }
    [Fact]
    public void Midnight_and_date_boundaries_differ_between_UTC_and_Stockholm()
    {
        // 2024-12-31T23:30Z is already 2025-01-01 in Stockholm (+01:00): the year-end boundary.
        var local = Rules.ToLocal(T.Utc("2024-12-31T23:30:00Z"));
        Assert.Equal(T.L(2025, 1, 1, 0, 30), local);
        // 2024-06-30T22:00Z is 2024-07-01T00:00+02:00, the start of July in Stockholm.
        Assert.Equal(T.Utc("2024-06-30T22:00:00Z"), Rules.StartOfDay(T.D(2024, 7, 1)));
        // 23:59:59.999 local on 28 February 2023 and 29 February 2024 are the last millisecond of their month-end days.
        Assert.Equal(T.L(2023, 2, 28, 23, 59, 59, 999), Rules.ToLocal(Rules.StartOfDay(T.D(2023, 3, 1)).MinusMilliseconds(1)));
        Assert.Equal(T.L(2024, 2, 29, 23, 59, 59, 999), Rules.ToLocal(Rules.StartOfDay(T.D(2024, 3, 1)).MinusMilliseconds(1)));
        Assert.Equal(T.L(2024, 12, 31, 23, 59, 59, 999), Rules.ToLocal(Rules.StartOfDay(T.D(2025, 1, 1)).MinusMilliseconds(1)));
    }
    [Fact]
    public void An_exact_timestamp_needs_the_matching_offset()
    {
        // 2010-10-31T02:30 is ambiguous: the offset disambiguates and gives two different instants (contracts 7.4).
        var summer = Assert.IsType<ExactTimeResolution.Resolved>(Rules.ResolveExact(T.L(2010, 10, 31, 2, 30), T.Off(2)));
        var winter = Assert.IsType<ExactTimeResolution.Resolved>(Rules.ResolveExact(T.L(2010, 10, 31, 2, 30), T.Off(1)));
        Assert.Equal(new WorldInstant(1_288_485_000_000L), summer.Instant);
        Assert.Equal(new WorldInstant(1_288_488_600_000L), winter.Instant);
        // "+00:00" is a numeric offset that Stockholm never has, so it is a mismatch. "Z" is not a local time: it is read as UTC directly.
        Assert.IsType<ExactTimeResolution.OffsetMismatch>(Rules.ResolveExact(T.L(2010, 10, 31, 2, 30), UtcOffset.Zero));
        Assert.Equal(new WorldInstant(1_288_488_600_000L), T.L(2010, 10, 31, 1, 30).AsUtcInstant());
        // A wrong offset names the valid ones, here both for the ambiguous time.
        var mismatch = Assert.IsType<ExactTimeResolution.OffsetMismatch>(Rules.ResolveExact(T.L(2010, 10, 31, 2, 30), T.Off(3)));
        Assert.Equal([T.Off(2), T.Off(1)], mismatch.ValidOffsets);
        // A winter time with a summer offset.
        var winterWrong = Assert.IsType<ExactTimeResolution.OffsetMismatch>(Rules.ResolveExact(T.L(2024, 1, 15, 12), T.Off(2)));
        Assert.Equal([T.Off(1)], winterWrong.ValidOffsets);
    }
    [Fact]
    public void A_nonexistent_local_time_is_rejected_whatever_the_offset()
    {
        foreach (var offset in new[] { T.Off(1), T.Off(2), UtcOffset.Zero })
        {
            var result = Assert.IsType<ExactTimeResolution.NonexistentLocalTime>(Rules.ResolveExact(T.L(2010, 3, 28, 2, 30), offset));
            Assert.Equal(new WorldInstant(1_269_738_000_000L), result.Transition);
        }
    }
    [Fact]
    public void Results_do_not_depend_on_the_current_culture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            foreach (var name in new[] { "sv-SE", "en-US", "th-TH" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
                Assert.Equal(T.Off(2), Rules.OffsetAt(T.Utc("2024-07-01T00:00:00Z")));
                Assert.Equal(new WorldInstant(1_711_839_600_000L), Rules.StartOfDay(T.D(2024, 3, 31)));
                Assert.Equal("2024-03-31", T.D(2024, 3, 31).ToString());
                Assert.Equal("2024-03-31T02:30:00.123", T.L(2024, 3, 31, 2, 30, 0, 123).ToString());
                Assert.Equal("+01:00", T.Off(1).ToString());
                Assert.Equal(T.Utc("2010-03-28T01:00:00Z"), new WorldInstant(1_269_738_000_000L));
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
