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
        var (status, reason) = RuleCheck.Check(parsed, inRegion: false);
        if (status != RuleStatus.Ok) return (status, reason, []);

        var dateFn = new DateFn(rule, parsed.Nodes!);
        var found = new SortedDictionary<(DateOnly, DateOnly), EventOccurrence>();
        for (var year = Math.Max(1, from.Year - 1); year <= to.Year; year++)
        {
            foreach (var o in dateFn.InYear(year).Get())
            {
                if (o.End < from || o.Start > to) continue;
                // Keep the first, unless a later one with the same dates is the substitute: never lose the flag.
                if (!found.TryAdd((o.Start, o.End), o) && o.Substitute) found[(o.Start, o.End)] = o;
            }
        }

        return (RuleStatus.Ok, null, found.Values.ToList());
    }
}
