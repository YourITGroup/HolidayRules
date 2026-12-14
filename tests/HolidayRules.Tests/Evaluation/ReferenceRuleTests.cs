using HolidayRules.Parsing;

namespace HolidayRules.Tests.Evaluation;

/// <summary>
/// Every rule date-holidays evaluates for 2000-2050 (tools/reference/dh.mjs rules), compared with this engine: Gregorian
/// and the Easter, Julian, Hijri, Hebrew, Jalaali, Chinese, Korean and Vietnamese calendars (bengali-revised, tibetan
/// and equinox are unsupported in 1.0, so their rules are left out).
/// </summary>
public class ReferenceRuleTests
{
    private const string FixtureName = "rules-2000-2050.json";

    /// <summary>
    /// True when every date in the rule is on a calendar the engine evaluates and it needs no other holidays. (dh.mjs only drops rules that
    /// say "if is holiday" or "bridge", so variants such as "if is observance holiday" arrive here; they are Task 7's.)
    /// </summary>
    private static bool IsEvaluated(string rule)
    {
        var parsed = RuleParser.Parse(rule);
        return parsed.Nodes is not null
            && parsed.Nodes.All(n => n switch
            {
                CalendarNode c => Supported.Contains(c.Fn),
                IfHolidayNode or BridgeNode => false,
                _ => true
            });
    }

    private static readonly HashSet<string> Supported =
        ["easter", "julian", "islamic", "hebrew", "jalaali", "chinese", "korean", "vietnamese"];

    public static TheoryData<string, string> Cases()
    {
        var data = new TheoryData<string, string>();
        foreach (var (rule, occurrences) in Fixture.LoadRules(FixtureName))
        {
            if (IsEvaluated(rule)) data.Add(rule, string.Join(';', occurrences));
        }

        return data;
    }

    [Theory, MemberData(nameof(Cases))]
    public void Evaluates_like_date_holidays(string rule, string expected)
    {
        var result = RuleEvaluator.Evaluate(rule, new DateOnly(2000, 1, 1), new DateOnly(2050, 12, 31));

        Assert.Equal(RuleStatus.Ok, result.Status);
        // date-holidays collects the occurrences that start in each of 2000..2050, so one that began in
        // December 1999 and runs into 2000 is not in the reference.
        var actual = result.Occurrences
            .Where(o => o.Start.Year is >= 2000 and <= 2050)
            .Select(o => $"{o.Start:yyyy-MM-dd}/{o.End:yyyy-MM-dd}");
        Assert.Equal(expected, string.Join(';', actual));
    }

    [Fact]
    public void The_filter_keeps_a_useful_share_of_the_reference()
    {
        var all = Fixture.LoadRules(FixtureName);
        var kept = all.Count(r => IsEvaluated(r.Rule));

        Assert.True(kept > 500, $"only {kept} of {all.Count} reference rules are Gregorian");
    }
}
