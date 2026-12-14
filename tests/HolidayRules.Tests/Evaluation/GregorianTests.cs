namespace HolidayRules.Tests.Evaluation;

public class GregorianTests
{
    private static RuleResult InYear(string rule, int year) =>
        RuleEvaluator.Evaluate(rule, new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));

    [Theory]
    [InlineData("12-25", "2026-12-25", "2026-12-25")]
    [InlineData("1st monday in October", "2026-10-05", "2026-10-05")]
    [InlineData("2nd monday in March", "2027-03-08", "2027-03-08")]
    [InlineData("1st tuesday in November", "2026-11-03", "2026-11-03")]
    [InlineData("1st friday before October", "2026-09-25", "2026-09-25")]
    [InlineData("12-26 and if saturday then next monday if sunday then next tuesday", "2026-12-26", "2026-12-26")]
    [InlineData("2026-04-03 P17D", "2026-04-03", "2026-04-19")]
    public void Gregorian_rules(string rule, string start, string end)
    {
        var year = DateOnly.Parse(start).Year;
        var result = InYear(rule, year);

        Assert.Equal(RuleStatus.Ok, result.Status);
        Assert.Null(result.Reason);
        var first = result.Occurrences[0];
        Assert.Equal(DateOnly.Parse(start), first.Start);
        Assert.Equal(DateOnly.Parse(end), first.End);
    }

    [Fact]
    public void Boxing_day_2026_has_a_monday_substitute()
    {
        // 26 Dec 2026 is a Saturday.
        const string rule = "12-26 and if saturday then next monday if sunday then next tuesday";
        var result = InYear(rule, 2026);

        Assert.Equal(
            [new DateOnly(2026, 12, 26), new DateOnly(2026, 12, 28)],
            result.Occurrences.Select(o => o.Start).ToArray());

        var detailed = RuleEvaluator.EvaluateDetailed(
            rule, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)).Occurrences;
        Assert.False(detailed.Single(o => o.Start.Day == 26).Substitute);
        Assert.True(detailed.Single(o => o.Start.Day == 28).Substitute);
    }

    [Fact]
    public void Year_conditions()
    {
        Assert.Single(InYear("1st sunday in October in even years", 2026).Occurrences);
        Assert.Empty(InYear("1st sunday in October in even years", 2027).Occurrences);

        var since = RuleEvaluator.Evaluate("02-20 since 2024 and prior to 2025", new DateOnly(2020, 1, 1), new DateOnly(2030, 12, 31));
        Assert.Equal([new DateOnly(2024, 2, 20)], since.Occurrences.Select(o => o.Start).ToArray());
    }

    [Fact]
    public void Times_are_kept()
    {
        var result = RuleEvaluator.EvaluateDetailed("12-24 14:00", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        var occurrence = Assert.Single(result.Occurrences);
        Assert.Equal(new DateOnly(2026, 12, 24), occurrence.Start);
        Assert.Equal(new DateOnly(2026, 12, 24), occurrence.End);
        Assert.Equal(new TimeOnly(14, 0), occurrence.StartTime);
        Assert.Null(occurrence.EndTime);
    }

    [Fact]
    public void A_holiday_that_began_in_the_previous_year_overlaps_the_window()
    {
        var result = RuleEvaluator.Evaluate("12-30 P4D", new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31));

        var occurrence = Assert.Single(result.Occurrences);
        Assert.Equal(new DateRange(new DateOnly(2026, 12, 30), new DateOnly(2027, 1, 2)), occurrence);
    }

    [Fact]
    public void A_leap_day_in_a_non_leap_year_falls_on_1_March_as_in_date_holidays()
    {
        // date-holidays normalises 02-29 to 03-01 in a non-leap year; the reference test checks the port agrees.
        var result = InYear("02-29", 2027);
        Assert.Equal(new DateOnly(2027, 3, 1), Assert.Single(result.Occurrences).Start);
    }

    [Fact]
    public void An_unregistered_calendar_is_unsupported_and_names_the_calendar()
    {
        var result = RuleEvaluator.Evaluate("march equinox", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        Assert.Equal(RuleStatus.Unsupported, result.Status);
        Assert.Contains("equinox", result.Reason);
        Assert.Empty(result.Occurrences);
    }

    [Theory]
    [InlineData("if is holiday then next monday")]
    [InlineData("12-25 if is holiday then next monday")]
    [InlineData("12-25 is holiday")]
    public void Rules_that_need_other_holidays_do_not_throw(string rule)
    {
        var result = RuleEvaluator.Evaluate(rule, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        Assert.NotEqual(RuleStatus.Ok, result.Status);
        Assert.False(string.IsNullOrEmpty(result.Reason));
    }

    [Fact]
    public void Rubbish_is_invalid_not_an_exception()
    {
        var result = RuleEvaluator.Evaluate("whenever we feel like it", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        Assert.Equal(RuleStatus.Invalid, result.Status);
        Assert.NotNull(result.Reason);
    }
}
