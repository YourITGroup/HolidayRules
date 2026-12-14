using System.Reflection;
using System.Text.Json;
using HolidayRules.Evaluation;
using HolidayRules.Parsing;

namespace HolidayRules.Calendars;

/// <summary>
/// A Hijri or Hebrew table from date-holidays-parser's <c>internal/*-calendar.js</c>, converted to JSON and embedded:
/// for each Gregorian year, per calendar month, the Gregorian (month0, day, yearOffset) of the month's first day
/// (a month can start twice in one Gregorian year, so the arrays hold triples). Loaded on first use.
/// </summary>
internal sealed class CalendarTable
{
    private readonly Dictionary<int, int[]?[]> _years;

    private CalendarTable(int baseYear, Dictionary<int, int[]?[]> years)
    {
        BaseYear = baseYear;
        _years = years;
    }

    /// <summary>The plugins start each date six hours early (the eve, 18:00). <see cref="CalEvent"/> still reports the main day, but a duration counts from the eve.</summary>
    public const int EveOffsetMinutes = -360;

    /// <summary>The calendar year the offsets in the table count from (<c>calendar.year</c> in the JS).</summary>
    public int BaseYear { get; }

    public static CalendarTable Load(string resourceName)
    {
        using var stream = typeof(CalendarTable).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"The embedded table '{resourceName}' is missing.");
        using var doc = JsonDocument.Parse(stream);
        var years = new Dictionary<int, int[]?[]>();
        foreach (var year in doc.RootElement.GetProperty("years").EnumerateObject())
        {
            years[int.Parse(year.Name)] = year.Value.EnumerateArray()
                .Select(m => m.ValueKind == JsonValueKind.Null ? null : m.EnumerateArray().Select(n => n.GetInt32()).ToArray())
                .ToArray();
        }

        return new CalendarTable(doc.RootElement.GetProperty("year").GetInt32(), years);
    }

    /// <summary>
    /// Port of mapCalendarDates.js: the Gregorian dates in <paramref name="gregorianYear"/> that fall on
    /// <paramref name="day"/> of <paramref name="month"/> (1-based; <paramref name="year"/> 0 for every year). Empty
    /// when the table does not cover the year and its neighbours. Each date is the main day, carrying the eve offset.
    /// </summary>
    public IReadOnlyList<CalendarDate> Map(int day, int month, int year, int gregorianYear)
    {
        if (!_years.ContainsKey(gregorianYear - 1) || !_years.ContainsKey(gregorianYear)
            || !_years.ContainsKey(gregorianYear + 1))
        {
            return [];
        }

        var dates = new List<CalendarDate>();
        for (var y = gregorianYear - 1; y <= gregorianYear + 1; y++)
        {
            var months = _years[y];
            if (month < 1 || month > months.Length) continue;
            var firstDays = months[month - 1];
            if (firstDays is null) continue;

            for (var i = 0; i + 2 < firstDays.Length; i += 3)
            {
                if (year != 0 && year != BaseYear + firstDays[i + 2]) continue;

                var date = new CalDate(y, firstDays[i] + 1, firstDays[i + 1]).SetOffset(day - 1);
                if (date.Year == gregorianYear) dates.Add(new CalendarDate(date.Year, date.Month, date.Day, EveOffsetMinutes));
            }
        }

        return dates;
    }
}
