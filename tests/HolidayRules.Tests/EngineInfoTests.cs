namespace HolidayRules.Tests;

public class EngineInfoTests
{
    [Fact]
    public void Reads_schema_one() => Assert.Equal(1, EngineInfo.SupportedSchemaVersion);
}
