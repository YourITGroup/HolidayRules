namespace HolidayRules.Tests.Calendars;

public class TableCalendarTests
{
    private static RuleResult InYear(string rule, int year) =>
        RuleEvaluator.Evaluate(rule, new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));

    [Theory]
    [InlineData("1 Tishrei", "2025-09-23")]
    [InlineData("10 Tishrei", "2025-10-02")]
    [InlineData("1 Farvardin", "2025-03-21")]
    [InlineData("1 Shawwal", "2025-03-30")]
    [InlineData("1 Shawwal 1446", "2025-03-30")]
    [InlineData("1 Farvardin 1404", "2025-03-21")]
    public void Table_and_jalaali_calendars(string rule, string date)
    {
        var expected = DateOnly.Parse(date);
        var result = InYear(rule, expected.Year);

        Assert.Equal(RuleStatus.Ok, result.Status);
        // The main day, never the eve (the plugin's offsetMinutes only places the eve).
        Assert.Equal([new DateRange(expected, expected)], result.Occurrences.ToArray());
    }

    [Fact]
    public void An_islamic_date_can_fall_twice_in_one_gregorian_year()
    {
        Assert.Equal(
            [new DateOnly(2025, 6, 26)],
            InYear("1 Muharram", 2025).Occurrences.Select(o => o.Start).ToArray());
        // 2008 holds 1 Muharram 1429 (10 Jan) and 1 Muharram 1430 (29 Dec).
        Assert.Equal(
            [new DateOnly(2008, 1, 10), new DateOnly(2008, 12, 29)],
            InYear("1 Muharram", 2008).Occurrences.Select(o => o.Start).ToArray());
    }

    [Theory]
    [InlineData("1 Shawwal", 2078)]
    [InlineData("10 Tishrei", 1967)]
    [InlineData("10 Tishrei", 2101)]
    public void Outside_the_table_gives_nothing(string rule, int year)
    {
        var result = InYear(rule, year);

        Assert.Equal(RuleStatus.Ok, result.Status);
        Assert.Empty(result.Occurrences);
    }

    [Fact]
    public void An_eve_is_reported_on_the_main_day_without_times()
    {
        var occurrence = RuleEvaluator.EvaluateDetailed(
            "10 Tishrei", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)).Occurrences.Single();

        Assert.Equal(new DateOnly(2025, 10, 2), occurrence.Start);
        Assert.Equal(new DateOnly(2025, 10, 2), occurrence.End);
        Assert.Null(occurrence.StartTime);
        Assert.Null(occurrence.EndTime);
    }

    [Fact]
    public void A_duration_counts_from_the_eve_as_in_date_holidays()
    {
        // 1 Shawwal 1446 is 2025-03-30; the eve starts 18:00 the day before, so 78 hours end on 2025-04-01.
        var result = InYear("1 Shawwal PT78H", 2025);

        Assert.Equal(
            [new DateRange(new DateOnly(2025, 3, 30), new DateOnly(2025, 4, 1))],
            result.Occurrences.ToArray());
    }
}
