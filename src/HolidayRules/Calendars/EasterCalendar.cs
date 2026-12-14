using HolidayRules.Evaluation;
using HolidayRules.Parsing;

namespace HolidayRules.Calendars;

/// <summary>
/// Port of EasterCalendarPlugin.js over date-easter 1.1.0's Gauss computus: Western Easter (<c>easter</c>) and
/// Orthodox Easter (<c>orthodox</c>, the Julian computus shifted to the Gregorian calendar), plus a day offset.
/// </summary>
internal sealed class EasterCalendar : ICalendar
{
    public string[] FnNames => ["easter"];

    public IReadOnlyList<CalendarDate> Calculate(RuleNode node, int year)
    {
        var easter = (EasterNode)node;
        if (year < 1) return []; // date-easter reads year 0 as "the current year"; nothing real asks for it
        var (month, day) = easter.Type == "orthodox" ? Compute(year, julian: true, gregorian: true) : Compute(year, false, false);
        var date = new CalDate(year, month, day).SetOffset(easter.Offset);
        return [new CalendarDate(date.Year, date.Month, date.Day)];
    }

    // date-easter's _easter: https://de.wikipedia.org/wiki/Gau%C3%9Fsche_Osterformel (ergaenzte Formel).
    private static (int Month, int Day) Compute(int year, bool julian, bool gregorian)
    {
        var k = year / 100;
        var m = 15 + (3 * k + 3) / 4 - (8 * k + 13) / 25;
        var s = 2 - (3 * k + 3) / 4;
        if (julian)
        {
            m = 15;
            s = 0;
        }

        var a = year % 19;
        var d = (19 * a + m) % 30;
        var r = (int)Math.Floor((d + a / 11.0) / 29);
        var og = 21 + d - r;
        var sz = 7 - (year + year / 4 + s) % 7;
        var oe = 7 - (og - sz) % 7;
        var os = og + oe;
        if (gregorian) os += year / 100 - year / 400 - 2;

        // March (31), April (30), May (31), ... counted from 1 March.
        int[] daysPerMonth = [0, 31, 28, 31, 30, 31, 30, 31, 31];
        var dayOfMonth = os;
        int month;
        for (month = 3; month < 8; month++)
        {
            if (dayOfMonth <= daysPerMonth[month]) break;
            dayOfMonth -= daysPerMonth[month];
        }

        return (month, dayOfMonth);
    }
}
