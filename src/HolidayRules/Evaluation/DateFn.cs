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
                    if (fn is CalendarNode)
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
