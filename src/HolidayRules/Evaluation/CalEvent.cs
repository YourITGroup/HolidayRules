namespace HolidayRules.Evaluation;

/// <summary>An active range from <c>since</c>/<c>prior to</c>; seconds as <see cref="CalDate.ToSeconds"/>.</summary>
internal sealed class ActiveRange
{
    public long? From { get; set; }
    public long? To { get; set; }
}

/// <summary>One evaluated occurrence of an event, in dates (and the times when it is part of a day).</summary>
/// <param name="Start">The date the occurrence is reported on (the main day).</param>
/// <param name="End">Last day, inclusive.</param>
/// <param name="StartTime">Start time of day when the holiday starts part way through the day, else null.</param>
/// <param name="EndTime">End time of day when it ends part way through a day, else null.</param>
/// <param name="Substitute">True for a substitute day.</param>
internal sealed record EventOccurrence(DateOnly Start, DateOnly End, TimeOnly? StartTime, TimeOnly? EndTime, bool Substitute)
{
    /// <summary>
    /// The start instant date-holidays sorts and de-duplicates by, as <see cref="CalDate.ToSeconds"/>: for an eve
    /// holiday, the evening before <see cref="Start"/>.
    /// </summary>
    public long StartSeconds { get; init; }
}

/// <summary>Port of CalEvent.js: the dates one rule yields around a year.</summary>
internal sealed class CalEvent
{
    private readonly int? _year;
    private readonly int? _month;
    private readonly int? _day;

    /// <summary>An event without a date of its own (a calendar plugin fills <see cref="Dates"/>).</summary>
    public CalEvent()
    {
    }

    /// <summary>An event on a Gregorian date; the year may be null (every year).</summary>
    public CalEvent(int? year, int? month, int? day)
    {
        _year = year;
        _month = month;
        _day = day;
    }

    public bool Substitute { get; set; }

    public List<CalDate> Dates { get; set; } = [];

    /// <summary>Ranges from <c>since</c>/<c>prior to</c>; null when none were given.</summary>
    public List<ActiveRange>? Active { get; private set; }

    public CalEvent InYear(int year)
    {
        var d = new CalDate(_year, _month, _day).Update();
        if (!(d.Year != 0 && d.Year != year))
        {
            d.Year = year;
            Dates.Add(d);
        }

        return this;
    }

    public void Reset() => Dates = [];

    public bool IsEqualDate(CalEvent other)
    {
        var res = false;
        foreach (var thisDate in Dates)
        {
            foreach (var date in other.Dates)
            {
                res = res || thisDate.IsEqualDate(date);
            }
        }

        return res;
    }

    public CalEvent FilterDisabled(int? year, int? month)
    {
        if (year is null or 0) return this;
        Dates = Dates.Where(date =>
        {
            var disable = month is not null and not 0
                ? date.Year == year && date.Month == month
                : date.Year == year;
            return !disable;
        }).ToList();
        return this;
    }

    public CalEvent FilterActive(int year, List<ActiveRange>? active = null)
    {
        active ??= Active;
        Dates = Dates.Where(date => !date.Filtered && IsActive(date, year, active)).ToList();
        return this;
    }

    public CalEvent SetActive(long? from, long? to)
    {
        var pushIt = true;
        Active ??= [];
        if (to is not null && from is null)
        {
            var last = Active.Count > 0 ? Active[^1] : null;
            if (last is { From: not null, To: null })
            {
                last.To = to;
                pushIt = false;
            }
        }

        if (pushIt) Active.Add(new ActiveRange { From = from, To = to });
        return this;
    }

    public void Push(CalEvent calEvent) => Dates = Dates.Concat(calEvent.Dates).ToList();

    /// <summary>Port of <c>get()</c>, reduced to dates and times (no time zone: dates are what matter).</summary>
    public IReadOnlyList<EventOccurrence> Get()
    {
        var result = new List<EventOccurrence>();
        foreach (var date in Dates)
        {
            var cdate = new CalDate(date);
            var offsetMinutes = date.CalendarOffsetMinutes;
            var start = new CalDate(cdate);
            if (offsetMinutes is { } minutes) start.SetOffset(minutes, 'm');

            CalDate end;
            if (date.CalendarDuration is { } duration)
            {
                end = new CalDate(start).SetDuration(duration).ToEndDate();
            }
            else if (offsetMinutes is not null)
            {
                end = new CalDate(start).SetOffset(1, 'd');
            }
            else
            {
                end = cdate.ToEndDate();
            }

            var (sy, sm, sd, _, _, _) = cdate.Local();
            var (sty, stm, std, sth, stmin, sts) = start.Local();
            var (ey, em, ed, eh, emin, es) = end.Local();

            // The end is exclusive: an end at exactly midnight belongs to the day before.
            var endMidnight = eh == 0 && emin == 0 && es == 0;
            var endLast = endMidnight
                ? new CalDate(ey, em, ed).SetOffset(-1)
                : new CalDate(ey, em, ed);
            var (ly, lm, ld, _, _, _) = endLast.Local();

            if (!TryDate(sy, sm, sd, out var startDate) || !TryDate(ly, lm, ld, out var endDate)) continue;

            // An eve holiday starts the evening before its main day; it is reported on the main day, with no times.
            var startsOnDay = sty == sy && stm == sm && std == sd;
            TimeOnly? startTime = startsOnDay && (sth != 0 || stmin != 0 || sts != 0)
                ? new TimeOnly(sth, stmin, sts)
                : null;
            TimeOnly? endTime = startsOnDay && !endMidnight ? new TimeOnly(eh, emin, es) : null;

            result.Add(new EventOccurrence(startDate, endDate, startTime, endTime, Substitute || date.Substitute)
            {
                StartSeconds = start.ToSeconds(),
            });
        }

        return result;
    }

    private static bool TryDate(int year, int month, int day, out DateOnly date)
    {
        if (year is < 1 or > 9999)
        {
            date = default;
            return false;
        }

        date = new DateOnly(year, month, day);
        return true;
    }

    private static bool IsActive(CalDate date, int year, List<ActiveRange>? active)
    {
        if (active is null) return date.Year == year;
        var seconds = date.ToSeconds();
        foreach (var a in active)
        {
            if (date.Year == year
                && ((a.From is { } f1 && a.To is { } t1 && f1 <= seconds && t1 > seconds)
                    || (a.From is { } f2 && a.To is null && f2 <= seconds)
                    || (a.From is null && a.To is { } t3 && t3 > seconds)))
            {
                return true;
            }
        }

        return false;
    }
}
