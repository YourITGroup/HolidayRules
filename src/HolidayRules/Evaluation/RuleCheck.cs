using HolidayRules.Parsing;

namespace HolidayRules.Evaluation;

/// <summary>
/// The checks that keep <see cref="DateFn.InYear"/> from throwing: a rule must parse, start with a date and use only
/// registered calendars. Every caller that evaluates a rule checks it here first.
/// </summary>
internal static class RuleCheck
{
    /// <summary>
    /// Whether <paramref name="parsed"/> can be evaluated. With <paramref name="inRegion"/> false (a rule on its own),
    /// rules that need a region's other holidays (<c>bridge</c>, <c>if is holiday</c>) are unsupported.
    /// </summary>
    public static (RuleStatus Status, string? Reason) Check(ParseResult parsed, bool inRegion)
    {
        if (parsed.Nodes is null || parsed.Error is not null)
        {
            return (RuleStatus.Invalid, parsed.Error ?? "The rule could not be parsed.");
        }

        if (parsed.Nodes.Count == 0 || parsed.Nodes[0] is not DateFnNode)
        {
            return (RuleStatus.Invalid, "The rule does not start with a date.");
        }

        foreach (var node in parsed.Nodes)
        {
            switch (node)
            {
                case CalendarNode cn when !CalendarRegistry.TryGet(cn.Fn, out _):
                    return (RuleStatus.Unsupported, $"The '{cn.Fn}' calendar is not supported.");
                case BridgeNode when !inRegion:
                    return (RuleStatus.Unsupported, "A 'bridge' rule needs the region's other holidays.");
                case IfHolidayNode when !inRegion:
                    return (RuleStatus.Unsupported, "An 'if is holiday' rule needs the region's other holidays.");
            }
        }

        return (RuleStatus.Ok, null);
    }
}
