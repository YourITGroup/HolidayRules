using HolidayRules.Parsing;

namespace HolidayRules.Tests.Parsing;

public class RuleParserTests
{
    public static TheoryData<string, string?> Cases() => Fixture.LoadParse("parse.json");

    [Theory, MemberData(nameof(Cases))]
    public void Parses_like_date_holidays(string rule, string? expectedAst)
    {
        var result = RuleParser.Parse(rule);
        if (expectedAst is null) Assert.NotNull(result.Error);
        else
        {
            Assert.Null(result.Error);
            JsonAssert.Equal(expectedAst, RuleNodeJson.ToJson(result.Nodes!));
        }
    }

    [Theory]
    [InlineData("every 2 weeks since 2027-01-07", Skip = "Task 6")]
    [InlineData("last sunday in every month", Skip = "Task 6")]
    public void Parses_the_editor_extensions(string rule) => Assert.Null(RuleParser.Parse(rule).Error);

    [Fact]
    public void Reports_rubbish_without_throwing() => Assert.NotNull(RuleParser.Parse("whenever we feel like it").Error);
}
