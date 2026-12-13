using HolidayRules.Parsing;

namespace HolidayRules.Evaluation;

/// <summary>Port of Rule.js: applies the rule tokens that follow a date to that date's <see cref="CalEvent"/>.</summary>
internal sealed class RuleApplier(CalEvent calEvent)
{
    private static readonly string[] DayNames =
        ["sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday"];

    private string? _modifier;

    public CalEvent Event => calEvent;

    /// <summary>Applies one token; tokens that need other holidays (bridge, if is holiday) are PostRule's.</summary>
    public RuleApplier Resolve(RuleNode rule)
    {
        switch (rule)
        {
            case DateDirNode n:
                DateDir(n.Count, n.Weekday, n.Direction, []);
                break;
            case DateIfThenNode n:
                DateIfThen(n);
                break;
            case WeekdayNode n:
                Weekday(n);
                break;
            case TimeNode n:
                foreach (var date in calEvent.Dates) SetTime(date, n.Hour, n.Minute);
                break;
            case DurationNode n:
                foreach (var date in calEvent.Dates) SetDuration(date, n.Duration);
                break;
            case ActiveFromNode n:
                calEvent.SetActive(new CalDate(n.Year, n.Month, n.Day).ToSeconds(), null);
                break;
            case ActiveToNode n:
                calEvent.SetActive(null, new CalDate(n.Year, n.Month, n.Day).ToSeconds());
                break;
            case YearNode n:
                Year(n);
                break;
            case ModifierNode n:
                _modifier = n.Modifier;
                break;
        }

        return this;
    }

    /// <summary><c>2nd monday after</c>, <c>sunday before</c>; also the "if is holiday then next monday omit ..." move.</summary>
    public void DateDir(int count, string? weekdayName, string? direction, IReadOnlyList<string> omit)
    {
        var omitWeekdays = omit.Select(DayIndex).Where(i => i >= 0).ToList();

        bool IsOmitDay(int offset, int weekday)
        {
            var wd = offset + weekday;
            while (wd < 0) wd += 70;
            return omitWeekdays.Contains(wd % 7);
        }

        foreach (var date in calEvent.Dates)
        {
            var c = count - 1;
            var weekday = date.GetDay();
            var ruleWeekday = weekdayName is null ? -1 : DayIndex(weekdayName);

            var isDirBefore = direction is "before" or "previous";
            // correct count if weekday is same for next direction
            if (direction == "next" && weekday == ruleWeekday) c += 1;

            int offset;
            if (weekdayName == "day")
            {
                var i = 0;
                if (isDirBefore)
                {
                    offset = (c + 1) * -1;
                    while (i++ < 7 && IsOmitDay(offset, weekday)) offset -= 1;
                }
                else
                {
                    offset = c + 1;
                    while (i++ < 7 && IsOmitDay(offset, weekday)) offset += 1;
                }
            }
            else
            {
                if (ruleWeekday < 0) continue; // JS computes NaN and leaves the date alone
                if (isDirBefore)
                {
                    if (weekday == ruleWeekday) c++;
                    offset = ((7 + weekday - ruleWeekday) % 7 + c * 7) * -1;
                }
                else
                {
                    offset = (7 - weekday + ruleWeekday) % 7 + c * 7;
                }
            }

            if (offset != 0) date.SetOffset(offset);
        }
    }

    private void DateIfThen(DateIfThenNode rule)
    {
        var dates = new List<CalDate>();

        calEvent.Dates = calEvent.Dates.Select(date =>
        {
            if (date.Locked) return date;
            var weekday = date.GetDay();
            if (rule.If.Contains(DayNames[weekday]))
            {
                if (_modifier == "and")
                {
                    var copy = new CalDate(date)
                    {
                        CalendarOffsetMinutes = date.CalendarOffsetMinutes,
                        CalendarDuration = date.CalendarDuration,
                    };
                    dates.Add(copy);
                    date.Substitute = true;
                }

                date.Filtered = false;
                if (!string.IsNullOrEmpty(rule.Then))
                {
                    var then = DayIndex(rule.Then);
                    var offset = 0;
                    if (then >= 0) // an unknown weekday is NaN in JS: no move, but still locked
                    {
                        if (rule.Direction == "previous")
                        {
                            offset = -1 * ((7 + weekday - then) % 7);
                            if (offset == 0) offset = -7;
                        }
                        else
                        {
                            offset = (7 - weekday + then) % 7;
                            if (offset == 0) offset = 7;
                        }
                    }

                    date.SetOffset(offset);
                    date.Locked = true;
                    if (_modifier == "substitutes") date.Substitute = true;
                }

                foreach (var inner in rule.Rules ?? [])
                {
                    switch (inner)
                    {
                        case TimeNode t:
                            SetTime(date, t.Hour, t.Minute);
                            break;
                        case DurationNode d:
                            SetDuration(date, d.Duration);
                            break;
                    }
                }
            }
            else if (_modifier == "substitutes")
            {
                date.Filtered = true;
            }

            return date;
        }).ToList();
        calEvent.Dates = dates.Concat(calEvent.Dates).ToList();
    }

    private void Weekday(WeekdayNode rule) =>
        calEvent.Dates = calEvent.Dates.Where(date =>
        {
            var match = rule.If.Contains(DayNames[date.GetDay()]);
            return rule.Not ? !match : match;
        }).ToList();

    private void Year(YearNode rule) =>
        calEvent.Dates = calEvent.Dates.Where(date =>
        {
            if (rule.Cardinality is not null)
            {
                return rule.Cardinality switch
                {
                    "leap" => IsLeapYear(date.Year),
                    "non-leap" => !IsLeapYear(date.Year),
                    "even" => (date.Year + 1) % 2 != 0,
                    "odd" => date.Year % 2 != 0,
                    _ => false,
                };
            }

            if (rule is { Every: { } every, Since: { } since })
            {
                return every != 0 && (date.Year - since) % every == 0;
            }

            return false;
        }).ToList();

    private static bool IsLeapYear(int year) => year % 400 == 0 || (year % 4 == 0 && year % 100 != 0);

    // Rule.js' setCalendarTime / setCalendarDuration: an explicit time or duration replaces the calendar's own.
    private static void SetTime(CalDate date, int hour, int minute)
    {
        date.CalendarOffsetMinutes = null;
        date.CalendarDuration = null;
        date.SetTime(hour, minute);
    }

    private static void SetDuration(CalDate date, double duration)
    {
        date.Duration = duration;
        date.CalendarDuration = duration;
    }

    private static int DayIndex(string name) => Array.IndexOf(DayNames, name);
}
