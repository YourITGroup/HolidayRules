using HolidayRules.Parsing;

namespace HolidayRules.Evaluation;

/// <summary>One date a calendar plugin yields: a Gregorian date, plus Hijri/Hebrew's eve offset and duration.</summary>
/// <param name="Year">Gregorian year.</param>
/// <param name="Month">Gregorian month (1..12).</param>
/// <param name="Day">Gregorian day.</param>
/// <param name="OffsetMinutes">Start offset from midnight in minutes (an eve is -360), or null.</param>
/// <param name="Duration">Duration in hours, or null for a whole day.</param>
internal sealed record CalendarDate(int Year, int Month, int Day, int? OffsetMinutes = null, double? Duration = null);

/// <summary>
/// A calendar plugin (Easter, Hijri, Chinese, ...). A calendar is one file implementing this plus one line in
/// <see cref="CalendarRegistry"/>.
/// </summary>
internal interface ICalendar
{
    /// <summary>The <c>fn</c> values of the parser nodes this calendar evaluates (e.g. <c>chinese</c>, <c>korean</c>).</summary>
    string[] FnNames { get; }

    /// <summary>
    /// The dates <paramref name="node"/> falls on in Gregorian <paramref name="year"/>. Called for year-1, year and
    /// year+1, as date-holidays does; may return none (a year outside a table).
    /// </summary>
    IReadOnlyList<CalendarDate> Calculate(RuleNode node, int year);
}
