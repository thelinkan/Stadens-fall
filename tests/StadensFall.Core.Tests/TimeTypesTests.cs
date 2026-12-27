using CsCheck;
using StadensFall.Core.Time;
using Xunit;
namespace StadensFall.Core.Tests;
/// <summary>A pure-managed civil-time rules fake with the fixed offset +01:00 (the golden-table adapter is tested in StadensFall.Time.Tests).</summary>
internal sealed class FixedOffsetRules : ICivilTimeRules
{
    public static readonly FixedOffsetRules Instance = new();
    private static readonly UtcOffset Plus1 = UtcOffset.FromSeconds(3600);
    public string PolicyName => "Fixed-test";
    public int PolicyVersion => 0;
    public string TzdbVersion => "none";
    public string DataIdentity => "fixed +01:00 fake";
    public UtcOffset OffsetAt(WorldInstant instant) => Plus1;
    public LocalTimeMapping ResolveLocal(CivilDateTime local) =>
        new LocalTimeMapping.Unique(new ZonedInstant(new WorldInstant(local.LocalEpochMilliseconds - 3_600_000L), Plus1));
    public WorldInstant StartOfDay(CivilDate date) => new((date.DaysSinceUnixEpoch * 86_400_000L) - 3_600_000L);
}
public class WorldInstantAndTimeKnownTests
{
    [Fact]
    public void Instants_compare_by_milliseconds_and_negative_values_are_valid()
    {
        Assert.True(new WorldInstant(-5) < new WorldInstant(-4));
        Assert.True(new WorldInstant(3) >= new WorldInstant(3));
        Assert.Equal(new WorldInstant(7), new WorldInstant(7));
    }
    [Fact]
    public void Arithmetic_is_checked_and_never_wraps()
    {
        Assert.Equal(new WorldInstant(15), new WorldInstant(10).PlusMilliseconds(5));
        Assert.Equal(new WorldInstant(5), new WorldInstant(10).MinusMilliseconds(5));
        Assert.Equal(-7L, new WorldInstant(3).MillisecondsSince(new WorldInstant(10)));
        Assert.Throws<OverflowException>(() => new WorldInstant(long.MaxValue).PlusMilliseconds(1));
        Assert.Throws<OverflowException>(() => new WorldInstant(long.MinValue).MinusMilliseconds(1));
        Assert.Throws<OverflowException>(() => new WorldInstant(long.MaxValue).MillisecondsSince(new WorldInstant(-1)));
    }
    [Fact]
    public void The_playable_range_has_the_contract_edges()
    {
        Assert.Equal(-2_208_992_400_000L, WorldInstant.PlayableStart.Milliseconds);
        Assert.Equal(7_258_114_799_999L, WorldInstant.PlayableEnd.Milliseconds);
        Assert.True(WorldInstant.PlayableStart.IsInPlayableRange());
        Assert.False(WorldInstant.PlayableStart.MinusMilliseconds(1).IsInPlayableRange());
        Assert.True(WorldInstant.PlayableEnd.IsInPlayableRange());
        Assert.False(WorldInstant.PlayableEnd.PlusMilliseconds(1).IsInPlayableRange());
    }
    [Fact]
    public void TimeKnown_requires_earliest_not_after_latest_through_its_factories()
    {
        Assert.True(TimeKnown.TryCreate(new WorldInstant(1), new WorldInstant(2), out var range));
        Assert.True(range.IsValid());
        Assert.False(range.IsExact());
        Assert.True(TimeKnown.Exact(new WorldInstant(5)).IsExact());
        Assert.Equal(TimeKnown.Exact(new WorldInstant(5)), TimeKnown.Create(new WorldInstant(5), new WorldInstant(5)));
        Assert.False(TimeKnown.TryCreate(new WorldInstant(3), new WorldInstant(2), out _));
        Assert.Throws<ArgumentException>(() => TimeKnown.Create(new WorldInstant(3), new WorldInstant(2)));
        Assert.False(new TimeKnown(new WorldInstant(3), new WorldInstant(2)).IsValid()); // the positional constructor keeps its task 2.3 shape
    }
    [Fact]
    public void TimeKnown_bounds_are_both_inclusive()
    {
        var range = TimeKnown.Create(new WorldInstant(10), new WorldInstant(20));
        Assert.False(range.Contains(new WorldInstant(9)));
        Assert.True(range.Contains(new WorldInstant(10)));
        Assert.True(range.Contains(new WorldInstant(20)));
        Assert.False(range.Contains(new WorldInstant(21)));
    }
}
public class TimeIntervalTests
{
    private static WorldInstant I(long ms) => new(ms);
    [Fact]
    public void A_bounded_interval_is_half_open()
    {
        var interval = TimeInterval.Between(I(10), I(20));
        Assert.False(interval.Contains(I(9)));
        Assert.True(interval.Contains(I(10)));
        Assert.True(interval.Contains(I(19)));
        Assert.False(interval.Contains(I(20)));
    }
    [Fact]
    public void An_empty_or_reversed_interval_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => TimeInterval.Between(I(10), I(10)));
        Assert.Throws<ArgumentException>(() => TimeInterval.Between(I(11), I(10)));
    }
    [Fact]
    public void Open_ends_are_explicit_and_unbounded_on_that_side()
    {
        var openEnd = TimeInterval.StartingAt(I(10));
        Assert.True(openEnd.HasOpenEnd);
        Assert.False(openEnd.HasOpenStart);
        Assert.False(openEnd.Contains(I(9)));
        Assert.True(openEnd.Contains(I(long.MaxValue)));
        var openStart = TimeInterval.EndingBefore(I(10));
        Assert.True(openStart.HasOpenStart);
        Assert.True(openStart.Contains(I(long.MinValue)));
        Assert.False(openStart.Contains(I(10)));
    }
    [Fact]
    public void Adjacent_intervals_do_not_overlap_and_exactly_one_contains_the_boundary()
    {
        var a = TimeInterval.Between(I(0), I(10));
        var b = TimeInterval.Between(I(10), I(20));
        Assert.False(a.Overlaps(b));
        Assert.False(b.Overlaps(a));
        Assert.False(a.Contains(I(10)));
        Assert.True(b.Contains(I(10)));
    }
    [Fact]
    public void Intervals_that_share_an_instant_overlap_including_open_ones()
    {
        var a = TimeInterval.Between(I(0), I(10));
        Assert.True(a.Overlaps(TimeInterval.Between(I(9), I(20))));
        Assert.True(a.Overlaps(TimeInterval.StartingAt(I(5))));
        Assert.False(a.Overlaps(TimeInterval.StartingAt(I(10))));
        Assert.True(a.Overlaps(TimeInterval.EndingBefore(I(1))));
        Assert.False(a.Overlaps(TimeInterval.EndingBefore(I(0))));
        Assert.True(TimeInterval.StartingAt(I(0)).Overlaps(TimeInterval.EndingBefore(I(1))));
    }
    [Fact]
    public void Property_overlap_is_symmetric_and_matches_a_shared_instant()
    {
        var bounds = Gen.Long[-20, 20];
        Gen.Select(bounds, bounds, bounds, bounds, (a, b, c, d) => (a, b, c, d)).Where(t => t.a < t.b && t.c < t.d).Sample(t =>
        {
            var x = TimeInterval.Between(I(t.a), I(t.b));
            var y = TimeInterval.Between(I(t.c), I(t.d));
            var shared = Enumerable.Range(-25, 51).Any(i => x.Contains(I(i)) && y.Contains(I(i)));
            return x.Overlaps(y) == y.Overlaps(x) && x.Overlaps(y) == shared;
        }, iter: 500);
    }
}
public class CivilDateTests
{
    [Fact]
    public void The_representation_covers_year_1_to_year_9999()
    {
        Assert.Equal("0001-01-01", CivilDate.MinValue.ToString());
        Assert.Equal("9999-12-31", CivilDate.MaxValue.ToString());
        Assert.Equal(default, CivilDate.MinValue);
        Assert.Equal(-719_162, CivilDate.MinValue.DaysSinceUnixEpoch);
        Assert.Equal(2_932_896, CivilDate.MaxValue.DaysSinceUnixEpoch);
        Assert.False(CivilDate.TryCreate(0, 12, 31, out _));
        Assert.False(CivilDate.TryCreate(10000, 1, 1, out _));
        Assert.False(CivilDate.MinValue.TryAddDays(-1, out _));
        Assert.False(CivilDate.MaxValue.TryAddDays(1, out _));
        Assert.False(CivilDate.TryFromDaysSinceUnixEpoch(-719_163, out _));
        Assert.False(CivilDate.TryFromDaysSinceUnixEpoch(2_932_897, out _));
    }
    [Theory]
    [InlineData(1900, false)]
    [InlineData(2000, true)]
    [InlineData(2024, true)]
    [InlineData(2096, true)]
    [InlineData(2100, false)]
    [InlineData(2023, false)]
    [InlineData(1, false)]
    [InlineData(4, true)]
    public void Leap_years_follow_the_proleptic_Gregorian_rule(int year, bool leap)
    {
        Assert.Equal(leap, CivilDate.IsLeapYear(year));
        Assert.Equal(leap, CivilDate.TryCreate(year, 2, 29, out _));
        Assert.Equal(leap ? 29 : 28, CivilDate.DaysInMonth(year, 2));
    }
    [Theory]
    [InlineData(2023, 2, 29)]
    [InlineData(2024, 4, 31)]
    [InlineData(2024, 0, 1)]
    [InlineData(2024, 13, 1)]
    [InlineData(2024, 1, 0)]
    public void Impossible_dates_are_rejected(int year, int month, int day)
    {
        Assert.False(CivilDate.TryCreate(year, month, day, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => CivilDate.Create(year, month, day));
    }
    [Fact]
    public void Day_arithmetic_crosses_month_year_and_leap_day_boundaries()
    {
        Assert.Equal(CivilDate.Create(2024, 2, 29), CivilDate.Create(2024, 2, 28).AddDays(1));
        Assert.Equal(CivilDate.Create(2023, 3, 1), CivilDate.Create(2023, 2, 28).AddDays(1));
        Assert.Equal(CivilDate.Create(2025, 1, 1), CivilDate.Create(2024, 12, 31).AddDays(1));
        Assert.Equal(CivilDate.Create(1969, 12, 31), CivilDate.Create(1970, 1, 1).AddDays(-1));
        Assert.Equal(0, CivilDate.Create(1970, 1, 1).DaysSinceUnixEpoch);
        Assert.Equal(-1, CivilDate.Create(1969, 12, 31).DaysSinceUnixEpoch);
        Assert.True(CivilDate.Create(2024, 2, 29) < CivilDate.Create(2024, 3, 1));
    }
    [Fact]
    public void Property_every_day_number_round_trips_through_year_month_day()
    {
        Gen.Int[-719_162, 2_932_896].Sample(days =>
        {
            Assert.True(CivilDate.TryFromDaysSinceUnixEpoch(days, out var date));
            return CivilDate.TryCreate(date.Year, date.Month, date.Day, out var again) && again == date && again.DaysSinceUnixEpoch == days;
        }, iter: 1000);
    }
}
public class CivilDateTimeAndOffsetTests
{
    [Fact]
    public void Time_of_day_is_validated_without_24_00_or_leap_seconds()
    {
        var date = CivilDate.Create(2024, 1, 1);
        Assert.True(CivilDateTime.TryCreate(date, 23, 59, 59, 999, out _));
        Assert.False(CivilDateTime.TryCreate(date, 24, 0, 0, 0, out _));
        Assert.False(CivilDateTime.TryCreate(date, 0, 60, 0, 0, out _));
        Assert.False(CivilDateTime.TryCreate(date, 0, 0, 60, 0, out _));
        Assert.False(CivilDateTime.TryCreate(date, 0, 0, 0, 1000, out _));
        Assert.False(CivilDateTime.TryCreate(date, -1, 0, 0, 0, out _));
    }
    [Fact]
    public void Local_epoch_milliseconds_round_trip_including_negative_values()
    {
        Assert.Equal(0, CivilDateTime.Create(CivilDate.Create(1970, 1, 1), 0, 0).LocalEpochMilliseconds);
        Assert.Equal(-1, CivilDateTime.Create(CivilDate.Create(1969, 12, 31), 23, 59, 59, 999).LocalEpochMilliseconds);
        Gen.Long[-62_135_596_800_000L, 253_402_300_799_999L].Sample(ms =>
            CivilDateTime.TryFromLocalEpochMilliseconds(ms, out var local) && local.LocalEpochMilliseconds == ms, iter: 1000);
        Assert.False(CivilDateTime.TryFromLocalEpochMilliseconds(-62_135_596_800_001L, out _));
        Assert.False(CivilDateTime.TryFromLocalEpochMilliseconds(253_402_300_800_000L, out _));
    }
    [Fact]
    public void Offsets_print_with_sign_and_only_show_seconds_when_present()
    {
        Assert.Equal("+01:00", UtcOffset.FromSeconds(3600).ToString());
        Assert.Equal("+02:00", UtcOffset.FromSeconds(7200).ToString());
        Assert.Equal("-05:30", UtcOffset.FromSeconds(-19800).ToString());
        Assert.Equal("+01:00:14", UtcOffset.FromSeconds(3614).ToString());
        Assert.Equal("+00:00", UtcOffset.Zero.ToString());
        Assert.False(UtcOffset.TryFromSeconds(86_400, out _));
        Assert.False(UtcOffset.TryFromSeconds(-86_400, out _));
    }
    [Fact]
    public void An_authored_Z_is_read_as_UTC_without_rules()
    {
        Assert.Equal(new WorldInstant(1_288_488_600_000L), CivilDateTime.Create(CivilDate.Create(2010, 10, 31), 1, 30).AsUtcInstant());
    }
    [Fact]
    public void Exact_resolution_with_the_fake_rules_checks_the_offset()
    {
        var local = CivilDateTime.Create(CivilDate.Create(2024, 6, 1), 12, 0);
        Assert.Equal(new ExactTimeResolution.Resolved(new WorldInstant(local.LocalEpochMilliseconds - 3_600_000L)), FixedOffsetRules.Instance.ResolveExact(local, UtcOffset.FromSeconds(3600)));
        var mismatch = Assert.IsType<ExactTimeResolution.OffsetMismatch>(FixedOffsetRules.Instance.ResolveExact(local, UtcOffset.FromSeconds(7200)));
        Assert.Equal([UtcOffset.FromSeconds(3600)], mismatch.ValidOffsets);
        Assert.Equal(local, FixedOffsetRules.Instance.ToLocal(new WorldInstant(local.LocalEpochMilliseconds - 3_600_000L)));
    }
}
