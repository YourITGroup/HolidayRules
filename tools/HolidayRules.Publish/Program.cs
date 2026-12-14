using HolidayRules.Publish;

// dotnet run --project tools/HolidayRules.Publish -- --rules rules --out site --version <v> [--today YYYY-MM-DD]
string? rules = null, output = null, version = null;
var today = DateOnly.FromDateTime(DateTime.UtcNow);

try
{
    for (var i = 0; i < args.Length; i++)
    {
        string Value() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value.");
        switch (args[i])
        {
            case "--rules": rules = Value(); break;
            case "--out": output = Value(); break;
            case "--version": version = Value(); break;
            case "--today": today = DateOnly.ParseExact(Value(), "yyyy-MM-dd"); break;
            default: throw new ArgumentException($"Unknown argument {args[i]}.");
        }
    }

    if (rules is null || output is null || version is null)
        throw new ArgumentException("--rules, --out and --version are required.");

    SiteWriter.Write(rules, output, version, today);
    Console.WriteLine($"Wrote {output} (version {version}).");
    return 0;
}
catch (Exception e) when (e is ArgumentException or FormatException or IOException)
{
    Console.Error.WriteLine(e.Message);
    Console.Error.WriteLine("Usage: --rules <dir> --out <dir> --version <v> [--today YYYY-MM-DD]");
    return 1;
}
