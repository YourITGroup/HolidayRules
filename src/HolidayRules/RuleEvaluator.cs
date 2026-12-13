using HolidayRules.Evaluation;
using HolidayRules.Parsing;

namespace HolidayRules;

/// <summary>Evaluates a single date-holidays rule string.</summary>
public static class RuleEvaluator
{
    /// <summary>
    /// The occurrences of <paramref name="rule"/> that overlap <paramref name="from"/> to <paramref name="to"/>
    /// (inclusive), including ones that started in an earlier year. A rule that cannot be parsed is
    /// <see cref="RuleStatus.Invalid"/>; one that uses an unregistered calendar, or that needs the region's other
    /// holidays ("if is holiday", "bridge"), is <see cref="RuleStatus.Unsupported"/>. Never throws for a rule.
    /// </summary>
    public static RuleResult Evaluate(string rule, DateOnly from, DateOnly to)
    {
        var (status, reason, occurrences) = EvaluateDetailed(rule, from, to);
        return new RuleResult(
            status, reason, occurrences.Select(o => new DateRange(o.Start, o.End)).ToList());
    }

    /// <summary>The evaluation with times and the substitute mark, which the public result does not carry.</summary>
    internal static (RuleStatus Status, string? Reason, IReadOnlyList<EventOccurrence> Occurrences) EvaluateDetailed(
        string rule, DateOnly from, DateOnly to)
    {
        var parsed = RuleParser.Parse(rule);
        if (parsed.Nodes is null || parsed.Error is not null)
        {
            return (RuleStatus.Invalid, parsed.Error ?? "The rule could not be parsed.", []);
        }

        if (parsed.Nodes.Count == 0 || parsed.Nodes[0] is not DateFnNode)
        {
            return (RuleStatus.Invalid, "The rule does not start with a date.", []);
        }

        foreach (var node in parsed.Nodes)
        {
            switch (node)
            {
                case CalendarNode cn when !CalendarRegistry.TryGet(cn.Fn, out _):
                    return (RuleStatus.Unsupported, $"The '{cn.Fn}' calendar is not supported.", []);
                case BridgeNode:
                    return (RuleStatus.Unsupported, "A 'bridge' rule needs the region's other holidays.", []);
                case IfHolidayNode:
                    return (RuleStatus.Unsupported, "An 'if is holiday' rule needs the region's other holidays.", []);
            }
        }

        var dateFn = new DateFn(rule);
        var found = new SortedDictionary<(DateOnly, DateOnly), EventOccurrence>();
        for (var year = Math.Max(1, from.Year - 1); year <= to.Year; year++)
        {
            foreach (var o in dateFn.InYear(year).Get())
            {
                if (o.End >= from && o.Start <= to) found.TryAdd((o.Start, o.End), o);
            }
        }

        return (RuleStatus.Ok, null, found.Values.ToList());
    }
}
