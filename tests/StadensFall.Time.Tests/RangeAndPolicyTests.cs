using System.Security.Cryptography;
using CsCheck;
using StadensFall.Core.Time;
using Xunit;
namespace StadensFall.Time.Tests;
/// <summary>Ranges (contracts 7.3.3), temporal policy identity (7.3.1, 7.9) and authored forms against the real adapter.</summary>
public class RangeAndPolicyTests
{
    private static ICivilTimeRules Rules => T.Rules;
    [Fact]
    public void The_playable_range_constants_are_the_civil_edges_of_1900_and_2199()
    {
        Assert.Equal(-2_208_992_400_000L, WorldInstant.PlayableStart.Milliseconds);
        Assert.Equal(7_258_114_799_999L, WorldInstant.PlayableEnd.Milliseconds);
        // 1900-01-01T00:00:00.000+01:00
        var start = Assert.IsType<LocalTimeMapping.Unique>(Rules.ResolveLocal(T.L(1900, 1, 1))).Value;
        Assert.Equal(new ZonedInstant(WorldInstant.PlayableStart, T.Off(1)), start);
        Assert.Equal(WorldInstant.PlayableStart, Rules.StartOfDay(T.D(1900, 1, 1)));
        // 2199-12-31T23:59:59.999+01:00
        var end = Assert.IsType<LocalTimeMapping.Unique>(Rules.ResolveLocal(T.L(2199, 12, 31, 23, 59, 59, 999))).Value;
        Assert.Equal(new ZonedInstant(WorldInstant.PlayableEnd, T.Off(1)), end);
        Assert.Equal(WorldInstant.PlayableEnd.PlusMilliseconds(1), Rules.StartOfDay(T.D(2200, 1, 1)));
    }
    [Fact]
    public void The_offsets_on_both_sides_of_both_edges_are_plus_one_hour()
    {
        Assert.Equal(T.Off(1), Rules.OffsetAt(WorldInstant.PlayableStart.MinusMilliseconds(1)));
        Assert.Equal(T.Off(1), Rules.OffsetAt(WorldInstant.PlayableStart));
        Assert.Equal(T.Off(1), Rules.OffsetAt(WorldInstant.PlayableEnd));
        Assert.Equal(T.Off(1), Rules.OffsetAt(WorldInstant.PlayableEnd.PlusMilliseconds(1)));
        // One step outside: the local time of the instant just before the start and just after the end.
        Assert.Equal(T.L(1899, 12, 31, 23, 59, 59, 999), Rules.ToLocal(WorldInstant.PlayableStart.MinusMilliseconds(1)));
        Assert.Equal(T.L(2200, 1, 1), Rules.ToLocal(WorldInstant.PlayableEnd.PlusMilliseconds(1)));
        Assert.True(WorldInstant.PlayableStart.IsInPlayableRange());
        Assert.True(WorldInstant.PlayableEnd.IsInPlayableRange());
        Assert.False(WorldInstant.PlayableStart.MinusMilliseconds(1).IsInPlayableRange());
        Assert.False(WorldInstant.PlayableEnd.PlusMilliseconds(1).IsInPlayableRange());
    }
    [Fact]
    public void The_temporal_policy_identity_is_Stockholm_2_on_tzdb_2026f_with_backzone()
    {
        Assert.Equal("Stockholm-2", Rules.PolicyName);
        Assert.Equal(2, Rules.PolicyVersion);
        Assert.Equal("2026f", Rules.TzdbVersion);
        Assert.Contains("2026f", Rules.DataIdentity, StringComparison.Ordinal);
        Assert.Contains("backzone", Rules.DataIdentity, StringComparison.Ordinal);
        Assert.Contains("NodaTime 3.3.7", Rules.DataIdentity, StringComparison.Ordinal);
        Assert.Contains(NodaTimeCivilTimeRules.DataSha256, Rules.DataIdentity, StringComparison.Ordinal);
    }
    [Fact]
    public void The_embedded_data_file_has_the_pinned_digest_and_the_pinned_version_of_NodaTime_is_loaded()
    {
        using var resource = typeof(NodaTimeCivilTimeRules).Assembly.GetManifestResourceStream(NodaTimeCivilTimeRules.ResourceName);
        Assert.NotNull(resource);
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        Assert.Equal("77D192552598E5D03AEBF5CFDA17A81F2A19B455F83595BE83B2A47AC5667266", Convert.ToHexString(SHA256.HashData(buffer.ToArray())));
        Assert.Equal(133_014, buffer.Length);
        var noda = typeof(NodaTime.Instant).Assembly.GetName();
        Assert.Equal(3, noda.Version!.Major);
        Assert.Equal(3, noda.Version.Minor);
        Assert.Equal(7, noda.Version.Build);
    }
    [Fact]
    public void Dates_before_1900_use_the_fixed_plus_one_hour_convention()
    {
        // 1899-12-31T00:00+01:00 and 0001-01-01T00:00+01:00 (the lower bound of the date representation).
        Assert.Equal(T.Utc("1899-12-30T23:00:00Z"), Rules.StartOfDay(T.D(1899, 12, 31)));
        Assert.Equal(new WorldInstant(-62_135_600_400_000L), Rules.StartOfDay(CivilDate.MinValue));
        // The convention is continuous with the playable start.
        Assert.Equal(WorldInstant.PlayableStart, Rules.StartOfDay(T.D(1900, 1, 1)));
        Assert.Equal(WorldInstant.PlayableStart.MinusMilliseconds(1), Rules.StartOfDay(T.D(1900, 1, 1)).MinusMilliseconds(1));
    }
    [Fact]
    public void Authored_day_month_and_year_forms_give_the_closed_possible_range()
    {
        // date 2024-03-31 (a 23-hour day)
        Assert.Equal(new TimeKnown(new WorldInstant(1_711_839_600_000L), new WorldInstant(1_711_922_399_999L)), AuthoredTime.OfDay(T.D(2024, 3, 31)).ToTimeKnown(Rules));
        // month 2024-03: first instant of March to the last instant before April
        Assert.Equal(new TimeKnown(new WorldInstant(1_709_247_600_000L), new WorldInstant(1_711_922_399_999L)), AuthoredTime.OfMonth(2024, 3).ToTimeKnown(Rules));
        // year 2024
        Assert.Equal(new TimeKnown(T.Utc("2023-12-31T23:00:00Z"), T.Utc("2024-12-31T22:59:59.999Z")), AuthoredTime.OfYear(2024).ToTimeKnown(Rules));
        // December rolls into January of the next year
        Assert.Equal(T.Utc("2024-12-31T22:59:59.999Z"), AuthoredTime.OfMonth(2024, 12).ToTimeKnown(Rules).Latest);
        // year 1900 starts at the playable start, year 1899 ends one millisecond before it, year 2199 ends at the playable end
        Assert.Equal(WorldInstant.PlayableStart, AuthoredTime.OfYear(1900).ToTimeKnown(Rules).Earliest);
        Assert.Equal(WorldInstant.PlayableStart.MinusMilliseconds(1), AuthoredTime.OfYear(1899).ToTimeKnown(Rules).Latest);
        Assert.Equal(WorldInstant.PlayableEnd, AuthoredTime.OfYear(2199).ToTimeKnown(Rules).Latest);
        Assert.Equal(WorldInstant.PlayableEnd, AuthoredTime.OfDay(AuthoredTime.LatestDate).ToTimeKnown(Rules).Latest);
        // the lower bound of the representation: year 1 (fixed +01:00 convention)
        Assert.Equal(new TimeKnown(new WorldInstant(-62_135_600_400_000L), new WorldInstant(-62_104_064_400_001L)), AuthoredTime.OfYear(1).ToTimeKnown(Rules));
    }
    [Fact]
    public void Authored_approximate_and_interval_forms_keep_their_bounds()
    {
        var centre = T.Utc("2024-06-01T10:00:00Z");
        Assert.Equal(new TimeKnown(centre.MinusMilliseconds(30 * 60_000L), centre.PlusMilliseconds(30 * 60_000L)), AuthoredTime.Approximate(centre, 30).ToTimeKnown(Rules));
        Assert.Equal(TimeKnown.Exact(centre), AuthoredTime.Exact(centre).ToTimeKnown(Rules));
        var b = centre.PlusMilliseconds(1);
        Assert.Equal(new TimeKnown(centre, b), AuthoredTime.Between(centre, b).ToTimeKnown(Rules));
    }
    [Fact]
    public void Property_every_playable_instant_lies_in_its_own_civil_day_and_resolves_back()
    {
        Gen.Long[WorldInstant.PlayableStart.Milliseconds, WorldInstant.PlayableEnd.Milliseconds].Sample(ms =>
        {
            var instant = new WorldInstant(ms);
            var local = Rules.ToLocal(instant);
            var dayStart = Rules.StartOfDay(local.Date);
            var nextDayStart = Rules.StartOfDay(local.Date.AddDays(1));
            var inDay = dayStart <= instant && instant < nextDayStart;
            var offsetOk = Rules.ResolveLocal(local) switch
            {
                LocalTimeMapping.Unique u => u.Value.Instant == instant,
                LocalTimeMapping.Ambiguous a => a.Earlier.Instant == instant || a.Later.Instant == instant,
                _ => false,
            };
            var hours = nextDayStart.MillisecondsSince(dayStart) / 3_600_000.0;
            return inDay && offsetOk && hours is >= 23 and <= 25;
        }, iter: 2000);
    }
    [Fact]
    public void Property_a_resolved_exact_timestamp_returns_the_instant_it_was_made_from()
    {
        Gen.Long[WorldInstant.PlayableStart.Milliseconds, WorldInstant.PlayableEnd.Milliseconds].Sample(ms =>
        {
            var instant = new WorldInstant(ms);
            var local = Rules.ToLocal(instant);
            var offset = Rules.OffsetAt(instant);
            return Rules.ResolveExact(local, offset) is ExactTimeResolution.Resolved r && r.Instant == instant;
        }, iter: 2000);
    }
}
