using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit.Abstractions;

namespace HolidayRules.Tests.Conformance;

/// <summary>
/// Every region's holidays, 2000–2050, against date-holidays' own answer for the same region (the golden files
/// written by <c>tools/conformance/generate.mjs</c>). Skipped unless <c>HOLIDAYRULES_GOLDEN</c> names the golden
/// directory (absolute, or relative to the repository root):
/// <code>
/// node tools/conformance/generate.mjs --out artifacts/golden --from 2000 --to 2050
/// HOLIDAYRULES_GOLDEN=artifacts/golden dotnet test --filter ConformanceTests
/// </code>
/// </summary>
/// <remarks>
/// <para>
/// Holidays are compared as multisets of (start, end, substitute, type). A golden holiday whose rule the catalogue
/// reports as <see cref="CatalogProblemKind.UnsupportedRule"/> for the region (or a level above it) is skipped and
/// counted as "unsupported in this engine version". Any other difference fails, unless
/// <c>conformance/exceptions.json</c> accepts it.
/// </para>
/// <para>
/// An exception <c>{ region, rule, reason, years? }</c> applies to the region path it names and to every state and
/// region below it, since they inherit the day (an exception for <c>JP</c> also covers <c>JP/xx</c>; one for
/// <c>FR/BL</c> does not cover the country <c>BL</c>). Paths compare case-insensitively, a segment at a time. With
/// <c>years</c> it applies only to holidays starting in those years; without, to every year. It accepts both sides of
/// a difference: golden holidays of that rule that the catalogue lacks, and the catalogue's holidays from that rule
/// (found by the holiday id the rule has in the rule files, or that id plus <c>-substitute</c>) that date-holidays
/// lacks. Rules with the same English name share an id, so on the catalogue's side an exception also covers a
/// same-named rule of the region; keep exceptions to rules whose name no other rule of the region shares.
/// </para>
/// </remarks>
public sealed partial class ConformanceTests(ITestOutputHelper output)
{
    private const string GoldenVariable = "HOLIDAYRULES_GOLDEN";
    private const string NotGenerated = "(golden files not generated)";
    private static readonly DateOnly From = new(2000, 1, 1);
    private static readonly DateOnly To = new(2050, 12, 31);

    private static readonly Lazy<HolidayCatalog> Catalog = new(() =>
        HolidayCatalog.Load(Directory.GetFiles(RepoPaths.Rules, "*.json").Select(File.OpenRead)));

    private static readonly Lazy<IReadOnlyList<ConformanceException>> Exceptions = new(() =>
        JsonSerializer.Deserialize<List<ConformanceException>>(
            File.ReadAllText(Path.Combine(RepoPaths.Root, "conformance", "exceptions.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);

    [GeneratedRegex("'([^']+)' calendar")]
    private static partial Regex CalendarInReason();

    /// <summary>Every region path with a golden file, or one placeholder row when there are none (so the theory skips).</summary>
    public static TheoryData<string> RegionPaths()
    {
        var data = new TheoryData<string>();
        var dir = GoldenDirectory();
        if (dir is null || !Directory.Exists(dir))
        {
            data.Add(NotGenerated);
            return data;
        }

        foreach (var path in GoldenPaths(dir)) data.Add(path);
        return data;
    }

    /// <summary>The region path of every golden file in <paramref name="dir"/>, in ordinal order.</summary>
    private static IEnumerable<string> GoldenPaths(string dir) =>
        Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(dir, f)[..^".json".Length].Replace(Path.DirectorySeparatorChar, '/'))
            .Order(StringComparer.Ordinal);

    [SkippableTheory, MemberData(nameof(RegionPaths))]
    public void Matches_date_holidays(string regionPath)
    {
        var dir = RequireGolden();
        Assert.True(regionPath != NotGenerated, $"No golden files in {dir}.");

        var result = Compare(dir, regionPath);

        foreach (var entries in result.Unsupported.GroupBy(u => u.Calendar).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            output.WriteLine($"{regionPath}: unsupported in this engine version ({entries.Key}): {entries.Count()} holidays from " +
                             $"{entries.Select(e => e.Entry.Rule).Distinct().Count()} rules: " +
                             string.Join(", ", entries.Select(e => $"'{e.Entry.Rule}'").Distinct()));
        }
        foreach (var (exception, count) in result.Excused.Where(e => e.Value > 0))
        {
            output.WriteLine($"{regionPath}: {count} differences accepted by exceptions.json for '{exception.Rule}' ({exception.Region}): {exception.Reason}");
        }

        if (result.Missing.Count == 0 && result.Extra.Count == 0) return;

        var message = new StringBuilder($"{regionPath} differs from date-holidays:");
        foreach (var g in result.Missing.Take(50))
            message.Append($"\n  missing  {g.Start}..{g.End} {g.Type}{(g.Substitute ? " substitute" : "")}  rule '{g.Rule}'");
        foreach (var o in result.Extra.Take(50))
            message.Append($"\n  extra    {o.Start:yyyy-MM-dd}..{o.End:yyyy-MM-dd} {Name(o.Type)}{(o.Substitute ? " substitute" : "")}  id '{o.Id}'");
        if (result.Missing.Count > 50 || result.Extra.Count > 50)
            message.Append($"\n  ({result.Missing.Count} missing, {result.Extra.Count} extra in all)");
        Assert.Fail(message.ToString());
    }

    /// <summary>Each exception names a real region and rule, gives a reason, and still accepts at least one difference.</summary>
    [SkippableFact]
    public void Every_exception_is_needed()
    {
        var dir = RequireGolden();
        var problems = new List<string>();
        foreach (var exception in Exceptions.Value)
        {
            var where = $"'{exception.Rule}' ({exception.Region})";
            if (string.IsNullOrWhiteSpace(exception.Reason)) problems.Add($"{where} has no reason");
            if (!Catalog.Value.HasRegion(exception.Region)) { problems.Add($"{where}: no such region"); continue; }
            if (IdOf(exception.Region, exception.Rule) is null) problems.Add($"{where}: the region has no such rule");
            if (!File.Exists(GoldenFile(dir, exception.Region))) { problems.Add($"{where}: no golden file"); continue; }
            var used = Compare(dir, exception.Region).Excused.GetValueOrDefault(exception);
            if (used == 0) problems.Add($"{where} accepts no difference; remove it");
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    /// <summary>
    /// The golden directory has a file for every region the catalogue has, and no other: a missing file would leave
    /// its region untested, since <see cref="Matches_date_holidays"/> runs one row per golden file.
    /// </summary>
    [SkippableFact]
    public void Every_region_has_a_golden_file()
    {
        var dir = RequireGolden();
        var golden = GoldenPaths(dir).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var catalogue = new List<string>();
        void Walk(string? parent)
        {
            foreach (var region in Catalog.Value.Regions(parent, ["en"]))
            {
                catalogue.Add(region.Path);
                if (region.HasChildren) Walk(region.Path);
            }
        }
        Walk(null);

        var noGolden = catalogue.Where(p => !golden.Contains(p)).ToList();
        var notInCatalogue = golden.Except(catalogue, StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToList();
        Assert.True(noGolden.Count == 0 && notInCatalogue.Count == 0,
            $"Regions in the catalogue with no golden file in {dir}: {string.Join(", ", noGolden)}\n" +
            $"Golden files for regions the catalogue lacks: {string.Join(", ", notInCatalogue)}");
    }

    private static Comparison Compare(string dir, string regionPath)
    {
        var golden = JsonSerializer.Deserialize<List<GoldenHoliday>>(
            File.ReadAllText(GoldenFile(dir, regionPath)), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var catalog = Catalog.Value;
        Assert.True(catalog.HasRegion(regionPath), $"date-holidays has the region {regionPath}; the catalogue does not.");

        // Rules the catalogue could not take, reported at this region or a level above it (where they are declared).
        var unsupported = catalog.Problems
            .Where(p => p.Kind == CatalogProblemKind.UnsupportedRule && p.Rule is not null && p.RegionPath is not null
                        && Covers(p.RegionPath, regionPath))
            .GroupBy(p => p.Rule!)
            .ToDictionary(g => g.Key, g => CalendarInReason().Match(g.First().Reason) is { Success: true } m
                ? m.Groups[1].Value
                : g.First().Reason);
        var exceptions = Exceptions.Value.Where(e => Covers(e.Region, regionPath)).ToList();
        var excused = exceptions.ToDictionary(e => e, _ => 0, (IEqualityComparer<ConformanceException>)ReferenceEqualityComparer.Instance);

        ConformanceException? ExceptionFor(string rule, int year) =>
            exceptions.FirstOrDefault(e => e.Rule == rule && (e.Years is null || e.Years.Contains(year)));

        var ours = catalog.Holidays(regionPath, From, To, ["en"])
            .GroupBy(o => (o.Start, o.End, o.Substitute, o.Type))
            .ToDictionary(g => g.Key, g => new Queue<HolidayOccurrence>(g));
        bool Take(GoldenHoliday g) =>
            ours.TryGetValue((DateOnly.Parse(g.Start), DateOnly.Parse(g.End), g.Substitute, Parse(g.Type)), out var queue)
            && queue.TryDequeue(out _);

        var result = new Comparison(excused);
        var pending = new List<(GoldenHoliday Entry, ConformanceException Exception)>();
        foreach (var g in golden)
        {
            if (unsupported.TryGetValue(g.Rule, out var calendar))
            {
                result.Unsupported.Add((g, calendar));
            }
            else if (ExceptionFor(g.Rule, DateOnly.Parse(g.Start).Year) is { } exception)
            {
                pending.Add((g, exception)); // matched after the rest, so it never takes another rule's holiday
            }
            else if (!Take(g))
            {
                result.Missing.Add(g);
            }
        }
        foreach (var (g, exception) in pending)
        {
            if (!Take(g)) excused[exception]++;
        }

        var ids = exceptions.Select(e => (Exception: e, Id: IdOf(regionPath, e.Rule))).Where(x => x.Id is not null).ToList();
        foreach (var o in ours.Values.SelectMany(q => q).OrderBy(o => o.Start))
        {
            var exception = ids.FirstOrDefault(x =>
                (x.Exception.Years is null || x.Exception.Years.Contains(o.Start.Year))
                && (o.Id == x.Id || o.Id == x.Id + "-substitute")).Exception;
            if (exception is not null) excused[exception]++;
            else result.Extra.Add(o);
        }
        return result;
    }

    /// <summary>Whether <paramref name="scope"/> is <paramref name="regionPath"/> or a level above it.</summary>
    private static bool Covers(string scope, string regionPath) =>
        string.Equals(scope, regionPath, StringComparison.OrdinalIgnoreCase)
        || regionPath.StartsWith(scope + "/", StringComparison.OrdinalIgnoreCase);

    /// <summary>The id the rule file gives <paramref name="rule"/> at <paramref name="regionPath"/>, inherited from above.</summary>
    private static string? IdOf(string regionPath, string rule)
    {
        var codes = regionPath.Split('/');
        var file = Directory.GetFiles(RepoPaths.Rules, "*.json")
            .FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f), codes[0], StringComparison.OrdinalIgnoreCase));
        if (file is null) return null;

        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var node = doc.RootElement;
        string? id = null;
        for (var level = 0; ; level++)
        {
            if (node.TryGetProperty("days", out var days) && days.TryGetProperty(rule, out var day))
            {
                id = day.ValueKind == JsonValueKind.Object
                    ? day.TryGetProperty("id", out var own) ? own.GetString() : id
                    : null; // false: removed here
            }
            if (level + 1 == codes.Length) return id;
            var next = codes[level + 1];
            var child = Child(node, "states", next) ?? Child(node, "regions", next);
            if (child is null) return null;
            node = child.Value;
        }

        static JsonElement? Child(JsonElement node, string group, string code) =>
            node.TryGetProperty(group, out var children)
                ? children.EnumerateObject().Where(c => string.Equals(c.Name, code, StringComparison.OrdinalIgnoreCase))
                    .Select(c => (JsonElement?)c.Value).FirstOrDefault()
                : null;
    }

    private static string? GoldenDirectory() =>
        Environment.GetEnvironmentVariable(GoldenVariable) is { Length: > 0 } value
            ? Path.GetFullPath(value, RepoPaths.Root)
            : null;

    private static string RequireGolden()
    {
        var dir = GoldenDirectory();
        Skip.If(dir is null, $"{GoldenVariable} is not set; see ConformanceTests for how to generate the golden files.");
        Assert.True(Directory.Exists(dir), $"{GoldenVariable} names {dir}, which does not exist.");
        return dir!;
    }

    private static string GoldenFile(string dir, string regionPath) =>
        Path.Combine([dir, .. regionPath.Split('/')]) + ".json";

    private static HolidayType Parse(string type) => Enum.Parse<HolidayType>(type, ignoreCase: true);

    private static string Name(HolidayType type) => type.ToString().ToLowerInvariant();

    private sealed record GoldenHoliday(string Rule, string Start, string End, bool Substitute, string Type);

    /// <summary>One entry of <c>conformance/exceptions.json</c>.</summary>
    private sealed record ConformanceException(string Region, string Rule, string Reason, int[]? Years);

    private sealed class Comparison(Dictionary<ConformanceException, int> excused)
    {
        public List<(GoldenHoliday Entry, string Calendar)> Unsupported { get; } = [];
        public List<GoldenHoliday> Missing { get; } = [];
        public List<HolidayOccurrence> Extra { get; } = [];
        public Dictionary<ConformanceException, int> Excused { get; } = excused;
    }
}
