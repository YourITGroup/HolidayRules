using System.Globalization;
using System.Text.Json;

namespace HolidayRules.Files;

/// <summary>The outcome of <see cref="RuleFileReader.Read"/>.</summary>
/// <param name="File">The file, or null when it could not be used.</param>
/// <param name="Code">The country code when it could be read, even if the file could not be used.</param>
/// <param name="ProblemKind"><see cref="CatalogProblemKind.NewerSchema"/> or <see cref="CatalogProblemKind.InvalidFile"/> when <paramref name="File"/> is null.</param>
/// <param name="Problem">Why the file could not be used.</param>
internal sealed record RuleFileReadResult(RuleFile? File, string? Code, CatalogProblemKind? ProblemKind, string? Problem);

/// <summary>Reads a rule file's JSON into a <see cref="RuleFile"/>. Never throws for bad content.</summary>
internal static class RuleFileReader
{
    public static RuleFileReadResult Read(string json)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException e)
        {
            return Invalid(null, $"The file is not valid JSON: {e.Message}");
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return Invalid(null, "The file is not a JSON object.");

            var code = root.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;

            if (!root.TryGetProperty("schemaVersion", out var sv) || sv.ValueKind != JsonValueKind.Number
                || !sv.TryGetInt32(out var schemaVersion) || schemaVersion < 1)
            {
                return Invalid(code, "The file has no schemaVersion (a positive integer).");
            }

            if (schemaVersion > EngineInfo.SupportedSchemaVersion)
            {
                return new RuleFileReadResult(null, code, CatalogProblemKind.NewerSchema,
                    $"The file has schemaVersion {schemaVersion}; this engine reads {EngineInfo.SupportedSchemaVersion}.");
            }

            if (!IsCode(code)) return Invalid(code, "The file has no country code (a non-empty string without '/').");

            return new RuleFileReadResult(new RuleFile(schemaVersion, ReadRegion(code!, root)), code, null, null);
        }
    }

    private static RuleFileReadResult Invalid(string? code, string reason) =>
        new(null, code, CatalogProblemKind.InvalidFile, reason);

    private static bool IsCode(string? code) => !string.IsNullOrWhiteSpace(code) && !code.Contains('/');

    private static RuleFileRegion ReadRegion(string code, JsonElement element)
    {
        var errors = new List<string>();
        var children = new List<RuleFileRegion>();
        foreach (var group in new[] { "states", "regions" })
        {
            if (!element.TryGetProperty(group, out var map) || map.ValueKind == JsonValueKind.Null) continue;
            if (map.ValueKind != JsonValueKind.Object)
            {
                errors.Add($"'{group}' is not an object.");
                continue;
            }

            foreach (var child in map.EnumerateObject())
            {
                if (child.Value.ValueKind != JsonValueKind.Object)
                {
                    errors.Add($"'{child.Name}' in '{group}' is not an object.");
                }
                else if (!IsCode(child.Name))
                {
                    errors.Add($"'{child.Name}' in '{group}' is not a usable code.");
                }
                else
                {
                    children.Add(ReadRegion(child.Name, child.Value));
                }
            }
        }

        var days = new List<KeyValuePair<string, RuleFileDay?>>();
        if (element.TryGetProperty("days", out var daysElement) && daysElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var day in daysElement.EnumerateObject())
            {
                days.Add(new(day.Name, day.Value.ValueKind == JsonValueKind.False ? null : ReadDay(day.Value)));
            }
        }
        else if (element.TryGetProperty("days", out daysElement) && daysElement.ValueKind != JsonValueKind.Null)
        {
            errors.Add("'days' is not an object.");
        }

        var langs = element.TryGetProperty("langs", out var l) && l.ValueKind == JsonValueKind.Array
            ? l.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList()
            : null;

        return new RuleFileRegion(code, ReadNames(element, "names") ?? [], langs, days, children, errors);
    }

    private static RuleFileDay ReadDay(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return Bad("The day is neither an object nor false.");
        }

        var id = Member(element, "id");
        if (id is { ValueKind: not JsonValueKind.String }) return Bad("'id' is not a string.");

        var name = Member(element, "name");
        if (name is { ValueKind: not JsonValueKind.Object }) return Bad("'name' is not a map of language to name.");

        var type = Member(element, "type");
        if (type is { ValueKind: not JsonValueKind.String }) return Bad("'type' is not a string.");

        var substitute = Member(element, "substitute");
        if (substitute is { ValueKind: not (JsonValueKind.True or JsonValueKind.False) }) return Bad("'substitute' is not true or false.");

        List<RuleFileActive>? active = null;
        if (Member(element, "active") is { } a)
        {
            if (a.ValueKind != JsonValueKind.Array) return Bad("'active' is not an array.");
            active = [];
            foreach (var range in a.EnumerateArray())
            {
                if (range.ValueKind != JsonValueKind.Object) return Bad("An 'active' range is not an object.");
                active.Add(new RuleFileActive(Scalar(Member(range, "from")), Scalar(Member(range, "to"))));
            }
        }

        if (!TryDates(element, "disable", out var disable) || !TryDates(element, "enable", out var enable))
        {
            return Bad("'disable' and 'enable' must be arrays of dates.");
        }

        return new RuleFileDay(
            id?.GetString(),
            name is null ? null : ReadNames(element, "name"),
            type?.GetString(),
            substitute?.GetBoolean(),
            active,
            disable,
            enable);
    }

    private static RuleFileDay Bad(string reason) => new(null, null, null, null, null, null, null, reason);

    /// <summary>A member that is present and not null.</summary>
    private static JsonElement? Member(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value : null;

    private static string? Scalar(JsonElement? element) => element switch
    {
        { ValueKind: JsonValueKind.String } e => e.GetString(),
        { ValueKind: JsonValueKind.Number } e => e.GetRawText(),
        _ => null,
    };

    private static bool TryDates(JsonElement element, string name, out List<string>? dates)
    {
        dates = null;
        if (Member(element, name) is not { } array) return true;
        if (array.ValueKind != JsonValueKind.Array) return false;
        dates = [];
        foreach (var item in array.EnumerateArray())
        {
            if (Scalar(item) is not { } date) return false;
            dates.Add(date);
        }

        return true;
    }

    private static List<KeyValuePair<string, string>>? ReadNames(JsonElement element, string member)
    {
        if (!element.TryGetProperty(member, out var map) || map.ValueKind != JsonValueKind.Object) return null;

        // A repeated language keeps its first position and its last name, as JSON.parse does.
        var names = new OrderedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in map.EnumerateObject())
        {
            if (p.Value.ValueKind == JsonValueKind.String && p.Value.GetString() is { Length: > 0 } name) names[p.Name] = name;
        }

        return names.ToList();
    }

    /// <summary>date-holidays' <c>toDate</c>: <c>YYYY</c>, <c>YYYY-MM</c> or <c>YYYY-MM-DD</c> (anything may follow); missing parts are 1.</summary>
    public static (int Year, int Month, int Day)? ParseDate(string? text)
    {
        if (text is null || text.Length < 4 || !AllDigits(text, 0, 4)) return null;
        var year = int.Parse(text.AsSpan(0, 4), CultureInfo.InvariantCulture);
        int month = 1, day = 1;
        if (text.Length >= 7 && text[4] == '-' && AllDigits(text, 5, 2))
        {
            month = int.Parse(text.AsSpan(5, 2), CultureInfo.InvariantCulture);
            if (text.Length >= 10 && text[7] == '-' && AllDigits(text, 8, 2))
            {
                day = int.Parse(text.AsSpan(8, 2), CultureInfo.InvariantCulture);
            }
        }

        return (year, month, day);
    }

    private static bool AllDigits(string text, int start, int length)
    {
        for (var i = start; i < start + length; i++)
        {
            if (!char.IsAsciiDigit(text[i])) return false;
        }

        return true;
    }
}
