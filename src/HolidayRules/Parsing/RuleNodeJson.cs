using System.Text;
using System.Text.Json;

namespace HolidayRules.Parsing;

/// <summary>Writes tokens in Parser.js' JSON shape (as <c>tools/reference/dh.mjs parse</c> writes them).</summary>
internal static class RuleNodeJson
{
    public static string ToJson(IReadOnlyList<RuleNode> nodes)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream))
        {
            WriteNodes(w, nodes);
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteNodes(Utf8JsonWriter w, IReadOnlyList<RuleNode> nodes)
    {
        w.WriteStartArray();
        foreach (var node in nodes) WriteNode(w, node);
        w.WriteEndArray();
    }

    private static void Num(Utf8JsonWriter w, string name, int? value)
    {
        if (value is { } v) w.WriteNumber(name, v);
    }

    private static void Str(Utf8JsonWriter w, string name, string? value)
    {
        if (value is not null) w.WriteString(name, value);
    }

    private static void Strings(Utf8JsonWriter w, string name, IReadOnlyList<string> values)
    {
        w.WriteStartArray(name);
        foreach (var v in values) w.WriteStringValue(v);
        w.WriteEndArray();
    }

    private static void Calendar(Utf8JsonWriter w, Action<Utf8JsonWriter> value)
    {
        w.WriteStartObject("calendar");
        value(w);
        w.WriteEndObject();
    }

    private static void WriteNode(Utf8JsonWriter w, RuleNode node)
    {
        w.WriteStartObject();
        switch (node)
        {
            case GregorianNode n:
                w.WriteString("fn", n.Fn);
                Num(w, "year", n.Year);
                Num(w, "month", n.Month);
                Num(w, "day", n.Day);
                break;
            case EasterNode n:
                w.WriteString("fn", n.Fn);
                Calendar(w, c => { c.WriteString("type", n.Type); c.WriteNumber("offset", n.Offset); });
                break;
            case EquinoxNode n:
                w.WriteString("fn", n.Fn);
                Calendar(w, c => { c.WriteString("season", n.Season); c.WriteString("timezone", n.Timezone); });
                break;
            case HebrewNode n:
                w.WriteString("fn", n.Fn);
                Calendar(w, c => { c.WriteNumber("day", n.Day); c.WriteNumber("month", n.Month); c.WriteNumber("year", n.Year); });
                break;
            case HijriNode n:
                w.WriteString("fn", n.Fn);
                Calendar(w, c => { c.WriteNumber("day", n.Day); c.WriteNumber("month", n.Month); c.WriteNumber("year", n.Year); });
                break;
            case JalaaliNode n:
                w.WriteString("fn", n.Fn);
                Calendar(w, c => { c.WriteNumber("day", n.Day); c.WriteNumber("month", n.Month); c.WriteNumber("year", n.Year); });
                break;
            case JulianNode n:
                w.WriteString("fn", n.Fn);
                Calendar(w, c => { c.WriteNumber("year", n.Year); c.WriteNumber("month", n.Month); c.WriteNumber("day", n.Day); });
                break;
            case BengaliRevisedNode n:
                w.WriteString("fn", n.Fn);
                Calendar(w, c => { c.WriteNumber("year", n.Year); c.WriteNumber("month", n.Month); c.WriteNumber("day", n.Day); });
                break;
            case ChineseNode n:
                w.WriteString("fn", n.Fn);
                Calendar(w, c =>
                {
                    c.WriteString("fn", n.Fn);
                    c.WriteNumber("cycle", n.Cycle);
                    c.WriteNumber("year", n.Year);
                    c.WriteNumber("month", n.Month);
                    c.WriteBoolean("leapMonth", n.LeapMonth);
                    c.WriteNumber("day", n.Day);
                    c.WriteNumber("solarterm", n.Solarterm);
                });
                break;
            case TibetanNode n:
                w.WriteString("fn", n.Fn);
                Calendar(w, c =>
                {
                    c.WriteString("fn", n.Fn);
                    c.WriteNumber("cycle", n.Cycle);
                    c.WriteNumber("year", n.Year);
                    c.WriteNumber("month", n.Month);
                    c.WriteBoolean("leapMonth", n.LeapMonth);
                    c.WriteNumber("day", n.Day);
                    c.WriteBoolean("leapDay", n.LeapDay);
                });
                break;
            // Editor extensions, no date-holidays equivalent: these are date sources, so they are DateFnNodes (fn everyWeeks / weekdayEveryMonth) in memory.
            // everyWeeks: {"rule":"everyWeeks","weeks":N,"since":"YYYY-MM-DD"}
            // weekdayEveryMonth: {"rule":"weekdayEveryMonth","count":N (-1 is last),"weekday":"sunday"}
            case EveryWeeksNode n:
                w.WriteString("rule", "everyWeeks");
                w.WriteNumber("weeks", n.Weeks);
                w.WriteString("since", n.Since.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
                break;
            case WeekdayInEveryMonthNode n:
                w.WriteString("rule", "weekdayEveryMonth");
                w.WriteNumber("count", n.Count);
                w.WriteString("weekday", n.Weekday.ToString().ToLowerInvariant());
                break;
            case ModifierNode n:
                w.WriteString("modifier", n.Modifier);
                break;
            case TimeNode n:
                w.WriteString("rule", "time");
                w.WriteNumber("hour", n.Hour);
                w.WriteNumber("minute", n.Minute);
                break;
            case DurationNode n:
                w.WriteString("rule", "duration");
                w.WriteNumber("duration", n.Duration);
                break;
            case DateIfThenNode n:
                w.WriteString("rule", "dateIfThen");
                Strings(w, "if", n.If);
                Str(w, "direction", n.Direction);
                Str(w, "then", n.Then);
                if (n.Rules is not null)
                {
                    w.WritePropertyName("rules");
                    WriteNodes(w, n.Rules);
                }
                break;
            case WeekdayNode n:
                w.WriteString("rule", "weekday");
                w.WriteBoolean("not", n.Not);
                Strings(w, "if", n.If);
                break;
            case DateDirNode n:
                w.WriteString("rule", "dateDir");
                w.WriteNumber("count", n.Count);
                Str(w, "weekday", n.Weekday);
                Str(w, "direction", n.Direction);
                break;
            case YearNode n:
                w.WriteString("rule", "year");
                Str(w, "cardinality", n.Cardinality);
                Num(w, "every", n.Every);
                Num(w, "since", n.Since);
                break;
            case IfHolidayNode n:
                w.WriteString("rule", "ruleIfHoliday");
                Str(w, "type", n.Type);
                w.WriteNumber("count", n.Count);
                Str(w, "direction", n.Direction);
                Str(w, "weekday", n.Weekday);
                Strings(w, "omit", n.Omit);
                break;
            case BridgeNode n:
                w.WriteString("rule", "bridge");
                Str(w, "type", n.Type);
                break;
            case ActiveFromNode n:
                w.WriteString("rule", "activeFrom");
                Num(w, "year", n.Year);
                w.WriteNumber("month", n.Month);
                w.WriteNumber("day", n.Day);
                break;
            case ActiveToNode n:
                w.WriteString("rule", "activeTo");
                Num(w, "year", n.Year);
                w.WriteNumber("month", n.Month);
                w.WriteNumber("day", n.Day);
                break;
            default:
                throw new InvalidOperationException($"Unknown node {node.GetType().Name}");
        }
        w.WriteEndObject();
    }
}
