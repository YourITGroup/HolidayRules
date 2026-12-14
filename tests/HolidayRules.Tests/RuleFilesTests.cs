using System.Text.Json;
using System.Text.RegularExpressions;

namespace HolidayRules.Tests;

/// <summary>Where the repository's own files are, found by walking up from the test assembly to the solution file.</summary>
internal static class RepoPaths
{
    public static string Root { get; } = FindRoot();

    public static string Rules => Path.Combine(Root, "rules");

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "HolidayRules.sln"))) return dir.FullName;
        }
        throw new InvalidOperationException("HolidayRules.sln not found above " + AppContext.BaseDirectory);
    }
}

/// <summary>Checks on the imported <c>rules/*.json</c> files themselves.</summary>
public sealed partial class RuleFilesTests
{
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex IdPattern();

    private static string[] RuleFiles() => Directory.GetFiles(RepoPaths.Rules, "*.json");

    [Fact]
    public void Every_rule_file_loads()
    {
        var catalog = HolidayCatalog.Load(RuleFiles().Select(File.OpenRead));

        // date-holidays rejects the rules whose ast is null in parse.json too, so those may be InvalidRule.
        var unparsable = UnparsableRules();
        var tolerated = catalog.Problems
            .Where(p => p.Kind == CatalogProblemKind.InvalidRule && p.Rule is not null && unparsable.Contains(p.Rule))
            .ToList();
        var failures = catalog.Problems
            .Where(p => p.Kind is CatalogProblemKind.InvalidFile or CatalogProblemKind.NewerSchema
                or CatalogProblemKind.InvalidRule)
            .Except(tolerated)
            .ToList();

        Assert.True(failures.Count == 0, "Problems:\n" + string.Join("\n", failures.Take(50)));
        Assert.True(catalog.HasRegion("AU/VIC"));
        Assert.True(catalog.HasRegion("DE/BY/A"));
    }

    [Fact]
    public void Ids_are_unique_slugs_per_resolved_region()
    {
        var errors = new List<string>();
        foreach (var file in RuleFiles())
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            Walk(doc.RootElement, doc.RootElement.GetProperty("code").GetString()!, new(), errors);
        }
        Assert.True(errors.Count == 0, string.Join("\n", errors.Take(50)));
    }

    // Data.js' resolution for ids and English names: a state's entry overrides members of the inherited entry.
    private static void Walk(JsonElement node, string path, Dictionary<string, (string? Id, string? Name)> inherited, List<string> errors)
    {
        var days = new Dictionary<string, (string? Id, string? Name)>(inherited);
        if (node.TryGetProperty("days", out var own))
        {
            foreach (var day in own.EnumerateObject())
            {
                if (day.Value.ValueKind != JsonValueKind.Object) { days.Remove(day.Name); continue; }
                days.TryGetValue(day.Name, out var before);
                var id = day.Value.TryGetProperty("id", out var i) ? i.GetString() : before.Id;
                var name = before.Name;
                if (day.Value.TryGetProperty("name", out var names) && names.EnumerateObject().FirstOrDefault() is { Value.ValueKind: JsonValueKind.String })
                {
                    name = names.TryGetProperty("en", out var en) ? en.GetString() : names.EnumerateObject().First().Value.GetString();
                }
                days[day.Name] = (id, name);
            }
        }

        var byId = new Dictionary<string, string>();
        foreach (var (rule, (id, name)) in days)
        {
            if (id is null) { errors.Add($"{path}: '{rule}' has no id"); continue; }
            if (!IdPattern().IsMatch(id)) errors.Add($"{path}: id '{id}' is not a slug");
            if (id.EndsWith("-substitute", StringComparison.Ordinal)) errors.Add($"{path}: id '{id}' ends in -substitute");
            if (byId.TryGetValue(id, out var other) && other != name)
                errors.Add($"{path}: id '{id}' is used for '{other}' and '{name}'");
            byId.TryAdd(id, name ?? "");
        }

        foreach (var group in new[] { "states", "regions" })
        {
            if (!node.TryGetProperty(group, out var children)) continue;
            foreach (var child in children.EnumerateObject())
                Walk(child.Value, path + "/" + child.Name, days, errors);
        }
    }

    [Fact]
    public void Victoria_2026_has_its_known_holidays()
    {
        var catalog = HolidayCatalog.Load(RuleFiles().Select(File.OpenRead));
        var holidays = catalog.Holidays("AU/VIC", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), ["en"]);

        void Has(string id, string date, bool substitute = false) =>
            Assert.Contains(holidays, h => h.Id == id && h.Start == DateOnly.Parse(date) && h.Substitute == substitute);

        Has("christmas-day", "2026-12-25");
        Has("boxing-day", "2026-12-26");
        Has("boxing-day-substitute", "2026-12-28", substitute: true);
        Has("labour-day", "2026-03-09");
        Has("melbourne-cup", "2026-11-03");
    }

    private static HashSet<string> UnparsableRules()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Fixture.Path("parse.json")));
        return doc.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("ast").ValueKind == JsonValueKind.Null)
            .Select(e => e.GetProperty("rule").GetString()!)
            .ToHashSet(StringComparer.Ordinal);
    }
}
