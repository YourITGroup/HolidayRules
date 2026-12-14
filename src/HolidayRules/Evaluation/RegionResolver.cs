using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using HolidayRules.Files;
using HolidayRules.Parsing;

namespace HolidayRules.Evaluation;

/// <summary>A holiday of one region, ready to evaluate. Immutable, so a catalogue can share it across threads.</summary>
internal sealed class HolidayDefinition
{
    private static readonly Regex SubstituteRule = new("substitutes|and if ", RegexOptions.CultureInvariant);

    public HolidayDefinition(
        string ruleKey, string id, IReadOnlyList<KeyValuePair<string, string>> names, HolidayType type, bool substitute,
        IReadOnlyList<RuleNode> nodes, PostRuleOptions options)
    {
        RuleKey = ruleKey;
        Id = id;
        NameList = names;
        Names = new ReadOnlyDictionary<string, string>(names.ToDictionary(n => n.Key, n => n.Value));
        Type = type;
        TypeName = type.ToString().ToLowerInvariant();
        Substitute = substitute;
        Nodes = nodes;
        Options = options;
        RuleIndex = SubstituteRule.IsMatch(ruleKey) ? 1 : 0;
    }

    /// <summary>The rule string as written in the file (with any <c>#n</c> suffix): the holiday's identity, as in date-holidays.</summary>
    public string RuleKey { get; }

    public string Id { get; }

    /// <summary>The names in file order, for <see cref="NameChooser"/>.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> NameList { get; }

    public IReadOnlyDictionary<string, string> Names { get; }

    public HolidayType Type { get; }

    /// <summary>The type as date-holidays writes it (<c>public</c>), which <c>bridge</c> and <c>if is ... holiday</c> compare.</summary>
    public string TypeName { get; }

    /// <summary>The day entry's <c>substitute</c>: only then are substitute dates reported as substitutes (Holidays.js).</summary>
    public bool Substitute { get; }

    public IReadOnlyList<RuleNode> Nodes { get; }

    public PostRuleOptions Options { get; }

    /// <summary>Holidays.js' <c>ruleIndex</c>: rules that make substitutes sort after plain ones on the same date.</summary>
    public int RuleIndex { get; }

    /// <summary>Holidays.js' <c>TYPES</c> priority: public highest, observance lowest.</summary>
    public int TypeRank => 4 - (int)Type;
}

/// <summary>A country, state or region with every holiday it has after inheritance. Immutable once built.</summary>
internal sealed class ResolvedRegion(
    string path, string code, IReadOnlyList<KeyValuePair<string, string>> names, string? ownLanguage,
    IReadOnlyList<ResolvedRegion> children, IReadOnlyList<HolidayDefinition> holidays)
{
    public string Path { get; } = path;

    public string Code { get; } = code;

    public IReadOnlyList<KeyValuePair<string, string>> Names { get; } = names;

    /// <summary>The first <c>langs</c> entry of the region, or of the nearest level above that has <c>langs</c>.</summary>
    public string? OwnLanguage { get; } = ownLanguage;

    public IReadOnlyList<ResolvedRegion> Children { get; } = children;

    /// <summary>In date-holidays' order: country days in file order, then each level's new keys.</summary>
    public IReadOnlyList<HolidayDefinition> Holidays { get; } = holidays;
}

/// <summary>
/// Port of Data.js' rule resolution: country → state → region inheritance, where a level's day entry is assigned
/// over the inherited entry with the same rule key, and <c>false</c> removes it. Each holiday is compiled once per
/// region; a holiday that cannot be evaluated is left out and reported once, at the level that declares it.
/// </summary>
internal sealed class RegionResolver(string fileName, List<CatalogProblem> problems, Dictionary<string, ParseResult> parseCache)
{
    private static readonly Regex SameDaySuffix = new(@"\s+#\d+$", RegexOptions.CultureInvariant);

    /// <summary>The country of <paramref name="file"/>, with its states and regions below it; problems go to the list given.</summary>
    public ResolvedRegion Resolve(RuleFile file) => Walk(file.Country, null, new OrderedDictionary<string, RuleFileDay>(), null, []);

    private ResolvedRegion Walk(
        RuleFileRegion node, string? parentPath, OrderedDictionary<string, RuleFileDay> inherited, string? inheritedLanguage,
        HashSet<(string Key, CatalogProblemKind Kind, string Reason)> reportedAbove)
    {
        var path = parentPath is null ? node.Code : parentPath + "/" + node.Code;
        foreach (var error in node.Errors)
        {
            problems.Add(new CatalogProblem(fileName, path, null, CatalogProblemKind.InvalidFile, error));
        }

        var reported = new HashSet<(string, CatalogProblemKind, string)>(reportedAbove);
        void Report(string key, CatalogProblemKind kind, string reason)
        {
            if (reported.Add((key, kind, reason))) problems.Add(new CatalogProblem(fileName, path, key, kind, reason));
        }

        var days = new OrderedDictionary<string, RuleFileDay>(inherited);
        var declared = new HashSet<string>();
        foreach (var (key, day) in node.Days)
        {
            if (day is null)
            {
                days.Remove(key);
                declared.Remove(key);
            }
            else if (day.Error is not null)
            {
                Report(key, CatalogProblemKind.InvalidRule, day.Error);
            }
            else
            {
                days[key] = day.Over(days.GetValueOrDefault(key));
                declared.Add(key);
            }
        }

        var holidays = new List<HolidayDefinition>();
        foreach (var (key, day) in days)
        {
            var (definition, kind, reason) = Compile(key, day);
            if (definition is not null) holidays.Add(definition);
            else if (declared.Contains(key)) Report(key, kind, reason!);
        }

        var ownLanguage = node.Langs is { } langs ? langs.FirstOrDefault() : inheritedLanguage;

        var children = new List<ResolvedRegion>();
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var child in node.Children)
        {
            if (!codes.Add(child.Code))
            {
                problems.Add(new CatalogProblem(fileName, path, null, CatalogProblemKind.InvalidFile,
                    $"'{child.Code}' appears twice under '{path}'; the second was skipped."));
                continue;
            }

            children.Add(Walk(child, path, days, ownLanguage, reported));
        }

        return new ResolvedRegion(path, node.Code, node.Names, ownLanguage, children, holidays);
    }

    private (HolidayDefinition? Definition, CatalogProblemKind Kind, string? Reason) Compile(string key, RuleFileDay day)
    {
        var rule = SameDaySuffix.Replace(key, "");
        if (!parseCache.TryGetValue(rule, out var parsed))
        {
            parsed = RuleParser.Parse(rule);
            parseCache[rule] = parsed;
        }

        var (status, reason) = RuleCheck.Check(parsed, inRegion: true);
        if (status == RuleStatus.Invalid) return (null, CatalogProblemKind.InvalidRule, reason);
        if (status == RuleStatus.Unsupported) return (null, CatalogProblemKind.UnsupportedRule, reason);

        if (string.IsNullOrWhiteSpace(day.Id)) return Invalid("The holiday has no id.");
        if (day.Name is not { Count: > 0 }) return Invalid("The holiday has no name.");

        HolidayType type;
        switch (day.Type ?? "public")
        {
            case "public": type = HolidayType.Public; break;
            case "bank": type = HolidayType.Bank; break;
            case "school": type = HolidayType.School; break;
            case "optional": type = HolidayType.Optional; break;
            case "observance": type = HolidayType.Observance; break;
            default: return Invalid($"The holiday's type '{day.Type}' is not one of public, bank, school, optional, observance.");
        }

        List<ActiveRange>? active = null;
        if (day.Active is not null)
        {
            active = [];
            foreach (var range in day.Active)
            {
                var from = Seconds(RuleFileReader.ParseDate(range.From));
                var to = Seconds(RuleFileReader.ParseDate(range.To));
                if (from is null && to is null) return Invalid("An 'active' range needs a 'from' or a 'to' date.");
                active.Add(new ActiveRange { From = from, To = to });
            }
        }

        var options = new PostRuleOptions(day.Disable, day.Enable, active);
        return (new HolidayDefinition(key, day.Id, day.Name, type, day.Substitute ?? false, parsed.Nodes!, options), default, null);

        static (HolidayDefinition?, CatalogProblemKind, string?) Invalid(string why) => (null, CatalogProblemKind.InvalidRule, why);
    }

    private static long? Seconds((int Year, int Month, int Day)? date) =>
        date is { } d ? new CalDate(d.Year, d.Month, d.Day).ToSeconds() : null;
}
