namespace HolidayRules.Evaluation;

/// <summary>The calendars the engine evaluates. Add a calendar by listing it in <see cref="All"/>.</summary>
internal static class CalendarRegistry
{
    private static readonly ICalendar[] All =
    [
        // One line per calendar, added by the calendar's own task.
    ];

    private static readonly Dictionary<string, ICalendar> ByFn = All
        .SelectMany(c => c.FnNames.Select(fn => (fn, c)))
        .ToDictionary(x => x.fn, x => x.c, StringComparer.Ordinal);

    public static bool TryGet(string fn, out ICalendar calendar) => ByFn.TryGetValue(fn, out calendar!);
}
