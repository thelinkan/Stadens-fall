using System.Globalization;
namespace StadensFall.Core.Time;
// Civil (calendar and clock) value types of the temporal model. They carry no zone: mapping them to instants is the job of
// the civil-time port (ICivilTimeRules). Nothing here reads the machine clock, the machine time zone or the current culture.
/// <summary>
/// A calendar date in the proleptic Gregorian calendar (contracts 7.3.3, decided at task 2.4). The representation is the range of
/// .NET <see cref="DateOnly"/>: <b>0001-01-01 to 9999-12-31</b> (<see cref="MinValue"/>, <see cref="MaxValue"/>). The default
/// value is 0001-01-01. The authored forms <c>date</c>, <c>month</c> and <c>year</c> accept up to 2199-12-31 (see <see cref="AuthoredTime"/>).
/// Dates of the Julian or the Swedish calendar are converted by the author (contracts 7.3.3).
/// </summary>
public readonly record struct CivilDate : IComparable<CivilDate>
{
    private const int UnixEpochDayNumber = 719162; // DateOnly.DayNumber of 1970-01-01
    private readonly DateOnly _value;
    private CivilDate(DateOnly value)
    {
        _value = value;
    }
    /// <summary>0001-01-01.</summary>
    public static CivilDate MinValue { get; } = new(DateOnly.MinValue);
    /// <summary>9999-12-31.</summary>
    public static CivilDate MaxValue { get; } = new(DateOnly.MaxValue);
    public int Year => _value.Year;
    public int Month => _value.Month;
    public int Day => _value.Day;
    /// <summary>Days since 1970-01-01 (negative before).</summary>
    public int DaysSinceUnixEpoch => _value.DayNumber - UnixEpochDayNumber;
    /// <summary>Creates a date or returns false when the year, month or day is outside the calendar or the supported range.</summary>
    public static bool TryCreate(int year, int month, int day, out CivilDate date)
    {
        if (year is >= 1 and <= 9999 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month))
        {
            date = new CivilDate(new DateOnly(year, month, day));
            return true;
        }
        date = default;
        return false;
    }
    public static CivilDate Create(int year, int month, int day) =>
        TryCreate(year, month, day, out var date)
            ? date
            : throw new ArgumentOutOfRangeException(nameof(day), $"{year}-{month}-{day} is not a valid date in 0001-01-01 to 9999-12-31.");
    /// <summary>The date <paramref name="days"/> days since 1970-01-01, or false outside the supported range.</summary>
    public static bool TryFromDaysSinceUnixEpoch(long days, out CivilDate date)
    {
        var dayNumber = days + UnixEpochDayNumber;
        if (dayNumber is >= 0 and <= 3_652_058) // DateOnly.MinValue.DayNumber .. DateOnly.MaxValue.DayNumber
        {
            date = new CivilDate(DateOnly.FromDayNumber((int)dayNumber));
            return true;
        }
        date = default;
        return false;
    }
    /// <summary>True for a leap year of the proleptic Gregorian calendar (1900 and 2100 are not, 2000 and 2024 are).</summary>
    public static bool IsLeapYear(int year) =>
        year is >= 1 and <= 9999
            ? DateTime.IsLeapYear(year)
            : throw new ArgumentOutOfRangeException(nameof(year));
    public static int DaysInMonth(int year, int month) =>
        year is >= 1 and <= 9999 && month is >= 1 and <= 12
            ? DateTime.DaysInMonth(year, month)
            : throw new ArgumentOutOfRangeException(nameof(month));
    /// <summary>The date <paramref name="days"/> days later, or false when it leaves the supported range.</summary>
    public bool TryAddDays(int days, out CivilDate result) => TryFromDaysSinceUnixEpoch((long)DaysSinceUnixEpoch + days, out result);
    public CivilDate AddDays(int days) =>
        TryAddDays(days, out var result) ? result : throw new ArgumentOutOfRangeException(nameof(days), "The date leaves the range 0001-01-01 to 9999-12-31.");
    public int CompareTo(CivilDate other) => _value.CompareTo(other._value);
    public static bool operator <(CivilDate left, CivilDate right) => left.CompareTo(right) < 0;
    public static bool operator >(CivilDate left, CivilDate right) => left.CompareTo(right) > 0;
    public static bool operator <=(CivilDate left, CivilDate right) => left.CompareTo(right) <= 0;
    public static bool operator >=(CivilDate left, CivilDate right) => left.CompareTo(right) >= 0;
    /// <summary>ISO 8601 <c>yyyy-MM-dd</c> with the invariant culture.</summary>
    public override string ToString() => _value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
/// <summary>A UTC offset in whole seconds (the Swedish data before 1900 has second-level offsets). The default value is UTC (<c>Z</c>).</summary>
public readonly record struct UtcOffset : IComparable<UtcOffset>
{
    private const int MaxSeconds = 24 * 3600;
    private UtcOffset(int seconds)
    {
        Seconds = seconds;
    }
    public int Seconds { get; }
    public static UtcOffset Zero => default;
    public static bool TryFromSeconds(int seconds, out UtcOffset offset)
    {
        if (seconds > -MaxSeconds && seconds < MaxSeconds)
        {
            offset = new UtcOffset(seconds);
            return true;
        }
        offset = default;
        return false;
    }
    public static UtcOffset FromSeconds(int seconds) =>
        TryFromSeconds(seconds, out var offset) ? offset : throw new ArgumentOutOfRangeException(nameof(seconds));
    public int CompareTo(UtcOffset other) => Seconds.CompareTo(other.Seconds);
    /// <summary><c>+hh:mm</c>, or <c>+hh:mm:ss</c> when seconds are not zero. Zero prints as <c>+00:00</c>.</summary>
    public override string ToString()
    {
        var sign = Seconds < 0 ? '-' : '+';
        var abs = Math.Abs(Seconds);
        var text = string.Create(CultureInfo.InvariantCulture, $"{sign}{abs / 3600:00}:{abs % 3600 / 60:00}");
        return abs % 60 == 0 ? text : string.Create(CultureInfo.InvariantCulture, $"{text}:{abs % 60:00}");
    }
}
/// <summary>A civil date and time of day without any zone, at millisecond precision. Hour 0 to 23 (no 24:00), minute and second 0 to 59 (no leap second).</summary>
public readonly record struct CivilDateTime : IComparable<CivilDateTime>
{
    private const long MillisecondsPerDay = 86_400_000L;
    private CivilDateTime(CivilDate date, int millisecondOfDay)
    {
        Date = date;
        MillisecondOfDay = millisecondOfDay;
    }
    public CivilDate Date { get; }
    /// <summary>Milliseconds since local midnight, 0 to 86,399,999.</summary>
    public int MillisecondOfDay { get; }
    public int Hour => MillisecondOfDay / 3_600_000;
    public int Minute => MillisecondOfDay / 60_000 % 60;
    public int Second => MillisecondOfDay / 1000 % 60;
    public int Millisecond => MillisecondOfDay % 1000;
    /// <summary>Milliseconds from 1970-01-01T00:00:00.000 to this local time, counted as if the local time were UTC.</summary>
    public long LocalEpochMilliseconds => ((long)Date.DaysSinceUnixEpoch * MillisecondsPerDay) + MillisecondOfDay;
    public static bool TryCreate(CivilDate date, int hour, int minute, int second, int millisecond, out CivilDateTime value)
    {
        if (hour is >= 0 and <= 23 && minute is >= 0 and <= 59 && second is >= 0 and <= 59 && millisecond is >= 0 and <= 999)
        {
            value = new CivilDateTime(date, (hour * 3_600_000) + (minute * 60_000) + (second * 1000) + millisecond);
            return true;
        }
        value = default;
        return false;
    }
    public static CivilDateTime Create(CivilDate date, int hour, int minute, int second = 0, int millisecond = 0) =>
        TryCreate(date, hour, minute, second, millisecond, out var value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(hour), "The time of day is not valid.");
    /// <summary>The local time for a count of milliseconds since 1970-01-01T00:00:00.000 local, or false outside 0001-01-01 to 9999-12-31.</summary>
    public static bool TryFromLocalEpochMilliseconds(long localEpochMilliseconds, out CivilDateTime value)
    {
        var days = Math.DivRem(localEpochMilliseconds, MillisecondsPerDay, out var remainder);
        if (remainder < 0)
        {
            days--;
            remainder += MillisecondsPerDay;
        }
        if (CivilDate.TryFromDaysSinceUnixEpoch(days, out var date))
        {
            value = new CivilDateTime(date, (int)remainder);
            return true;
        }
        value = default;
        return false;
    }
    /// <summary>Reads this civil date-time as UTC (the authored <c>Z</c> suffix). No zone rule is involved. The result is the instant, not a Stockholm local time.</summary>
    public WorldInstant AsUtcInstant() => new(LocalEpochMilliseconds);
    public int CompareTo(CivilDateTime other) => LocalEpochMilliseconds.CompareTo(other.LocalEpochMilliseconds);
    /// <summary><c>yyyy-MM-ddTHH:mm:ss</c>, with <c>.fff</c> only when the millisecond is not zero. Invariant culture.</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Date}T{Hour:00}:{Minute:00}:{Second:00}") + (Millisecond == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $".{Millisecond:000}"));
}
