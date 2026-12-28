using System.Globalization;
using StadensFall.Content.Diagnostics;
using StadensFall.Core.Time;

namespace StadensFall.Content.Validation;

/// <summary>
/// The authored civil date forms of content contracts 7.4: <c>date</c> (<c>YYYY-MM-DD</c>), <c>month</c> (<c>YYYY-MM</c>) and <c>year</c> (<c>YYYY</c>), proleptic
/// Gregorian, validated against the calendar including leap years (1900 and 2100 are not leap years). The supported range is year 1 to 2199 (contracts 7.3.4: the
/// lower bound of the date representation, <see cref="AuthoredTime.LatestDate"/> above): anything else is <c>SFC-SCHEMA-006</c>. Anything that is not the grammar or
/// not a calendar date is <c>SFC-SCHEMA-005</c>. A month or year is represented by its first day.
/// </summary>
internal static class CivilDateText
{
    public static bool TryParse(string text, out CivilDate date, out string? code, out string? message) =>
        TryParse(text, "date", out date, out code, out message);

    public static bool TryParse(string text, string form, out CivilDate date, out string? code, out string? message)
    {
        date = default;
        code = null;
        message = null;
        var expectedLength = form switch { "date" => 10, "month" => 7, _ => 4 };
        var shape = form switch { "date" => "YYYY-MM-DD", "month" => "YYYY-MM", _ => "YYYY" };
        var year = 0;
        var month = 1;
        var day = 1;
        var ok = text.Length == expectedLength
            && text.Take(4).All(char.IsAsciiDigit)
            && int.TryParse(text.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out year);
        if (ok && form != "year")
        {
            ok = text[4] == '-' && char.IsAsciiDigit(text[5]) && char.IsAsciiDigit(text[6])
                && int.TryParse(text.AsSpan(5, 2), NumberStyles.None, CultureInfo.InvariantCulture, out month);
        }

        if (ok && form == "date")
        {
            ok = text[7] == '-' && char.IsAsciiDigit(text[8]) && char.IsAsciiDigit(text[9])
                && int.TryParse(text.AsSpan(8, 2), NumberStyles.None, CultureInfo.InvariantCulture, out day);
        }

        if (!ok)
        {
            code = DiagnosticCodes.SchemaInvalidTime;
            message = $"'{text}' is not a {form}. The form is {shape} (contracts 7.4).";
            return false;
        }

        if (year < 1 || year > AuthoredTime.LatestYear)
        {
            code = DiagnosticCodes.SchemaTimeOutOfRange;
            message = $"'{text}' is outside the supported range: year 1 to {AuthoredTime.LatestYear} (contracts 7.3.3).";
            return false;
        }

        if (!CivilDate.TryCreate(year, month, day, out date))
        {
            code = DiagnosticCodes.SchemaInvalidTime;
            message = $"'{text}' is not a date of the proleptic Gregorian calendar.";
            return false;
        }

        return true;
    }
}
