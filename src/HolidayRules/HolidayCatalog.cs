using HolidayRules.Evaluation;
using HolidayRules.Files;
using HolidayRules.Parsing;

namespace HolidayRules;

/// <summary>
/// Countries, states and regions loaded from rule files, and their holidays. A loaded catalogue is read-only: it is
/// safe to share across threads and to call concurrently, and nothing it returns changes afterwards.
/// </summary>
/// <remarks>
/// Loading never fails for bad content: a file that cannot be read, or that needs a newer engine, is skipped; a
/// holiday whose rule cannot be parsed or evaluated is left out. Each is listed in <see cref="Problems"/>.
/// </remarks>
public sealed class HolidayCatalog
{
    private readonly IReadOnlyList<ResolvedRegion> _countries;
    private readonly Dictionary<string, ResolvedRegion> _regions;

    private HolidayCatalog(IReadOnlyList<ResolvedRegion> countries, IReadOnlyList<CatalogProblem> problems)
    {
        _countries = countries;
        Problems = problems;
        _regions = new Dictionary<string, ResolvedRegion>(StringComparer.OrdinalIgnoreCase);
        foreach (var country in countries) Index(country);
    }

    /// <summary>What was skipped while loading, in file order.</summary>
    public IReadOnlyList<CatalogProblem> Problems { get; }

    /// <summary>
    /// Loads rule files from streams. Each stream is read to its end and then disposed, whether or not its content
    /// could be used, so <c>paths.Select(File.OpenRead)</c> leaves no file open. A problem's
    /// <see cref="CatalogProblem.File"/> is the file name of a <see cref="FileStream"/>.
    /// </summary>
    /// <param name="ruleFiles">One stream per rule file, UTF-8 JSON.</param>
    /// <exception cref="ArgumentNullException"><paramref name="ruleFiles"/> or one of its streams is null.</exception>
    /// <exception cref="IOException">A stream could not be read.</exception>
    public static HolidayCatalog Load(IEnumerable<Stream> ruleFiles)
    {
        ArgumentNullException.ThrowIfNull(ruleFiles);
        return Build(ruleFiles.Select(stream =>
        {
            ArgumentNullException.ThrowIfNull(stream, nameof(ruleFiles));
            using (stream)
            {
                using var reader = new StreamReader(stream);
                var name = stream is FileStream fs ? Path.GetFileName(fs.Name) : null;
                return (name, reader.ReadToEnd());
            }
        }));
    }

    /// <summary>Loads rule files from JSON strings, one per file.</summary>
    /// <param name="ruleFilesJson">One JSON document per rule file.</param>
    /// <exception cref="ArgumentNullException"><paramref name="ruleFilesJson"/> or one of its strings is null.</exception>
    public static HolidayCatalog LoadJson(IEnumerable<string> ruleFilesJson)
    {
        ArgumentNullException.ThrowIfNull(ruleFilesJson);
        return Build(ruleFilesJson.Select(json =>
        {
            ArgumentNullException.ThrowIfNull(json, nameof(ruleFilesJson));
            return ((string?)null, json);
        }));
    }

    /// <summary>
    /// The countries (<paramref name="parentPath"/> null), or the states and regions directly below
    /// <paramref name="parentPath"/>. Countries are in code order; states and regions in file order.
    /// </summary>
    /// <param name="parentPath">Null, or a region path such as <c>AU</c> (any case).</param>
    /// <param name="languages">
    /// Languages to name them in, most wanted first. Each is tried exactly (any case), then as its base language
    /// (<c>de</c> for <c>de-AT</c>); then the country's own language; then the first name the file has.
    /// </param>
    /// <exception cref="ArgumentException">The catalogue has no region <paramref name="parentPath"/>.</exception>
    public IReadOnlyList<RegionInfo> Regions(string? parentPath, IReadOnlyList<string> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        var list = parentPath is null ? _countries : Find(parentPath, nameof(parentPath)).Children;
        return list
            .Select(r => new RegionInfo(
                r.Path, r.Code, NameChooser.Choose(r.Names, languages, r.OwnLanguage) ?? r.Code, r.Children.Count > 0))
            .ToList();
    }

    /// <summary>Whether the catalogue has the country, state or region <paramref name="path"/> (any case).</summary>
    public bool HasRegion(string path) => path is not null && _regions.ContainsKey(path);

    /// <summary>
    /// The holidays of <paramref name="regionPath"/> that overlap <paramref name="from"/> to <paramref name="to"/>
    /// (both inclusive), including ones that began before <paramref name="from"/>, ordered by start. A region has its
    /// country's and state's holidays unless it removes them. Empty when <paramref name="from"/> is after
    /// <paramref name="to"/>.
    /// </summary>
    /// <param name="regionPath">A region path such as <c>AU/VIC</c> (any case).</param>
    /// <param name="from">First day of the window.</param>
    /// <param name="to">Last day of the window.</param>
    /// <param name="languages">Languages for <see cref="HolidayOccurrence.Name"/>, as for <see cref="Regions"/>.</param>
    /// <exception cref="ArgumentException">The catalogue has no region <paramref name="regionPath"/>.</exception>
    public IReadOnlyList<HolidayOccurrence> Holidays(
        string regionPath, DateOnly from, DateOnly to, IReadOnlyList<string> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        var region = Find(regionPath, nameof(regionPath));
        if (from > to) return [];

        // Per call: the DateFn caches are mutable, so they are never shared between calls or threads.
        var holidays = new RegionHolidays(region.Holidays);
        var found = new List<RegionOccurrence>();
        for (var year = Math.Max(1, from.Year - 1); year <= to.Year; year++)
        {
            found.AddRange(holidays.InYear(year).Where(o => o.Occurrence.End >= from && o.Occurrence.Start <= to));
        }

        return RegionHolidays.Sort(found)
            .Select(o => new HolidayOccurrence(
                o.Id,
                NameChooser.Choose(o.Holiday.NameList, languages, region.OwnLanguage)!,
                o.Holiday.Names,
                o.Occurrence.Start,
                o.Occurrence.End,
                o.Holiday.Type,
                o.Substitute,
                o.Occurrence.StartTime,
                o.Occurrence.EndTime))
            .ToList();
    }

    private ResolvedRegion Find(string path, string paramName) =>
        path is not null && _regions.TryGetValue(path, out var region)
            ? region
            : throw new ArgumentException($"The catalogue has no region '{path}'.", paramName);

    private void Index(ResolvedRegion region)
    {
        _regions[region.Path] = region;
        foreach (var child in region.Children) Index(child);
    }

    private static HolidayCatalog Build(IEnumerable<(string? Name, string Json)> files)
    {
        var problems = new List<CatalogProblem>();
        var parseCache = new Dictionary<string, ParseResult>(StringComparer.Ordinal);
        var countries = new Dictionary<string, (ResolvedRegion Region, string File)>(StringComparer.OrdinalIgnoreCase);

        var index = 0;
        foreach (var (name, json) in files)
        {
            index++;
            var read = RuleFileReader.Read(json);
            var fileName = name ?? (read.Code is { Length: > 0 } code ? code + ".json" : $"file {index}");
            if (read.File is null)
            {
                problems.Add(new CatalogProblem(fileName, null, null, read.ProblemKind!.Value, read.Problem!));
                continue;
            }

            var countryCode = read.File.Country.Code;
            if (countries.TryGetValue(countryCode, out var existing))
            {
                problems.Add(new CatalogProblem(fileName, null, null, CatalogProblemKind.InvalidFile,
                    $"The country '{countryCode}' was already loaded from {existing.File}; this file was skipped."));
                continue;
            }

            var country = new RegionResolver(fileName, problems, parseCache).Resolve(read.File);
            countries.Add(countryCode, (country, fileName));
        }

        var ordered = countries.Values.Select(c => c.Region).OrderBy(c => c.Code, StringComparer.Ordinal).ToList();
        return new HolidayCatalog(ordered, problems);
    }
}
