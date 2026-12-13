namespace HolidayRules;

/// <summary>An occurrence of a rule: the first and last day, both inclusive.</summary>
/// <param name="Start">First day.</param>
/// <param name="End">Last day (inclusive); equals <paramref name="Start"/> for a one-day holiday.</param>
public readonly record struct DateRange(DateOnly Start, DateOnly End);
