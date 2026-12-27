namespace StadensFall.Core.Time;
/// <summary>The authored precision of a time (contracts 7.5). Printing never turns a <see cref="Day"/> into an <see cref="Interval"/> (R11.5).</summary>
public enum TimePrecision
{
    Exact,
    Day,
    Month,
    Year,
    Approximate,
    Interval,
}
/// <summary>Why an authored time was rejected. The content validator maps these to diagnostics (SFC-SCHEMA-006 and so on) at tasks 2.8 and 2.9.</summary>
public enum AuthoredTimeError
{
    /// <summary>An exact, approximate or interval time outside the playable range (contracts 7.3.3, SFC-SCHEMA-006).</summary>
    OutOfPlayableRange,
    /// <summary>A date, month or year outside 0001-01-01 to 2199-12-31 (SFC-SCHEMA-006).</summary>
    OutOfDateRange,
    /// <summary>A date or month that does not exist in the proleptic Gregorian calendar.</summary>
    InvalidDate,
    /// <summary><c>tolerance_minutes</c> outside 1 to 1440.</summary>
    InvalidTolerance,
    /// <summary>The bounds of <c>between</c> are not strictly ordered (use an exact time when they are equal).</summary>
    BoundsNotOrdered,
}
/// <summary>Thrown by the <see cref="AuthoredTime"/> factories. <see cref="Error"/> says which rule was broken.</summary>
public sealed class AuthoredTimeException : ArgumentException
{
    public AuthoredTimeException(AuthoredTimeError error, string message)
        : base(message)
    {
        Error = error;
    }
    public AuthoredTimeError Error { get; }
}
/// <summary>
/// An authored time with its precision kept (contracts 7.4 and 7.5): exact, day, month, year, approximate (centre and tolerance)
/// or interval (earliest and latest). Unknown is not a time value but the <c>Unknown</c> case of <c>Known&lt;T&gt;</c>.
/// <see cref="ToTimeKnown"/> gives the possible-time range, with both bounds inclusive. Parsing and printing of the JSON forms
/// belong to the content tasks (2.8, 2.11).
/// </summary>
public abstract record AuthoredTime
{
    /// <summary>Latest civil date of the authored forms <c>date</c>, <c>month</c> and <c>year</c>: 2199-12-31.</summary>
    public static CivilDate LatestDate { get; } = CivilDate.Create(2199, 12, 31);
    /// <summary>Largest year of the authored forms: 2199. The smallest is 1.</summary>
    public const int LatestYear = 2199;
    /// <summary>Inclusive range of <c>tolerance_minutes</c> (provisional, contracts 7.4).</summary>
    public const int MinToleranceMinutes = 1;
    public const int MaxToleranceMinutes = 1440;
    private AuthoredTime()
    {
    }
    public abstract TimePrecision Precision { get; }
    /// <summary>The earliest and latest possible instant (contracts 7.5). Day boundaries use <paramref name="rules"/>.</summary>
    public abstract TimeKnown ToTimeKnown(ICivilTimeRules rules);
    /// <summary>One instant. Must lie in the playable range.</summary>
    public static AuthoredTime Exact(WorldInstant instant) =>
        new ExactTime(RequirePlayable(instant));
    /// <summary>Some time on this civil day. Date 0001-01-01 to 2199-12-31.</summary>
    public static AuthoredTime OfDay(CivilDate date)
    {
        if (date > LatestDate)
        {
            throw new AuthoredTimeException(AuthoredTimeError.OutOfDateRange, $"{date} is later than {LatestDate}.");
        }
        return new DayTime(date);
    }
    /// <summary>Some time in this civil month. Year 1 to 2199.</summary>
    public static AuthoredTime OfMonth(int year, int month)
    {
        RequireYear(year);
        if (month is < 1 or > 12)
        {
            throw new AuthoredTimeException(AuthoredTimeError.InvalidDate, $"{month} is not a month.");
        }
        return new MonthTime(year, month);
    }
    /// <summary>Some time in this civil year. Year 1 to 2199.</summary>
    public static AuthoredTime OfYear(int year)
    {
        RequireYear(year);
        return new YearTime(year);
    }
    /// <summary>Approximately at <paramref name="center"/>, plus or minus <paramref name="toleranceMinutes"/> (1 to 1440).</summary>
    public static AuthoredTime Approximate(WorldInstant center, int toleranceMinutes)
    {
        if (toleranceMinutes is < MinToleranceMinutes or > MaxToleranceMinutes)
        {
            throw new AuthoredTimeException(AuthoredTimeError.InvalidTolerance, $"The tolerance must be {MinToleranceMinutes} to {MaxToleranceMinutes} minutes.");
        }
        return new ApproximateTime(RequirePlayable(center), toleranceMinutes);
    }
    /// <summary>An uncertain interval: earliest and latest possible time, both inclusive, <c>earliest &lt; latest</c> strictly.</summary>
    public static AuthoredTime Between(WorldInstant earliest, WorldInstant latest)
    {
        RequirePlayable(earliest);
        RequirePlayable(latest);
        if (earliest >= latest)
        {
            throw new AuthoredTimeException(AuthoredTimeError.BoundsNotOrdered, "The earliest bound must be strictly before the latest bound.");
        }
        return new IntervalTime(earliest, latest);
    }
    private static WorldInstant RequirePlayable(WorldInstant instant) =>
        instant.IsInPlayableRange()
            ? instant
            : throw new AuthoredTimeException(AuthoredTimeError.OutOfPlayableRange, "The instant is outside the playable range 1900-01-01T00:00+01:00 to 2199-12-31T23:59:59.999+01:00.");
    private static void RequireYear(int year)
    {
        if (year is < 1 or > LatestYear)
        {
            throw new AuthoredTimeException(AuthoredTimeError.OutOfDateRange, $"The year {year} is outside 1 to {LatestYear}.");
        }
    }
    // The first instant of the day after: start of the next civil day, minus one millisecond, is the last instant of the day.
    private static TimeKnown DayRange(ICivilTimeRules rules, CivilDate first, CivilDate firstOfNext) =>
        new(rules.StartOfDay(first), rules.StartOfDay(firstOfNext).MinusMilliseconds(1));
    /// <summary>One instant.</summary>
    public sealed record ExactTime : AuthoredTime
    {
        internal ExactTime(WorldInstant instant)
        {
            Instant = instant;
        }
        public WorldInstant Instant { get; }
        public override TimePrecision Precision => TimePrecision.Exact;
        public override TimeKnown ToTimeKnown(ICivilTimeRules rules) => TimeKnown.Exact(Instant);
    }
    /// <summary>Some time on one civil day.</summary>
    public sealed record DayTime : AuthoredTime
    {
        internal DayTime(CivilDate date)
        {
            Date = date;
        }
        public CivilDate Date { get; }
        public override TimePrecision Precision => TimePrecision.Day;
        public override TimeKnown ToTimeKnown(ICivilTimeRules rules)
        {
            ArgumentNullException.ThrowIfNull(rules);
            return DayRange(rules, Date, Date.AddDays(1));
        }
    }
    /// <summary>Some time in one civil month.</summary>
    public sealed record MonthTime : AuthoredTime
    {
        internal MonthTime(int year, int month)
        {
            Year = year;
            Month = month;
        }
        public int Year { get; }
        public int Month { get; }
        public override TimePrecision Precision => TimePrecision.Month;
        public override TimeKnown ToTimeKnown(ICivilTimeRules rules)
        {
            ArgumentNullException.ThrowIfNull(rules);
            var first = CivilDate.Create(Year, Month, 1);
            var next = Month == 12 ? CivilDate.Create(Year + 1, 1, 1) : CivilDate.Create(Year, Month + 1, 1);
            return DayRange(rules, first, next);
        }
    }
    /// <summary>Some time in one civil year.</summary>
    public sealed record YearTime : AuthoredTime
    {
        internal YearTime(int year)
        {
            Year = year;
        }
        public int Year { get; }
        public override TimePrecision Precision => TimePrecision.Year;
        public override TimeKnown ToTimeKnown(ICivilTimeRules rules)
        {
            ArgumentNullException.ThrowIfNull(rules);
            return DayRange(rules, CivilDate.Create(Year, 1, 1), CivilDate.Create(Year + 1, 1, 1));
        }
    }
    /// <summary>Approximately at a centre instant, plus or minus a tolerance.</summary>
    public sealed record ApproximateTime : AuthoredTime
    {
        internal ApproximateTime(WorldInstant center, int toleranceMinutes)
        {
            Center = center;
            ToleranceMinutes = toleranceMinutes;
        }
        public WorldInstant Center { get; }
        public int ToleranceMinutes { get; }
        public override TimePrecision Precision => TimePrecision.Approximate;
        public override TimeKnown ToTimeKnown(ICivilTimeRules rules)
        {
            var tolerance = ToleranceMinutes * 60_000L;
            return new TimeKnown(Center.MinusMilliseconds(tolerance), Center.PlusMilliseconds(tolerance));
        }
    }
    /// <summary>An uncertain interval between two possible instants, both inclusive.</summary>
    public sealed record IntervalTime : AuthoredTime
    {
        internal IntervalTime(WorldInstant earliest, WorldInstant latest)
        {
            Earliest = earliest;
            Latest = latest;
        }
        public WorldInstant Earliest { get; }
        public WorldInstant Latest { get; }
        public override TimePrecision Precision => TimePrecision.Interval;
        public override TimeKnown ToTimeKnown(ICivilTimeRules rules) => new(Earliest, Latest);
    }
}
