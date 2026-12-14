namespace HolidayRules;

/// <summary>Facts about what this build of the engine can read.</summary>
public static class EngineInfo
{
    /// <summary>The rule-file schema version this engine reads.</summary>
    public static int SupportedSchemaVersion { get; } = 1;
}
