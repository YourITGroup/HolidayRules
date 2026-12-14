using HolidayRules.Evaluation;

namespace HolidayRules.Tests.Calendars;

public class EasterTests
{
    private static RuleResult InYear(string rule, int year) =>
        RuleEvaluator.Evaluate(rule, new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));

    [Theory]
    [InlineData("easter", "2027-03-28")]
    [InlineData("easter -2", "2027-03-26")]
    [InlineData("easter 49", "2027-05-16")]
    [InlineData("orthodox", "2027-05-02")]
    [InlineData("julian 12-25", "2027-01-07")]
    public void Easter_and_julian(string rule, string date)
    {
        var expected = DateOnly.Parse(date);
        var result = InYear(rule, expected.Year);

        Assert.Equal(RuleStatus.Ok, result.Status);
        Assert.Equal([new DateRange(expected, expected)], result.Occurrences.ToArray());
    }

    [Fact]
    public void A_julian_year_names_the_julian_year_not_the_gregorian_one()
    {
        // Julian 25 December 2026 is Gregorian 7 January 2027, as in date-holidays.
        Assert.Equal(new DateOnly(2027, 1, 7), InYear("julian 2026-12-25", 2027).Occurrences.Single().Start);
        Assert.Empty(InYear("julian 2027-12-25", 2027).Occurrences);
    }

    [Fact]
    public void The_registry_has_no_duplicate_fn_names()
    {
        var names = CalendarRegistry.Calendars.SelectMany(c => c.FnNames).ToArray();

        Assert.Equal(names.Length, names.Distinct().Count());
        Assert.Superset(new HashSet<string> { "easter", "julian", "islamic", "hebrew", "jalaali", "chinese", "korean", "vietnamese" }, names.ToHashSet());
    }
}
