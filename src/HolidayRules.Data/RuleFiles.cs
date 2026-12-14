using System.Reflection;

namespace HolidayRules.Data;

/// <summary>The registry's rule files, embedded in this assembly and stamped with the package version.</summary>
public static class RuleFiles
{
    private const string Prefix = "HolidayRules.Data.rules.";

    private static readonly Assembly Self = typeof(RuleFiles).Assembly;

    /// <summary>The registry version the files were stamped with (the package version).</summary>
    public static string Version { get; } =
        Self.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "RuleFilesVersion").Value!;

    /// <summary>
    /// One stream per country rule file, ready for <c>HolidayCatalog.Load</c>, which disposes them. Streams are
    /// opened as the sequence is enumerated, in country code order.
    /// </summary>
    public static IEnumerable<Stream> Open() =>
        Self.GetManifestResourceNames()
            .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(n => Self.GetManifestResourceStream(n)!);
}
