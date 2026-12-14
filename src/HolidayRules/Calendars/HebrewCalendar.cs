using HolidayRules.Evaluation;
using HolidayRules.Parsing;

namespace HolidayRules.Calendars;

/// <summary>
/// Port of HebrewCalendarPlugin.js, table-driven over 1968-2100. As for Hijri, the eve offset stays on the date and the
/// occurrence is reported on the main day.
/// </summary>
internal sealed class HebrewCalendar : ICalendar
{
    private static readonly Lazy<CalendarTable> Table = new(() => CalendarTable.Load("HolidayRules.Calendars.Data.hebrew.json"));

    public string[] FnNames => ["hebrew"];

    public IReadOnlyList<CalendarDate> Calculate(RuleNode node, int year)
    {
        var hebrew = (HebrewNode)node;
        return Table.Value.Map(hebrew.Day, hebrew.Month, hebrew.Year, year);
    }
}
