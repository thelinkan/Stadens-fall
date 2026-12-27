using System.Globalization;
using StadensFall.Core.Time;
using StadensFall.Time;
namespace StadensFall.Time.Tests;
/// <summary>
/// Helpers for the expected values. They use only <see cref="DateTimeOffset"/> parsing with the invariant culture and an explicit
/// UTC assumption, so they depend on neither the machine time zone nor the machine culture, and not on the code under test.
/// </summary>
internal static class T
{
    public static NodaTimeCivilTimeRules Rules => NodaTimeCivilTimeRules.Instance;
    /// <summary>The instant of a UTC time written as <c>yyyy-MM-ddTHH:mm:ss[.fff]Z</c>.</summary>
    public static WorldInstant Utc(string isoUtc) =>
        new(DateTimeOffset.Parse(isoUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal).ToUnixTimeMilliseconds());
    public static UtcOffset Off(int hours, int minutes = 0) =>
        UtcOffset.FromSeconds((Math.Sign(hours) == -1 ? -1 : 1) * ((Math.Abs(hours) * 3600) + (minutes * 60)));
    public static CivilDate D(int year, int month, int day) => CivilDate.Create(year, month, day);
    public static CivilDateTime L(int year, int month, int day, int hour = 0, int minute = 0, int second = 0, int millisecond = 0) =>
        CivilDateTime.Create(D(year, month, day), hour, minute, second, millisecond);
}
