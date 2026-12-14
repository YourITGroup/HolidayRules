using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace HolidayRules.Publish;

/// <summary>
/// Writes the GitHub Pages site: <c>index.json</c>, version-stamped <c>rules/&lt;CC&gt;.json</c>, one
/// <c>dates/&lt;path&gt;.json</c> per country and region path, and the rule file schema.
/// </summary>
public static class SiteWriter
{
    private const int SchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Writes the site for the rule files in <paramref name="rulesDir"/> into <paramref name="outDir"/>.</summary>
    /// <param name="rulesDir">The directory of <c>&lt;CC&gt;.json</c> rule files; <c>../schema/rule-file.schema.json</c> is copied too.</param>
    /// <param name="outDir">Created if missing; existing files of the same name are overwritten.</param>
    /// <param name="version">The registry version, stamped into every file.</param>
    /// <param name="today">The publish date. Dates files run from 1 January last year to 31 December five years ahead,
    /// and <c>generated</c> in the index is midnight UTC of this date, so the same inputs give the same output.</param>
    public static void Write(string rulesDir, string outDir, string version, DateOnly today)
    {
        var files = Directory.GetFiles(rulesDir, "*.json").Order(StringComparer.Ordinal).ToList();
        var catalog = HolidayCatalog.Load(files.Select(File.OpenRead));
        var from = new DateOnly(today.Year - 1, 1, 1);
        var to = new DateOnly(today.Year + 5, 12, 31);

        var countries = new JsonArray();
        foreach (var file in files)
        {
            var rule = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            var code = rule["code"]!.GetValue<string>();
            countries.Add(IndexEntry(rule, code, isCountry: true));
            Save(Path.Combine(outDir, "rules", code + ".json"), Stamp(rule, version));
        }

        Save(Path.Combine(outDir, "index.json"), new JsonObject
        {
            ["schemaVersion"] = SchemaVersion,
            ["version"] = version,
            ["generated"] = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
            ["countries"] = countries,
        });

        foreach (var path in AllPaths(catalog, null))
        {
            var holidays = new JsonArray();
            foreach (var h in catalog.Holidays(path, from, to, ["en"]))
            {
                var names = new JsonObject();
                foreach (var (lang, name) in h.Names) names[lang] = name;
                holidays.Add(new JsonObject
                {
                    ["id"] = h.Id,
                    ["name"] = names,
                    ["start"] = h.Start.ToString("yyyy-MM-dd"),
                    ["end"] = h.End.ToString("yyyy-MM-dd"),
                    ["type"] = h.Type.ToString().ToLowerInvariant(),
                    ["substitute"] = h.Substitute,
                });
            }

            Save(Path.Combine(outDir, "dates", path + ".json"), new JsonObject
            {
                ["schemaVersion"] = SchemaVersion,
                ["version"] = version,
                ["region"] = path,
                ["from"] = from.ToString("yyyy-MM-dd"),
                ["to"] = to.ToString("yyyy-MM-dd"),
                ["holidays"] = holidays,
            });
        }

        var schema = Path.Combine(rulesDir, "..", "schema", "rule-file.schema.json");
        Directory.CreateDirectory(Path.Combine(outDir, "schema"));
        File.Copy(schema, Path.Combine(outDir, "schema", "rule-file.schema.json"), overwrite: true);
    }

    private static IEnumerable<string> AllPaths(HolidayCatalog catalog, string? parent)
    {
        foreach (var region in catalog.Regions(parent, ["en"]))
        {
            yield return region.Path;
            foreach (var child in AllPaths(catalog, region.Path)) yield return child;
        }
    }

    /// <summary>The rule file with <c>version</c> placed straight after <c>schemaVersion</c>.</summary>
    private static JsonObject Stamp(JsonObject rule, string version)
    {
        var stamped = new JsonObject();
        foreach (var (key, value) in rule.ToList())
        {
            if (key == "version") continue;
            rule.Remove(key);
            stamped[key] = value;
            if (key == "schemaVersion") stamped["version"] = version;
        }
        if (!stamped.ContainsKey("version")) stamped["version"] = version;
        return stamped;
    }

    private static JsonObject IndexEntry(JsonObject node, string code, bool isCountry)
    {
        var entry = new JsonObject
        {
            ["code"] = code,
            ["names"] = node["names"]!.DeepClone(),
        };
        if (isCountry) entry["langs"] = node["langs"]?.DeepClone() ?? new JsonArray();
        entry["regions"] = Children(node, parentPath: code);
        return entry;
    }

    /// <summary>States and regions below <paramref name="node"/>, each coded with its full path.</summary>
    private static JsonArray Children(JsonObject node, string parentPath)
    {
        var result = new JsonArray();
        foreach (var key in new[] { "states", "regions" })
        {
            if (node[key] is not JsonObject children) continue;
            foreach (var (code, child) in children)
            {
                var path = parentPath + "/" + code;
                result.Add(IndexEntry(child!.AsObject(), path, isCountry: false));
            }
        }
        return result;
    }

    private static void Save(string path, JsonNode node)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, node.ToJsonString(JsonOptions));
    }
}
