using HolidayRules.Calendars;
using HolidayRules.Calendars.Chinese;

namespace HolidayRules.Evaluation;

/// <summary>The calendars the engine evaluates. Add a calendar by listing it in <see cref="Calendars"/>.</summary>
internal static class CalendarRegistry
{
    internal static readonly ICalendar[] Calendars =
    [
        // One line per calendar, added by the calendar's own task.
        new EasterCalendar(),
        new JulianCalendar(),
        new HijriCalendar(),
        new HebrewCalendar(),
        new JalaaliCalendar(),
        new LunisolarCalendar(),
    ];

    private static readonly Dictionary<string, ICalendar> ByFn = Calendars
        .SelectMany(c => c.FnNames.Select(fn => (fn, c)))
        .ToDictionary(x => x.fn, x => x.c, StringComparer.Ordinal);

    public static bool TryGet(string fn, out ICalendar calendar) => ByFn.TryGetValue(fn, out calendar!);
}
