using HolidayRules.Parsing;

namespace HolidayRules.Evaluation;

/// <summary>Port of DateFn.js: one rule string, evaluated per year.</summary>
internal sealed class DateFn
{
    private readonly Dictionary<int, CalEvent> _cache = [];
    private readonly HashSet<int> _calculating = [];
    private readonly PostRuleOptions? _options;
    private readonly IHolidayContext? _holidays;

    public DateFn(string ruleStr, PostRuleOptions? options = null, IHolidayContext? holidays = null)
    {
        RuleStr = ruleStr;
        _options = options;
        _holidays = holidays;
        var parsed = RuleParser.Parse(ruleStr);
        Rules = parsed.Nodes ?? [];
        ErrorMessage = parsed.Error;
        Ok = parsed.Error is null && parsed.Nodes is not null;
    }

    /// <summary>A rule already parsed (and checked with <see cref="RuleCheck"/>); <paramref name="ruleStr"/> is its key.</summary>
    public DateFn(string ruleStr, IReadOnlyList<RuleNode> rules, PostRuleOptions? options = null, IHolidayContext? holidays = null)
    {
        RuleStr = ruleStr;
        _options = options;
        _holidays = holidays;
        Rules = rules;
        Ok = true;
    }

    public string RuleStr { get; }

    public IReadOnlyList<RuleNode> Rules { get; }

    public bool Ok { get; }

    public string? ErrorMessage { get; }

    public bool IsCalculating(int year) => _calculating.Contains(year);

    /// <summary>The event for <paramref name="year"/>: dates in the year, and neighbours that overlap into it.</summary>
    public CalEvent InYear(int year)
    {
        if (!Ok) throw new InvalidOperationException($"The rule '{RuleStr}' does not parse: {ErrorMessage}");
        if (_cache.TryGetValue(year, out var cached)) return cached;

        _calculating.Add(year);
        try
        {
            RuleApplier? ruleFn = null;
            var postProc = new PostRule(RuleStr, _options, _holidays);

            foreach (var rule in Rules)
            {
                if (rule is DateFnNode fn)
                {
                    CalEvent calEvent;
                    if (fn is EveryWeeksNode or WeekdayInEveryMonthNode)
                    {
                        calEvent = ExtensionEvent(fn, year);
                    }
                    else if (fn is CalendarNode)
                    {
                        calEvent = CalendarEvent(fn, year);
                    }
                    else
                    {
                        var g = (GregorianNode)fn;
                        calEvent = new CalEvent(g.Year, g.Month, g.Day);
                        // run over neighbouring years to catch overlaps
                        calEvent.InYear(year - 1).InYear(year).InYear(year + 1);
                    }

                    postProc.Push(calEvent);
                    ruleFn = new RuleApplier(calEvent);
                }
                else
                {
                    if (ruleFn is null) throw new InvalidOperationException($"The rule '{RuleStr}' does not start with a date.");
                    ruleFn.Resolve(rule);
                    postProc.Resolve(rule, year);
                }
            }

            var ev = postProc.GetEvent(year);
            _cache[year] = ev;
            return ev;
        }
        finally
        {
            _calculating.Remove(year);
        }
    }

    /// <summary>
    /// The editor extensions' dates for <paramref name="year"/> and its neighbours (as a calendar does; a later
    /// shift can move a date into the year). <c>PostRule</c> then keeps the ones that fall in <paramref name="year"/>,
    /// so no date is reported by two years.
    /// </summary>
    private static CalEvent ExtensionEvent(DateFnNode node, int year)
    {
        var ev = new CalEvent();
        switch (node)
        {
            case EveryWeeksNode n:
            {
                var first = new DateOnly(Math.Max(1, year - 1), 1, 1).DayNumber;
                var last = new DateOnly(Math.Min(9999, year + 1), 12, 31).DayNumber;
                var since = n.Since.DayNumber;
                var step = 7 * n.Weeks;
                var day = since >= first ? since : since + (first - since + step - 1) / step * step;
                for (; day <= last; day += step)
                {
                    var d = DateOnly.FromDayNumber(day);
                    ev.Dates.Add(new CalDate(d.Year, d.Month, d.Day));
                }
                break;
            }
            case WeekdayInEveryMonthNode n:
                for (var y = Math.Max(1, year - 1); y <= Math.Min(9999, year + 1); y++)
                {
                    for (var month = 1; month <= 12; month++)
                    {
                        var day = NthWeekday(y, month, n.Count, n.Weekday);
                        if (day is { } found) ev.Dates.Add(new CalDate(y, month, found));
                    }
                }
                break;
        }

        return ev;
    }

    /// <summary>The day of month of the nth (or, for -1, last) <paramref name="weekday"/>, or null when the month has none.</summary>
    private static int? NthWeekday(int year, int month, int count, DayOfWeek weekday)
    {
        var length = DateTime.DaysInMonth(year, month);
        if (count < 0)
        {
            var lastDow = (int)new DateOnly(year, month, length).DayOfWeek;
            return length - (lastDow - (int)weekday + 7) % 7;
        }

        var firstDow = (int)new DateOnly(year, month, 1).DayOfWeek;
        var day = 1L + ((int)weekday - firstDow + 7) % 7 + (count - 1L) * 7; // long: count is user-supplied
        return day <= length ? (int)day : null;
    }

    private static CalEvent CalendarEvent(DateFnNode node, int year)
    {
        if (!CalendarRegistry.TryGet(node.Fn, out var calendar))
        {
            throw new InvalidOperationException($"The '{node.Fn}' calendar is not supported.");
        }

        var ev = new CalEvent();
        for (var calendarYear = year - 1; calendarYear <= year + 1; calendarYear++)
        {
            foreach (var date in calendar.Calculate(node, calendarYear))
            {
                var calDate = new CalDate(date.Year, date.Month, date.Day);
                if (date.OffsetMinutes is { } minutes) calDate.CalendarOffsetMinutes = minutes;
                if (date.Duration is { } duration)
                {
                    calDate.SetDuration(duration);
                    calDate.CalendarDuration = duration;
                }

                ev.Dates.Add(calDate);
            }
        }

        return ev;
    }
}
