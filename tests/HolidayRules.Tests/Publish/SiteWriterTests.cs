using System.Text.Json;
using HolidayRules.Publish;

namespace HolidayRules.Tests.Publish;

/// <summary>Writes the real registry once (as of 2026-12-14) and checks the site layout.</summary>
public sealed class SiteWriterFixture : IDisposable
{
    public string Dir { get; } = Path.Combine(Path.GetTempPath(), "holidayrules-site-" + Guid.NewGuid().ToString("N"));

    public SiteWriterFixture() =>
        SiteWriter.Write(RepoPaths.Rules, Dir, "2026.12.14.1-preview", new DateOnly(2026, 12, 14));

    public JsonDocument Read(string relative) => JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, relative)));

    public void Dispose() => Directory.Delete(Dir, recursive: true);
}

public sealed class SiteWriterTests(SiteWriterFixture site) : IClassFixture<SiteWriterFixture>
{
    [Fact]
    public void Dates_window_runs_from_last_year_to_five_years_ahead()
    {
        using var doc = site.Read("dates/AU/VIC.json");
        Assert.Equal("2025-01-01", doc.RootElement.GetProperty("from").GetString());
        Assert.Equal("2031-12-31", doc.RootElement.GetProperty("to").GetString());
        Assert.Equal("AU/VIC", doc.RootElement.GetProperty("region").GetString());
        Assert.Equal(1, doc.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("2026.12.14.1-preview", doc.RootElement.GetProperty("version").GetString());
        Assert.NotEmpty(doc.RootElement.GetProperty("holidays").EnumerateArray());
    }

    [Fact]
    public void Writes_a_dates_file_per_region_path()
    {
        foreach (var path in new[] { "dates/AU.json", "dates/AU/VIC.json", "dates/DE/BY/A.json", "schema/rule-file.schema.json" })
            Assert.True(File.Exists(Path.Combine(site.Dir, path)), path);
    }

    [Fact]
    public void Index_lists_every_country_with_nested_regions()
    {
        using var doc = site.Read("index.json");
        var root = doc.RootElement;
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("2026.12.14.1-preview", root.GetProperty("version").GetString());
        Assert.Equal("2026-12-14T00:00:00Z", root.GetProperty("generated").GetString());

        var countries = root.GetProperty("countries").EnumerateArray().ToList();
        Assert.Equal(Directory.GetFiles(RepoPaths.Rules, "*.json").Length, countries.Count);

        var au = countries.Single(c => c.GetProperty("code").GetString() == "AU");
        Assert.Equal("Australia", au.GetProperty("names").GetProperty("en").GetString());
        Assert.Contains("en", au.GetProperty("langs").EnumerateArray().Select(l => l.GetString()));
        var vic = au.GetProperty("regions").EnumerateArray().Single(r => r.GetProperty("code").GetString() == "AU/VIC");
        Assert.Empty(vic.GetProperty("regions").EnumerateArray());

        var de = countries.Single(c => c.GetProperty("code").GetString() == "DE");
        var by = de.GetProperty("regions").EnumerateArray().Single(r => r.GetProperty("code").GetString() == "DE/BY");
        Assert.Contains("DE/BY/A", by.GetProperty("regions").EnumerateArray().Select(r => r.GetProperty("code").GetString()));
    }

    [Fact]
    public void Stamps_the_version_into_rule_files()
    {
        using var doc = site.Read("rules/AU.json");
        Assert.Equal("2026.12.14.1-preview", doc.RootElement.GetProperty("version").GetString());
        Assert.Equal("AU", doc.RootElement.GetProperty("code").GetString());

        // The repository's own file stays unstamped.
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.Rules, "AU.json")));
        Assert.False(source.RootElement.TryGetProperty("version", out _));

        // The stamped file is still a loadable rule file.
        var catalog = HolidayCatalog.Load(Directory.GetFiles(Path.Combine(site.Dir, "rules")).Select(File.OpenRead));
        Assert.True(catalog.HasRegion("AU/VIC"));
        Assert.DoesNotContain(catalog.Problems, p => p.Kind == CatalogProblemKind.InvalidFile);
    }

    [Fact]
    public void Dates_files_carry_every_name_language()
    {
        using var doc = site.Read("dates/CH.json");
        var holiday = doc.RootElement.GetProperty("holidays").EnumerateArray()
            .First(h => h.GetProperty("id").GetString() == "christmas-day");
        var langs = holiday.GetProperty("name").EnumerateObject().Select(p => p.Name).ToList();
        Assert.Contains("en", langs);
        Assert.Contains("de", langs);
        Assert.Contains("fr", langs);
        Assert.Equal("public", holiday.GetProperty("type").GetString());
        Assert.False(holiday.GetProperty("substitute").GetBoolean());
    }
}
