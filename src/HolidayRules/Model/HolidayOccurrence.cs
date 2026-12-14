namespace HolidayRules;

/// <summary>One occurrence of a region's holiday.</summary>
/// <param name="Id">
/// The holiday's stable id from the rule file; for a substitute occurrence, that id plus <c>-substitute</c>.
/// </param>
/// <param name="Name">The name in the first language that matched (see <see cref="HolidayCatalog.Holidays"/>).</param>
/// <param name="Names">Every name the rule file has, by language code as written in the file.</param>
/// <param name="Start">
/// The day the holiday is reported on. Hebrew and Islamic holidays, which begin the evening before, are reported on
/// their main day.
/// </param>
/// <param name="End">The last day, inclusive; equals <paramref name="Start"/> for a one-day holiday.</param>
/// <param name="Type">The holiday's type.</param>
/// <param name="Substitute">True for a substitute day (a day off in place of a holiday that fell on a weekend).</param>
/// <param name="StartTime">The time of day it starts (<c>12-24 14:00</c>), or null when it starts at midnight.</param>
/// <param name="EndTime">The time of day it ends on its start day, or null when it runs to midnight or past it.</param>
public sealed record HolidayOccurrence(
    string Id,
    string Name,
    IReadOnlyDictionary<string, string> Names,
    DateOnly Start,
    DateOnly End,
    HolidayType Type,
    bool Substitute,
    TimeOnly? StartTime,
    TimeOnly? EndTime);
