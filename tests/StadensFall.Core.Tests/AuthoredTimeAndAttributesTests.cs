using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;
using Xunit;
namespace StadensFall.Core.Tests;
public class AuthoredTimeTests
{
    private static readonly ICivilTimeRules Rules = FixedOffsetRules.Instance;
    private static WorldInstant I(long ms) => new(ms);
    private static AuthoredTimeError Error(Func<AuthoredTime> create) => Assert.Throws<AuthoredTimeException>(create).Error;
    [Fact]
    public void Each_form_keeps_its_authored_precision()
    {
        Assert.Equal(TimePrecision.Exact, AuthoredTime.Exact(I(0)).Precision);
        Assert.Equal(TimePrecision.Day, AuthoredTime.OfDay(CivilDate.Create(2024, 2, 29)).Precision);
        Assert.Equal(TimePrecision.Month, AuthoredTime.OfMonth(2024, 2).Precision);
        Assert.Equal(TimePrecision.Year, AuthoredTime.OfYear(2024).Precision);
        Assert.Equal(TimePrecision.Approximate, AuthoredTime.Approximate(I(0), 30).Precision);
        Assert.Equal(TimePrecision.Interval, AuthoredTime.Between(I(0), I(1)).Precision);
    }
    [Fact]
    public void Exact_approximate_and_interval_times_must_be_in_the_playable_range()
    {
        Assert.Equal(AuthoredTimeError.OutOfPlayableRange, Error(() => AuthoredTime.Exact(WorldInstant.PlayableStart.MinusMilliseconds(1))));
        Assert.Equal(AuthoredTimeError.OutOfPlayableRange, Error(() => AuthoredTime.Exact(WorldInstant.PlayableEnd.PlusMilliseconds(1))));
        Assert.Equal(AuthoredTimeError.OutOfPlayableRange, Error(() => AuthoredTime.Approximate(WorldInstant.PlayableEnd.PlusMilliseconds(1), 5)));
        Assert.Equal(AuthoredTimeError.OutOfPlayableRange, Error(() => AuthoredTime.Between(WorldInstant.PlayableStart.MinusMilliseconds(1), I(0))));
        Assert.Equal(TimeKnown.Exact(WorldInstant.PlayableStart), AuthoredTime.Exact(WorldInstant.PlayableStart).ToTimeKnown(Rules));
        Assert.Equal(TimeKnown.Exact(WorldInstant.PlayableEnd), AuthoredTime.Exact(WorldInstant.PlayableEnd).ToTimeKnown(Rules));
    }
    [Fact]
    public void Dates_months_and_years_accept_year_1_up_to_2199_12_31()
    {
        AuthoredTime.OfDay(CivilDate.MinValue);
        AuthoredTime.OfDay(CivilDate.Create(2199, 12, 31));
        AuthoredTime.OfMonth(1, 1);
        AuthoredTime.OfMonth(2199, 12);
        AuthoredTime.OfYear(1);
        AuthoredTime.OfYear(2199);
        Assert.Equal(AuthoredTimeError.OutOfDateRange, Error(() => AuthoredTime.OfDay(CivilDate.Create(2200, 1, 1))));
        Assert.Equal(AuthoredTimeError.OutOfDateRange, Error(() => AuthoredTime.OfMonth(2200, 1)));
        Assert.Equal(AuthoredTimeError.OutOfDateRange, Error(() => AuthoredTime.OfMonth(0, 12)));
        Assert.Equal(AuthoredTimeError.OutOfDateRange, Error(() => AuthoredTime.OfYear(2200)));
        Assert.Equal(AuthoredTimeError.OutOfDateRange, Error(() => AuthoredTime.OfYear(0)));
        Assert.Equal(AuthoredTimeError.InvalidDate, Error(() => AuthoredTime.OfMonth(2024, 13)));
        Assert.Equal(AuthoredTimeError.InvalidDate, Error(() => AuthoredTime.OfMonth(2024, 0)));
    }
    [Fact]
    public void The_tolerance_is_1_to_1440_minutes_and_between_needs_strictly_ordered_bounds()
    {
        Assert.Equal(AuthoredTimeError.InvalidTolerance, Error(() => AuthoredTime.Approximate(I(0), 0)));
        Assert.Equal(AuthoredTimeError.InvalidTolerance, Error(() => AuthoredTime.Approximate(I(0), 1441)));
        Assert.Equal(new TimeKnown(I(-60_000), I(60_000)), AuthoredTime.Approximate(I(0), 1).ToTimeKnown(Rules));
        Assert.Equal(new TimeKnown(I(-86_400_000), I(86_400_000)), AuthoredTime.Approximate(I(0), 1440).ToTimeKnown(Rules));
        Assert.Equal(AuthoredTimeError.BoundsNotOrdered, Error(() => AuthoredTime.Between(I(5), I(5))));
        Assert.Equal(AuthoredTimeError.BoundsNotOrdered, Error(() => AuthoredTime.Between(I(6), I(5))));
    }
    [Fact]
    public void Day_month_and_year_ranges_follow_the_contract_table_with_the_fake_rules()
    {
        // fixed +01:00: day 2024-02-29 is 2024-02-28T23:00Z .. 2024-02-29T22:59:59.999Z
        Assert.Equal(new TimeKnown(I(1_709_161_200_000L), I(1_709_247_599_999L)), AuthoredTime.OfDay(CivilDate.Create(2024, 2, 29)).ToTimeKnown(Rules));
        // month February 2024 (leap): to the last millisecond before 1 March
        Assert.Equal(new TimeKnown(I(1_706_742_000_000L), I(1_709_247_599_999L)), AuthoredTime.OfMonth(2024, 2).ToTimeKnown(Rules));
        // year 2023 ends one millisecond before 2024 starts (2023-12-31T23:00Z)
        Assert.Equal(AuthoredTime.OfYear(2024).ToTimeKnown(Rules).Earliest.MinusMilliseconds(1), AuthoredTime.OfYear(2023).ToTimeKnown(Rules).Latest);
        // 1900 is not a leap year: February has 28 days, so the month ends 28 days after its start
        var feb1900 = AuthoredTime.OfMonth(1900, 2).ToTimeKnown(Rules);
        Assert.Equal((28 * 86_400_000L) - 1, feb1900.Latest.MillisecondsSince(feb1900.Earliest));
        var feb2000 = AuthoredTime.OfMonth(2000, 2).ToTimeKnown(Rules);
        Assert.Equal((29 * 86_400_000L) - 1, feb2000.Latest.MillisecondsSince(feb2000.Earliest));
    }
}
public class SemanticAttributesTests
{
    private static CivilDate D(int y, int m, int d) => CivilDate.Create(y, m, d);
    private static SemanticAttributes WithBirth(Known<CivilDate> birth) =>
        new(birth, Known.Unknown<int>(), Known.Unknown<int>(), Known.Unknown<string>(), Known.Unknown<string>(), Known.Unknown<string>(), Known.Unknown<decimal>());
    private static Known<int> AgeOf(CivilDate birth, CivilDate when) => WithBirth(Known.Of(birth)).AgeAt(when);
    [Fact]
    public void Age_is_completed_years_and_advances_on_the_birthday()
    {
        var birth = D(1990, 6, 15);
        Assert.Equal(Known.Of(33), AgeOf(birth, D(2024, 6, 14)));
        Assert.Equal(Known.Of(34), AgeOf(birth, D(2024, 6, 15)));
        Assert.Equal(Known.Of(34), AgeOf(birth, D(2025, 6, 14)));
        Assert.Equal(Known.Of(0), AgeOf(birth, birth));
        Assert.Equal(Known.Of(0), AgeOf(birth, D(1991, 6, 14)));
    }
    [Fact]
    public void A_leap_day_birthday_is_counted_on_1_March_in_other_years()
    {
        var birth = D(2000, 2, 29);
        Assert.Equal(Known.Of(23), AgeOf(birth, D(2023, 3, 1)));
        Assert.Equal(Known.Of(22), AgeOf(birth, D(2023, 2, 28)));
        Assert.Equal(Known.Of(24), AgeOf(birth, D(2024, 2, 29)));
    }
    [Fact]
    public void Before_the_birth_there_is_no_age()
    {
        Assert.Equal(Known.Absent<int>(), AgeOf(D(2000, 1, 1), D(1999, 12, 31)));
    }
    [Fact]
    public void An_unknown_birth_gives_an_unknown_age_and_an_absent_birth_an_absent_age()
    {
        Assert.Equal(Known.Unknown<int>(), WithBirth(Known.Unknown<CivilDate>()).AgeAt(D(2024, 1, 1)));
        Assert.Equal(Known.Absent<int>(), WithBirth(Known.Absent<CivilDate>()).AgeAt(D(2024, 1, 1)));
    }
    [Fact]
    public void A_birth_between_two_dates_gives_an_exact_age_only_when_both_ends_agree()
    {
        var birth = Known.Approximately(Approximation<CivilDate>.Between(D(1990, 1, 1), D(1990, 12, 31)));
        var inMiddleOfYear = WithBirth(birth).AgeAt(D(2021, 6, 1));
        var approximate = Assert.IsType<Known<int>.Approximate>(inMiddleOfYear);
        Assert.Equal(ApproximationForm.Between, approximate.Approximation.Form);
        Assert.Equal(30, approximate.Approximation.Lower);
        Assert.Equal(31, approximate.Approximation.Upper);
        // when both ends of the birth range give the same completed years, the age is exact
        Assert.Equal(Known.Of(31), WithBirth(birth).AgeAt(D(2021, 12, 31)));
        // inside the uncertain range the age is only described, and before it there is no age
        Assert.Equal(ApproximationForm.Described, Assert.IsType<Known<int>.Approximate>(WithBirth(birth).AgeAt(D(1990, 6, 1))).Approximation.Form);
        Assert.Equal(Known.Absent<int>(), WithBirth(birth).AgeAt(D(1989, 12, 31)));
    }
    [Fact]
    public void A_birth_around_a_date_gives_an_approximate_age_and_a_described_birth_gives_no_value()
    {
        var around = WithBirth(Known.Approximately(Approximation<CivilDate>.Around(D(1990, 6, 15)))).AgeAt(D(2024, 6, 15));
        var approximate = Assert.IsType<Known<int>.Approximate>(around);
        Assert.Equal(ApproximationForm.Around, approximate.Approximation.Form);
        Assert.Equal(34, approximate.Approximation.Estimate);
        var described = WithBirth(Known.Approximately(Approximation<CivilDate>.Described("early spring"))).AgeAt(D(2024, 6, 15));
        Assert.Equal(ApproximationForm.Described, Assert.IsType<Known<int>.Approximate>(described).Approximation.Form);
    }
    [Fact]
    public void Stored_attributes_are_Known_values_that_cannot_be_null()
    {
        Assert.Throws<ArgumentNullException>(() => new SemanticAttributes(null!, Known.Unknown<int>(), Known.Unknown<int>(), Known.Unknown<string>(), Known.Unknown<string>(), Known.Unknown<string>(), Known.Unknown<decimal>()));
        var attributes = new SemanticAttributes(Known.Of(D(1980, 1, 1)), Known.Of(180), Known.Of(80), Known.Of("blue"), Known.Of("brown"), Known.Of("short"), Known.Of(43.5m));
        Assert.Equal(Known.Of(43.5m), attributes.ShoeSize);
        Assert.Equal(Known.Of(180), attributes.HeightCm);
    }
    [Fact]
    public void The_histories_answer_for_the_date_asked_and_the_current_state_is_AsOf_now()
    {
        var histories = new SemanticAttributeHistories(Known.Of(D(1980, 1, 1)), Known.Of("short"));
        histories.HairColour.Append(new Dated<string>("brown", TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
        histories.HairColour.Append(new Dated<string>("grey", TimeInterval.StartingAt(new WorldInstant(1000)), ValueSource.Authored));
        histories.WeightKg.Append(new Dated<int>(80, TimeInterval.StartingAt(new WorldInstant(0)), ValueSource.Authored));
        Assert.Equal(Known.Of("brown"), histories.AsOf(TimeKnown.Exact(new WorldInstant(999))).HairColour);
        Assert.Equal(Known.Of("grey"), histories.AsOf(TimeKnown.Exact(new WorldInstant(1000))).HairColour);
        Assert.Equal(Known.Of("brown"), histories.Current(new WorldInstant(500)).HairColour); // grey is stored last but future-dated
        Assert.Equal(Known.Unknown<int>(), histories.Current(new WorldInstant(500)).HeightCm); // no height entry: unknown, not a default
        Assert.Equal(Known.Unknown<string>(), histories.AsOf(TimeKnown.Exact(new WorldInstant(-1))).HairColour);
        Assert.Equal(Known.Of("short"), histories.Current(new WorldInstant(500)).Hairstyle);
        Assert.Equal(Known.Of(80), histories.Current(new WorldInstant(5000)).WeightKg);
    }
}
