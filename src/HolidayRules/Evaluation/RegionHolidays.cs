namespace HolidayRules.Evaluation;

/// <summary>One evaluated occurrence of a region's holiday.</summary>
/// <param name="Holiday">The holiday.</param>
/// <param name="Occurrence">Its dates and times.</param>
/// <param name="Substitute">Reported as a substitute: the date is one and the holiday's entry says <c>substitute</c>.</param>
internal sealed record RegionOccurrence(HolidayDefinition Holiday, EventOccurrence Occurrence, bool Substitute)
{
    /// <summary>The id it is reported with: the holiday's, plus <c>-substitute</c> for a substitute.</summary>
    public string Id => Substitute ? Holiday.Id + "-substitute" : Holiday.Id;
}

/// <summary>
/// Port of Holidays.js' <c>getHolidays</c> (without its time zones) for one region, and the region's other holidays
/// that <c>bridge</c> and <c>if is holiday</c> rules look at. Holds a fresh <see cref="DateFn"/> (with its per-year
/// cache) for every holiday, so it is per call and per thread; the definitions it reads are immutable.
/// </summary>
internal sealed class RegionHolidays : IHolidayContext
{
    // Holidays.js' bridge re-enters a holiday that is still being calculated (ruleIfHoliday skips those). That always
    // ends in date-holidays' own data; two bridge rules that look at each other would recurse without end, in
    // date-holidays as here. Past this depth a re-entry is skipped, so that case cannot overflow the stack.
    private const int MaxReentry = 16;

    private readonly (HolidayDefinition Holiday, DateFn Fn)[] _holidays;
    private int _reentry;

    public RegionHolidays(IReadOnlyList<HolidayDefinition> holidays) =>
        _holidays = holidays.Select(h => (h, new DateFn(h.RuleKey, h.Nodes, h.Options, this))).ToArray();

    public IEnumerable<(CalEvent Event, string Type)> OtherHolidays(string ruleStr, int year, bool skipCalculating)
    {
        foreach (var (holiday, fn) in _holidays)
        {
            if (fn.RuleStr == ruleStr) continue;
            var reentering = fn.IsCalculating(year);
            if (reentering && (skipCalculating || _reentry >= MaxReentry)) continue;

            CalEvent ev;
            if (reentering) _reentry++;
            try
            {
                ev = fn.InYear(year);
            }
            finally
            {
                if (reentering) _reentry--;
            }

            yield return (ev, holiday.TypeName);
        }
    }

    /// <summary>
    /// The region's occurrences that belong to <paramref name="year"/> (a holiday's dates in that year, including
    /// ones moved into it from a neighbouring year), in date-holidays' order: by start, then type (public first),
    /// then plain rules before substitute rules, then shorter rules first. As in date-holidays, a second occurrence
    /// with the same id and start instant is dropped (the first wins).
    /// </summary>
    public IReadOnlyList<RegionOccurrence> InYear(int year)
    {
        var all = new List<RegionOccurrence>();
        foreach (var (holiday, fn) in _holidays)
        {
            foreach (var o in fn.InYear(year).Get())
            {
                all.Add(new RegionOccurrence(holiday, o, holiday.Substitute && o.Substitute));
            }
        }

        var seen = new HashSet<(string, long)>();
        return Sort(all).Where(o => seen.Add((o.Id, o.Occurrence.StartSeconds))).ToList();
    }

    /// <summary>Holidays.js' sort; stable, like the JavaScript sort it ports.</summary>
    public static IEnumerable<RegionOccurrence> Sort(IEnumerable<RegionOccurrence> occurrences) =>
        occurrences
            .OrderBy(o => o.Occurrence.StartSeconds)
            .ThenByDescending(o => o.Holiday.TypeRank)
            .ThenBy(o => o.Holiday.RuleIndex)
            .ThenBy(o => o.Holiday.RuleKey.Length);
}
