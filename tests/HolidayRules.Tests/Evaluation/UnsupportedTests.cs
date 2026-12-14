namespace HolidayRules.Tests.Evaluation;

public class UnsupportedTests
{
    [Theory]
    [InlineData("bengali-revised 1-1", "bengali-revised")]
    [InlineData("march equinox", "equinox")]
    [InlineData("tibetan 1-0-1", "tibetan")]
    public void Unsupported_calendars_are_reported(string rule, string reasonContains)
    {
        var r = RuleEvaluator.Evaluate(rule, new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31));

        Assert.Equal(RuleStatus.Unsupported, r.Status);
        Assert.Contains(reasonContains, r.Reason);
        Assert.Empty(r.Occurrences);
    }
}
