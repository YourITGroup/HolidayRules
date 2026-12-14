using HolidayRules.Calendars.Chinese.Astronomy;

namespace HolidayRules.Tests.Calendars;

/// <summary>Chinese, Korean and Vietnamese lunisolar dates and solar terms; every expected value is date-holidays' own.</summary>
public class ChineseTests
{
    private static RuleResult InYear(string rule, int year) =>
        RuleEvaluator.Evaluate(rule, new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));

    private static void AssertSingleDay(string rule, int year, DateOnly expected)
    {
        var result = InYear(rule, year);

        Assert.Equal(RuleStatus.Ok, result.Status);
        Assert.Equal([new DateRange(expected, expected)], result.Occurrences.ToArray());
    }

    [Theory]
    [InlineData("chinese 01-0-01", 2027, "2027-02-06")]
    [InlineData("chinese 01-0-01", 2028, "2028-01-26")]
    [InlineData("chinese 01-0-01", 2029, "2029-02-13")]
    [InlineData("chinese 08-0-15", 2026, "2026-09-25")]
    [InlineData("vietnamese 01-0-01", 2027, "2027-02-06")]
    public void Lunisolar_dates(string rule, int year, string date) =>
        AssertSingleDay(rule, year, DateOnly.Parse(date));

    [Fact]
    public void Korean_new_year_follows_seoul_time()
    {
        // The new moon of February 2027 falls at 15:56 UTC on the 6th: 23:56 in Beijing and Hanoi, but 00:56 on the
        // 7th in Seoul. date-holidays (dh.mjs) gives "korean 01-0-01" in 2027 as 2027-02-07.
        AssertSingleDay("korean 01-0-01", 2027, new DateOnly(2027, 2, 7));
    }

    [Fact]
    public void Qingming_is_a_solar_term() =>
        AssertSingleDay("chinese 5-01 solarterm", 2026, new DateOnly(2026, 4, 5));

    [Theory]
    [InlineData(1.0005, 3, 1.0)] // the double is just below 1.0005
    [InlineData(2451545.0625, 3, 2451545.063)] // an exact tie rounds away from zero (Math.Round would give .062)
    [InlineData(2451545.00005, 4, 2451545.0)]
    [InlineData(2460000.123456789, 5, 2460000.12346)]
    [InlineData(-1.5, 0, -2.0)]
    public void ToFixed_rounds_like_javascript(double value, int digits, double expected) =>
        Assert.Equal(expected, JsMath.ToFixed(value, digits)); // node: parseFloat(value.toFixed(digits))

    [Theory]
    [InlineData(2.5, 3.0)]
    [InlineData(-2.5, -2.0)]
    [InlineData(0.49999999999999994, 0.0)]
    public void Round_rounds_half_up_like_javascript(double value, double expected) =>
        Assert.Equal(expected, JsMath.Round(value)); // node: Math.round(value)
}
