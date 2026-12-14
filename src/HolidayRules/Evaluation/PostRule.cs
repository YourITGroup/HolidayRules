using HolidayRules.Parsing;

namespace HolidayRules.Evaluation;

/// <summary>A holiday's own options that PostRule.js reads: disabled and enabled dates, and active ranges.</summary>
/// <param name="Disable"><c>YYYY</c>, <c>YYYY-MM</c> or <c>YYYY-MM-DD</c> entries.</param>
/// <param name="Enable"><c>YYYY-MM-DD</c> replacement dates for a disabled occurrence.</param>
/// <param name="Active">The holiday's active ranges, or null.</param>
internal sealed record PostRuleOptions(
    IReadOnlyList<string>? Disable = null, IReadOnlyList<string>? Enable = null, List<ActiveRange>? Active = null);

/// <summary>The other holidays of a region, for the rules that look at them (bridge, if is holiday).</summary>
internal interface IHolidayContext
{
    /// <summary>
    /// Lazily, in the region's holiday order, the event in <paramref name="year"/> of every other holiday (not
    /// <paramref name="ruleStr"/> itself) with its type (<c>public</c>, <c>bank</c>, ...). With
    /// <paramref name="skipCalculating"/>, holidays being calculated for <paramref name="year"/> are left out, as
    /// PostRule.js' <c>ruleIfHoliday</c> does; its <c>bridge</c> does not.
    /// </summary>
    IEnumerable<(CalEvent Event, string Type)> OtherHolidays(string ruleStr, int year, bool skipCalculating);
}

/// <summary>Port of PostRule.js: rules that need all of a region's holidays, plus disable/enable and active filtering.</summary>
internal sealed class PostRule(string ruleStr, PostRuleOptions? options = null, IHolidayContext? holidays = null)
{
    private readonly List<CalEvent> _events = [];

    public void Push(CalEvent calEvent) => _events.Add(calEvent);

    public CalEvent GetEvent(int year)
    {
        Disable(year);
        var ev = _events[0];
        ev.FilterActive(year, options?.Active);
        return ev;
    }

    /// <summary>Applies the tokens PostRule handles; others are Rule's.</summary>
    public void Resolve(RuleNode rule, int year)
    {
        switch (rule)
        {
            case BridgeNode n:
                Bridge(n, year);
                break;
            case IfHolidayNode n:
                RuleIfHoliday(n, year);
                break;
        }
    }

    private void Bridge(BridgeNode rule, int year)
    {
        var found = new bool[_events.Count];
        found[0] = true;
        var type = rule.Type ?? "public";

        foreach (var (other, otherType) in holidays?.OtherHolidays(ruleStr, year, skipCalculating: false) ?? [])
        {
            for (var i = 1; i < _events.Count; i++)
            {
                if (found[i]) continue;
                if (other.IsEqualDate(_events[i]) && otherType == type) found[i] = true;
            }

            if (found.All(f => f)) break;
        }

        if (found.Any(f => !f)) _events[0].Reset();
    }

    private void RuleIfHoliday(IfHolidayNode rule, int year)
    {
        var type = rule.Type ?? "public";
        foreach (var (other, otherType) in holidays?.OtherHolidays(ruleStr, year, skipCalculating: true) ?? [])
        {
            foreach (var ev in _events)
            {
                if (other.IsEqualDate(ev) && otherType == type)
                {
                    new RuleApplier(ev).DateDir(rule.Count, rule.Weekday, rule.Direction, rule.Omit);
                    return;
                }
            }
        }
    }

    private void Disable(int year)
    {
        var disable = options?.Disable;
        if (disable is null || disable.Count == 0) return;

        var ev = _events[0];

        // check if exact event was disabled or moved
        var tmp = FindEventInYear(year, disable);
        if (tmp is not null)
        {
            if (tmp.IsEqualDate(ev))
            {
                ev.Reset();
                tmp = FindEventInYear(year, options!.Enable ?? []);
                if (tmp is not null) _events[0] = tmp;
            }

            return;
        }

        // simply check if the event can be disabled for year-(month)
        var (y, m) = FindDisabled(year, disable);
        ev.FilterDisabled(y, m);
    }

    private static int?[] IsoDate(string iso) =>
        iso.Split('-').Select(p => int.TryParse(p, out var n) ? (int?)n : null).ToArray();

    private static CalEvent? FindEventInYear(int target, IEnumerable<string> items)
    {
        foreach (var item in items)
        {
            var p = IsoDate(item);
            if (p.Length >= 3 && p[0] == target && p[1] is not null and not 0 && p[2] is not null and not 0)
            {
                return new CalEvent(p[0], p[1], p[2]).InYear(target);
            }
        }

        return null;
    }

    private static (int? Year, int? Month) FindDisabled(int target, IEnumerable<string> items)
    {
        foreach (var item in items)
        {
            var p = IsoDate(item);
            if (p.Length > 0 && target == p[0]) return (p[0], p.Length > 1 ? p[1] : null);
        }

        return (null, null);
    }
}
