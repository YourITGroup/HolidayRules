namespace HolidayRules;

/// <summary>Whether a rule could be evaluated.</summary>
public enum RuleStatus
{
    /// <summary>The rule was evaluated.</summary>
    Ok,

    /// <summary>The rule is valid but uses something this engine does not evaluate (or needs other holidays).</summary>
    Unsupported,

    /// <summary>The rule could not be parsed.</summary>
    Invalid,
}

/// <summary>The outcome of <see cref="RuleEvaluator.Evaluate"/>.</summary>
/// <param name="Status">Whether the rule was evaluated.</param>
/// <param name="Reason">Why it was not, or null when <see cref="RuleStatus.Ok"/>.</param>
/// <param name="Occurrences">Occurrences overlapping the requested range, in date order.</param>
public sealed record RuleResult(RuleStatus Status, string? Reason, IReadOnlyList<DateRange> Occurrences);
