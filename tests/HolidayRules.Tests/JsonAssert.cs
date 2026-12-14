using System.Text.Json;

namespace HolidayRules.Tests;

/// <summary>Compares JSON trees, ignoring object property order.</summary>
internal static class JsonAssert
{
    public static void Equal(string expected, string actual)
    {
        using var e = JsonDocument.Parse(expected);
        using var a = JsonDocument.Parse(actual);
        var difference = Diff(e.RootElement, a.RootElement, "$");
        if (difference is not null)
            Assert.Fail($"{difference}{Environment.NewLine}expected: {expected}{Environment.NewLine}actual:   {actual}");
    }

    private static string? Diff(JsonElement e, JsonElement a, string path)
    {
        if (e.ValueKind != a.ValueKind)
        {
            // true and false are separate kinds
            return $"{path}: expected {e.ValueKind}, got {a.ValueKind}";
        }
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                var ep = e.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
                var ap = a.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
                foreach (var name in ep.Keys.Except(ap.Keys)) return $"{path}.{name}: missing";
                foreach (var name in ap.Keys.Except(ep.Keys)) return $"{path}.{name}: unexpected";
                foreach (var (name, value) in ep)
                {
                    var d = Diff(value, ap[name], $"{path}.{name}");
                    if (d is not null) return d;
                }
                return null;
            case JsonValueKind.Array:
                var ei = e.EnumerateArray().ToList();
                var ai = a.EnumerateArray().ToList();
                if (ei.Count != ai.Count) return $"{path}: expected {ei.Count} items, got {ai.Count}";
                for (var i = 0; i < ei.Count; i++)
                {
                    var d = Diff(ei[i], ai[i], $"{path}[{i}]");
                    if (d is not null) return d;
                }
                return null;
            case JsonValueKind.Number:
                return e.GetDouble() == a.GetDouble() ? null : $"{path}: expected {e.GetRawText()}, got {a.GetRawText()}";
            case JsonValueKind.String:
                return e.GetString() == a.GetString() ? null : $"{path}: expected \"{e.GetString()}\", got \"{a.GetString()}\"";
            default:
                return null;
        }
    }
}
