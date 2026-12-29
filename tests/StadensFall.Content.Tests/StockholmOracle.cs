using System.Globalization;
using CsCheck;

namespace StadensFall.Content.Tests;

/// <summary>
/// An independent oracle for the Stockholm offsets of the pinned policy Stockholm-2 (contracts 7.3.4), written from the IANA rules that
/// <c>tests/StadensFall.Time.Tests/SwedishHistoryTests.cs</c> and <c>ModernGoldenTableTests.cs</c> cite, and not from the code under test:
/// +01:00 from 1900, summer time (+02:00) only from 1916-05-14T22:00Z to 1916-09-30T23:00Z, +01:00 again until 1980, and from 1980 the EU rule
/// (summer time from 01:00Z on the first Sunday of April in 1980 and the last Sunday of March from 1981, to 01:00Z on the last Sunday of
/// September until 1995 and of October from 1996). Times are milliseconds since 1970-01-01T00:00:00Z.
/// <para>
/// It also spells one instant in the ways the contracts allow (7.4): the canonical Stockholm local time with its offset, <c>Z</c>, and the same
/// local time with a fraction of one to three digits. The playable range is 1900-01-01T00:00+01:00 to 2199-12-31T23:59:59.999+01:00 (7.3.3).
/// </para>
/// </summary>
internal static class StockholmOracle
{
    public const long PlayableStart = -2_208_992_400_000L;
    public const long PlayableEnd = 7_258_114_799_999L;

    private const long Hour = 3_600_000L;
    private static readonly DateTime Epoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

    public static DateTime FromMs(long ms) => Epoch.AddTicks(ms * TimeSpan.TicksPerMillisecond);

    public static long ToMs(DateTime utc) => (utc - Epoch).Ticks / TimeSpan.TicksPerMillisecond;

    private static DateTime LastSunday(int year, int month)
    {
        var last = new DateTime(year, month, DateTime.DaysInMonth(year, month), 0, 0, 0, DateTimeKind.Unspecified);
        return last.AddDays(-(int)last.DayOfWeek);
    }

    /// <summary>Start and end (exclusive) of the summer time of a year from 1980, in milliseconds.</summary>
    public static (long Start, long End) SummerWindow(int year)
    {
        var start = year == 1980 ? new DateTime(1980, 4, 6, 1, 0, 0, DateTimeKind.Unspecified) : LastSunday(year, 3).AddHours(1);
        var end = LastSunday(year, year <= 1995 ? 9 : 10).AddHours(1);
        return (ToMs(start), ToMs(end));
    }

    public static readonly long Summer1916Start = ToMs(new DateTime(1916, 5, 14, 22, 0, 0, DateTimeKind.Unspecified));

    public static readonly long Summer1916End = ToMs(new DateTime(1916, 9, 30, 23, 0, 0, DateTimeKind.Unspecified));

    /// <summary>The offset in force at an instant, in whole hours (1 or 2).</summary>
    public static int OffsetHours(long ms)
    {
        if (ms >= Summer1916Start && ms < Summer1916End)
        {
            return 2;
        }

        var year = FromMs(ms).Year;
        if (year < 1980)
        {
            return 1;
        }

        var (start, end) = SummerWindow(year);
        return ms >= start && ms < end ? 2 : 1;
    }

    public static string OffsetText(int hours) => string.Create(CultureInfo.InvariantCulture, $"{(hours < 0 ? '-' : '+')}{Math.Abs(hours):00}:00");

    /// <summary>The local time (seconds precision) of an instant for the given whole-hour offset, <c>yyyy-MM-ddTHH:mm:ss</c>.</summary>
    public static string LocalText(long ms, int hours) =>
        FromMs(ms + (hours * Hour)).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>The fraction of the second with <paramref name="digits"/> digits (0 to 3), with a leading point, or empty. The value is the millisecond of the instant.</summary>
    public static string Fraction(long ms, int digits)
    {
        var millisecond = (int)(((ms % 1000) + 1000) % 1000);
        var three = millisecond.ToString("000", CultureInfo.InvariantCulture);
        return digits == 0 ? string.Empty : "." + three[..digits];
    }

    /// <summary>The fewest digits that keep the millisecond (0 when it is zero): the canonical length.</summary>
    public static int CanonicalDigits(long ms) => ((ms % 1000) + 1000) % 1000 == 0 ? 0 : 3;

    /// <summary>The smallest number of digits of a spelling that still has the value of the millisecond (0 for a whole second, otherwise 1 to 3).</summary>
    public static int MinimalDigits(long ms)
    {
        var millisecond = (int)(((ms % 1000) + 1000) % 1000);
        return millisecond == 0 ? 0 : millisecond % 100 != 0 ? 3 : millisecond % 10 != 0 ? 2 : 1;
    }

    /// <summary>The canonical form of contracts 7.4: Stockholm local time with its offset, seconds always, three fraction digits only when the millisecond is not zero, never <c>Z</c>.</summary>
    public static string Canonical(long ms)
    {
        var hours = OffsetHours(ms);
        return LocalText(ms, hours) + Fraction(ms, CanonicalDigits(ms)) + OffsetText(hours);
    }

    /// <summary>The same instant written with <c>Z</c> and a fraction of <paramref name="digits"/> digits.</summary>
    public static string Zulu(long ms, int digits) => LocalText(ms, 0) + Fraction(ms, digits) + "Z";

    /// <summary>The same instant written as Stockholm local time with its offset and a fraction of <paramref name="digits"/> digits.</summary>
    public static string WithOffset(long ms, int digits)
    {
        var hours = OffsetHours(ms);
        return LocalText(ms, hours) + Fraction(ms, digits) + OffsetText(hours);
    }

    /// <summary>Spells an instant: mode 0 canonical, 1 with <c>Z</c>, 2 with the Stockholm offset. The fraction length is drawn from <paramref name="random"/> between the minimal and three digits.</summary>
    public static string Spell(long ms, int mode, Random random)
    {
        var digits = random.Next(MinimalDigits(ms), 4);
        return mode switch
        {
            0 => Canonical(ms),
            1 => Zulu(ms, digits),
            _ => WithOffset(ms, digits),
        };
    }

    /// <summary>Which kind of moment an instant is (for coverage counts).</summary>
    public static string Category(long ms)
    {
        if (ms >= Summer1916Start && ms < Summer1916End)
        {
            return "summer-1916";
        }

        var year = FromMs(ms).Year;
        if (year >= 1980)
        {
            var (start, end) = SummerWindow(year);
            if (ms >= end - Hour && ms < end + Hour)
            {
                return "ambiguous-hour";
            }

            if (ms >= start && ms < end)
            {
                return "summer";
            }
        }

        return year < 1980 ? "historical-winter" : "winter";
    }

    // Static fields initialise in textual order: Instants must come before the generator that uses it.
    private static readonly Gen<long> Instants = Gen.OneOf(
        Gen.Long[PlayableStart, PlayableEnd],
        Gen.Long[PlayableStart, PlayableEnd],
        Gen.Select(Gen.Int[1981, 2198], Gen.Bool, Gen.Long[-2 * Hour, 2 * Hour], (year, spring, delta) =>
            Math.Clamp((spring ? SummerWindow(year).Start : SummerWindow(year).End) + delta, PlayableStart, PlayableEnd)),
        Gen.Select(Gen.Bool, Gen.Long[-2 * Hour, 2 * Hour], (spring, delta) => (spring ? Summer1916Start : Summer1916End) + delta),
        Gen.Select(Gen.Bool, Gen.Long[0, 10 * Hour], (low, delta) => low ? PlayableStart + delta : PlayableEnd - delta));

    /// <summary>Instants over the playable range: uniform, around both transitions of years 1981 to 2198 and of 1916, at both edges of the range, each also rounded down to a whole second.</summary>
    public static readonly Gen<long> InstantGen = Gen.OneOf(Instants, Instants.Select(ms => Math.Max(PlayableStart, ms - (((ms % 1000) + 1000) % 1000))));
}
