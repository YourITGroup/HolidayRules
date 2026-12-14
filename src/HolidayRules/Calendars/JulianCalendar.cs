using HolidayRules.Evaluation;
using HolidayRules.Parsing;

namespace HolidayRules.Calendars;

/// <summary>
/// Port of JulianCalendarPlugin.js: a date in the Julian calendar (<c>julian 12-25</c>), converted with
/// astronomia 4.3.1's Meeus day-number algorithms. A year in the rule is a Julian year.
/// </summary>
internal sealed class JulianCalendar : ICalendar
{
    public string[] FnNames => ["julian"];

    public IReadOnlyList<CalendarDate> Calculate(RuleNode node, int year)
    {
        var julian = (JulianNode)node;
        if (julian.Year != 0 && julian.Year != year) return [];

        var (y, m, d) = ToGregorian(year, julian.Month, julian.Day);
        return [new CalendarDate(y, m, d)];
    }

    // CalendarToJD(.., isJulian) + JDToCalendar(.., Gregorian), on the integer day number (jd + 0.5).
    private static (int Year, int Month, int Day) ToGregorian(long year, int month, int day)
    {
        if (month < 3)
        {
            year--;
            month += 12;
        }

        var z = FloorDiv(36525 * (year + 4716), 100) + FloorDiv(306 * (month + 1), 10) + day - 1524;

        var alpha = FloorDiv(z * 100 - 186721625, 3652425);
        var a = z + 1 + alpha - FloorDiv(alpha, 4);
        var b = a + 1524;
        var c = FloorDiv(b * 100 - 12210, 36525);
        var d = FloorDiv(36525 * c, 100);
        var e = FloorDiv((b - d) * 10000, 306001);
        var dayOfMonth = (int)(b - d - FloorDiv(306001 * e, 10000));
        var m = e is 14 or 15 ? e - 13 : e - 1;
        var y = m < 3 ? c - 4715 : c - 4716;
        return ((int)y, (int)m, dayOfMonth);
    }

    private static long FloorDiv(long a, long b) => (long)Math.Floor((double)a / b);
}
