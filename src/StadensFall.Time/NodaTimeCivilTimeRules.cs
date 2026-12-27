using System.Globalization;
using System.Security.Cryptography;
using NodaTime;
using NodaTime.TimeZones;
using StadensFall.Core.Time;
namespace StadensFall.Time;
/// <summary>
/// The NodaTime-backed implementation of the civil-time port (temporal policy Stockholm-2, contracts 7.3). Rules and history of
/// <c>Europe/Stockholm</c> come from one pinned data file embedded in this assembly: IANA tz database 2026f with the real Swedish
/// zone from <c>backzone</c> (see <c>tools/build-tzdb.ps1</c> and docs/dependency-register.md 2.3). The data file is read with
/// <see cref="TzdbDateTimeZoneSource.FromStream"/> and checked against its pinned SHA-256 when the object is created.
/// <para>
/// This type never uses <c>DateTimeZoneProviders.Tzdb</c> (the NodaTime embedded data, where Stockholm is Berlin),
/// <c>DateTimeZoneProviders.Bcl</c>, <c>TimeZoneInfo</c>, <c>DateTimeZone.Local</c>, the system clock or the current culture.
/// </para>
/// </summary>
public sealed class NodaTimeCivilTimeRules : ICivilTimeRules
{
    /// <summary>The resource name of the embedded data file.</summary>
    public const string ResourceName = "StadensFall.Time.Data.tzdb-2026f-stockholm-backzone.nzd";
    /// <summary>SHA-256 (upper-case hexadecimal) of the data file, pinned in tools/build-tzdb.ps1 and docs/dependency-register.md.</summary>
    public const string DataSha256 = "77D192552598E5D03AEBF5CFDA17A81F2A19B455F83595BE83B2A47AC5667266";
    private const string ZoneId = "Europe/Stockholm";
    private const string PinnedTzdbVersion = "2026f";
    private const string NodaTimeVersion = "3.3.7";
    // Convention for date, month and year forms before 1900-01-01 (contracts 7.3.3 and 7.5): the fixed offset +01:00.
    private const int PreStartOffsetMilliseconds = 3_600_000;
    private static readonly CivilDate FirstPlayableDate = CivilDate.Create(1900, 1, 1);
    private readonly DateTimeZone _zone;
    /// <summary>Loads the embedded data and verifies it. Throws <see cref="InvalidOperationException"/> if the data does not match the pins.</summary>
    public NodaTimeCivilTimeRules()
    {
        using var resource = typeof(NodaTimeCivilTimeRules).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded time-zone data '{ResourceName}' is missing.");
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        var bytes = buffer.ToArray();
        var actualSha256 = Convert.ToHexString(SHA256.HashData(bytes));
        if (!string.Equals(actualSha256, DataSha256, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The embedded time-zone data has SHA-256 {actualSha256}, expected {DataSha256}. It is never replaced silently.");
        }
        var source = TzdbDateTimeZoneSource.FromStream(new MemoryStream(bytes));
        if (!string.Equals(source.TzdbVersion, PinnedTzdbVersion, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The time-zone data is TZDB {source.TzdbVersion}, expected {PinnedTzdbVersion}.");
        }
        _zone = new DateTimeZoneCache(source)[ZoneId];
    }
    /// <summary>One shared instance. The object is immutable and thread safe.</summary>
    public static NodaTimeCivilTimeRules Instance { get; } = new();
    public string PolicyName => "Stockholm-2";
    public int PolicyVersion => 2;
    public string TzdbVersion => PinnedTzdbVersion;
    public string DataIdentity =>
        string.Create(CultureInfo.InvariantCulture, $"tzdb {PinnedTzdbVersion} + backzone ({ZoneId}); NodaTime {NodaTimeVersion}; nzd sha256 {DataSha256}");
    public UtcOffset OffsetAt(WorldInstant instant) =>
        UtcOffset.FromSeconds(_zone.GetUtcOffset(ToInstant(instant)).Seconds);
    public LocalTimeMapping ResolveLocal(CivilDateTime local)
    {
        var mapping = _zone.MapLocal(ToLocalDateTime(local));
        switch (mapping.Count)
        {
            case 1:
                return new LocalTimeMapping.Unique(ToZoned(mapping.Single()));
            case 2:
                return new LocalTimeMapping.Ambiguous(ToZoned(mapping.First()), ToZoned(mapping.Last()));
            default:
                return new LocalTimeMapping.Nonexistent(
                    FromInstant(mapping.LateInterval.Start),
                    UtcOffset.FromSeconds(mapping.EarlyInterval.WallOffset.Seconds),
                    UtcOffset.FromSeconds(mapping.LateInterval.WallOffset.Seconds));
        }
    }
    public WorldInstant StartOfDay(CivilDate date)
    {
        var midnight = CivilDateTime.Create(date, 0, 0);
        if (date < FirstPlayableDate)
        {
            return new WorldInstant(midnight.LocalEpochMilliseconds - PreStartOffsetMilliseconds);
        }
        return ResolveLocal(midnight) switch
        {
            LocalTimeMapping.Unique u => u.Value.Instant,
            LocalTimeMapping.Ambiguous a => a.Earlier.Instant,
            LocalTimeMapping.Nonexistent n => n.Transition,
            _ => throw new InvalidOperationException("Unreachable: a local time mapping has exactly three cases."),
        };
    }
    private static Instant ToInstant(WorldInstant instant) => Instant.FromUnixTimeMilliseconds(instant.Milliseconds);
    private static WorldInstant FromInstant(Instant instant) => new(instant.ToUnixTimeMilliseconds());
    private static LocalDateTime ToLocalDateTime(CivilDateTime local) =>
        new(local.Date.Year, local.Date.Month, local.Date.Day, local.Hour, local.Minute, local.Second, local.Millisecond);
    private static ZonedInstant ToZoned(ZonedDateTime zoned) =>
        new(FromInstant(zoned.ToInstant()), UtcOffset.FromSeconds(zoned.Offset.Seconds));
}
