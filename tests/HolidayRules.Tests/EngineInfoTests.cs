namespace HolidayRules.Tests;

public class EngineInfoTests
{
    [Fact]
    public void Reads_schema_one() => Assert.Equal(1, EngineInfo.SupportedSchemaVersion);

    [Fact]
    public void Supported_schema_version_is_a_property_so_it_is_read_at_run_time()
    {
        // A const or static readonly literal field would be baked into consuming assemblies at compile time.
        Assert.Null(typeof(EngineInfo).GetField(nameof(EngineInfo.SupportedSchemaVersion)));
        Assert.NotNull(typeof(EngineInfo).GetProperty(nameof(EngineInfo.SupportedSchemaVersion)));
    }
}
