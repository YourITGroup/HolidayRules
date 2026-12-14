using HolidayRules.Data;

namespace HolidayRules.Tests.Packaging;

public sealed class DataPackageTests
{
    [Fact]
    public void Data_package_files_load_cleanly()
    {
        var count = RuleFiles.Open().Count();
        Assert.Equal(Directory.GetFiles(RepoPaths.Rules, "*.json").Length, count);

        var catalog = HolidayCatalog.Load(RuleFiles.Open());

        var failures = catalog.Problems
            .Where(p => p.Kind is CatalogProblemKind.InvalidFile or CatalogProblemKind.NewerSchema
                or CatalogProblemKind.InvalidRule)
            .ToList();
        Assert.True(failures.Count == 0, "Problems:\n" + string.Join("\n", failures.Take(50)));
        Assert.True(catalog.HasRegion("AU/VIC"));
        Assert.False(string.IsNullOrEmpty(RuleFiles.Version));

        using var first = RuleFiles.Open().First();
        using var doc = System.Text.Json.JsonDocument.Parse(first);
        Assert.Equal(RuleFiles.Version, doc.RootElement.GetProperty("version").GetString());
    }
}
