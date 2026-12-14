namespace HolidayRules.Tests.Evaluation;

/// <summary>The two editor extensions to date-holidays' language. No reference fixture exists, so dates are hand-checked.</summary>
public class ExtensionTests
{
    private static DateOnly D(string iso) => DateOnly.Parse(iso);

    private static RuleResult Eval(string rule, string from, string to) =>
        RuleEvaluator.Evaluate(rule, D(from), D(to));

    private static string[] Starts(RuleResult r) => r.Occurrences.Select(o => o.Start.ToString("yyyy-MM-dd")).ToArray();

    [Fact]
    public void Every_two_weeks_from_a_thursday()
    {
        var r = Eval("every 2 weeks since 2027-01-07", "2027-01-01", "2027-02-28");
        Assert.Equal(RuleStatus.Ok, r.Status);
        Assert.Equal(["2027-01-07", "2027-01-21", "2027-02-04", "2027-02-18"], Starts(r));
    }

    [Fact]
    public void Every_n_weeks_has_nothing_before_its_start()
    {
        var r = Eval("every 2 weeks since 2027-01-07", "2026-01-01", "2026-12-31");
        Assert.Equal(RuleStatus.Ok, r.Status);
        Assert.Empty(r.Occurrences);
    }

    [Fact]
    public void Every_n_weeks_does_not_duplicate_or_miss_across_a_year_boundary()
    {
        var r = Eval("every 1 weeks since 2026-12-31", "2026-12-20", "2027-01-20");
        Assert.Equal(["2026-12-31", "2027-01-07", "2027-01-14"], Starts(r));
    }

    [Fact]
    public void Every_n_weeks_starting_on_new_years_day_is_reported_once()
    {
        var r = Eval("every 52 weeks since 2027-01-01", "2026-12-01", "2029-01-31");
        Assert.Equal(["2027-01-01", "2027-12-31", "2028-12-29"], Starts(r));
    }

    [Fact]
    public void Every_n_weeks_works_with_a_duration()
    {
        var r = Eval("every 2 weeks since 2027-01-07 P2D", "2027-01-01", "2027-01-31");
        Assert.Equal([(D("2027-01-07"), D("2027-01-08")), (D("2027-01-21"), D("2027-01-22"))],
            r.Occurrences.Select(o => (o.Start, o.End)).ToArray());
    }

    [Fact]
    public void Every_n_weeks_carries_a_time()
    {
        var detailed = RuleEvaluator.EvaluateDetailed(
            "every 2 weeks since 2027-01-07 T10:00 PT2H", D("2027-01-01"), D("2027-01-10")).Occurrences;
        var o = Assert.Single(detailed);
        Assert.Equal(new TimeOnly(10, 0), o.StartTime);
        Assert.Equal(new TimeOnly(12, 0), o.EndTime);
    }

    [Fact]
    public void An_occurrence_started_in_the_previous_year_still_overlaps()
    {
        var r = Eval("every 1 weeks since 2026-12-31 P4D", "2027-01-02", "2027-01-03");
        Assert.Equal([(D("2026-12-31"), D("2027-01-03"))], r.Occurrences.Select(o => (o.Start, o.End)).ToArray());
    }

    [Theory]
    [InlineData("every 0 weeks since 2027-01-07")]
    [InlineData("every 2 weeks since 2027-02-30")]
    [InlineData("0th monday in every month")]
    [InlineData("every 999999999999 weeks since 1990-01-01")]
    [InlineData("every 2000000000 weeks since 1990-01-01")]
    [InlineData("every 520001 weeks since 1990-01-01")]
    public void Nonsense_is_invalid_without_throwing(string rule)
    {
        var r = Eval(rule, "2027-01-01", "2027-12-31");
        Assert.Equal(RuleStatus.Invalid, r.Status);
        Assert.Empty(r.Occurrences);
    }

    [Fact]
    public void Huge_week_counts_are_invalid_with_a_reason()
    {
        var r = Eval("every 999999999999 weeks since 1990-01-01", "2027-01-01", "2027-12-31");
        Assert.Equal(RuleStatus.Invalid, r.Status);
        Assert.False(string.IsNullOrEmpty(r.Reason));
    }

    [Fact]
    public void The_largest_week_count_does_not_throw()
    {
        var r = Eval("every 520000 weeks since 1990-01-01", "2027-01-01", "2027-12-31");
        Assert.Equal(RuleStatus.Ok, r.Status);
        Assert.Empty(r.Occurrences);
    }

    [Fact]
    public void A_huge_weekday_count_gives_nothing_without_throwing()
    {
        var r = Eval("999999999999th friday in every month", "2027-01-01", "2027-12-31");
        Assert.Equal(RuleStatus.Ok, r.Status);
        Assert.Empty(r.Occurrences);
    }

    [Fact]
    public void Last_sunday_of_every_month()
    {
        var r = Eval("last sunday in every month", "2026-12-01", "2027-02-28");
        Assert.Equal(["2026-12-27", "2027-01-31", "2027-02-28"], Starts(r));
    }

    [Fact]
    public void Fifth_friday_skips_months_without_one()
    {
        var r = Eval("5th friday in every month", "2027-01-01", "2027-12-31");
        Assert.Equal(RuleStatus.Ok, r.Status);
        Assert.Equal(["2027-01-29", "2027-04-30", "2027-07-30", "2027-10-29", "2027-12-31"], Starts(r));
    }

    [Fact]
    public void Every_month_works_with_durations()
    {
        var r = Eval("1st monday in every month P2D", "2027-01-01", "2027-03-31");
        Assert.Equal(3, r.Occurrences.Count);
        Assert.Equal(D("2027-01-04"), r.Occurrences[0].Start);
        Assert.All(r.Occurrences, o => Assert.Equal(o.Start.AddDays(1), o.End));
    }

    [Fact]
    public void Every_month_is_complete_at_the_year_boundary()
    {
        // Mondays: 1 Dec 2026 is the first Monday of December; 4 Jan 2027 of January.
        var r = Eval("1st monday in every month", "2026-12-31", "2027-01-05");
        Assert.Equal(["2027-01-04"], Starts(r));
        var wide = Eval("last thursday in every month", "2026-12-01", "2027-01-31");
        Assert.Equal(["2026-12-31", "2027-01-28"], Starts(wide));
    }

    [Fact]
    public void Every_month_carries_a_time()
    {
        var detailed = RuleEvaluator.EvaluateDetailed(
            "2nd tuesday in every month T18:30", D("2027-03-01"), D("2027-03-31")).Occurrences;
        var o = Assert.Single(detailed);
        Assert.Equal(D("2027-03-09"), o.Start);
        Assert.Equal(new TimeOnly(18, 30), o.StartTime);
    }

    [Fact]
    public void The_extensions_have_a_json_shape()
    {
        Assert.Equal(
            """[{"rule":"everyWeeks","weeks":2,"since":"2027-01-07"}]""",
            HolidayRules.Parsing.RuleNodeJson.ToJson(HolidayRules.Parsing.RuleParser.Parse("every 2 weeks since 2027-01-07").Nodes!));
        Assert.Equal(
            """[{"rule":"weekdayEveryMonth","count":-1,"weekday":"sunday"}]""",
            HolidayRules.Parsing.RuleNodeJson.ToJson(HolidayRules.Parsing.RuleParser.Parse("last sunday in every month").Nodes!));
    }
}
