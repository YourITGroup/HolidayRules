namespace HolidayRules;

/// <summary>What kind of problem a rule file has.</summary>
public enum CatalogProblemKind
{
    /// <summary>The file needs a newer engine (its <c>schemaVersion</c> is above <see cref="EngineInfo.SupportedSchemaVersion"/>). It was skipped.</summary>
    NewerSchema,

    /// <summary>The file, or a state or region in it, could not be read. That part was skipped.</summary>
    InvalidFile,

    /// <summary>A holiday's rule could not be parsed, or its entry is malformed (no id, no name, an unknown type). That holiday was skipped.</summary>
    InvalidRule,

    /// <summary>A holiday's rule uses something this engine does not evaluate (a <c>tibetan</c> date, an equinox). That holiday was skipped.</summary>
    UnsupportedRule,
}

/// <summary>A problem found while loading rule files. Loading carries on past it.</summary>
/// <param name="File">
/// The file: its name when it was loaded from a <see cref="FileStream"/>, else <c>&lt;CODE&gt;.json</c> when the
/// country code could be read, else <c>file &lt;n&gt;</c> (its 1-based position in the input).
/// </param>
/// <param name="RegionPath">The region path that declares the holiday (<c>AU/VIC</c>), or null for a file-level problem.</param>
/// <param name="Rule">The holiday's rule key as written in the file, or null for a file-level problem.</param>
/// <param name="Kind">What kind of problem it is.</param>
/// <param name="Reason">A human-readable reason.</param>
public sealed record CatalogProblem(string File, string? RegionPath, string? Rule, CatalogProblemKind Kind, string Reason);
