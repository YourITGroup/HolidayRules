using HolidayRules.Evaluation;
using HolidayRules.Parsing;

namespace HolidayRules.Calendars;

/// <summary>
/// Port of HijriCalendarPlugin.js (rule <c>fn</c> <c>islamic</c>), table-driven over 1969-2077. The plugin starts each
/// date six hours early (offsetMinutes -360, the eve). That offset is kept on the date so a duration counts from the
/// eve as in date-holidays (<c>1 Shawwal PT78H</c> ends on day 3); the occurrence is still reported on the main day.
/// </summary>
internal sealed class HijriCalendar : ICalendar
{
    private static readonly Lazy<CalendarTable> Table = new(() => CalendarTable.Load("HolidayRules.Calendars.Data.hijri.json"));

    public string[] FnNames => ["islamic"];

    public IReadOnlyList<CalendarDate> Calculate(RuleNode node, int year)
    {
        var hijri = (HijriNode)node;
        return Table.Value.Map(hijri.Day, hijri.Month, hijri.Year, year);
    }
}
