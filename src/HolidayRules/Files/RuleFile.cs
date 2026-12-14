namespace HolidayRules.Files;

// The JSON model of a rule file: one country, in the structure of a country in date-holidays' holidays.json, made
// self-contained (no `_name`, no `_days`). Keys keep the file's order, which decides holiday order as in Data.js.
//
// {
//   "schemaVersion": 1, "code": "AU", "names": { "en": "Australia" }, "langs": ["en"],
//   "days": { "<rule>": { "id": "...", "name": { "en": "..." }, "type": "bank", "substitute": true,
//                         "active": [{ "from": "2020-01-01", "to": "2021" }], "disable": ["2020-12-25"],
//                         "enable": ["2020-12-28"], "note": "..." },
//             "<inherited rule>": false },
//   "states": { "VIC": { "names": {...}, "days": {...}, "regions": { ... } } },
//   "regions": { ... }
// }

/// <summary>A rule file that could be read.</summary>
/// <param name="SchemaVersion">The file's <c>schemaVersion</c>.</param>
/// <param name="Country">The country, with its states and regions below it.</param>
internal sealed record RuleFile(int SchemaVersion, RuleFileRegion Country);

/// <summary>A country, state or region in a rule file.</summary>
/// <param name="Code">Its code as written (<c>AU</c>, <c>VIC</c>).</param>
/// <param name="Names">Its names by language, in file order; empty when the file has none.</param>
/// <param name="Langs">Its <c>langs</c>, or null when it has none of its own (it inherits them).</param>
/// <param name="Days">Rule key to day; a null day is <c>false</c> (removes the inherited day with that key).</param>
/// <param name="Children">Its <c>states</c>, then its <c>regions</c>, in file order.</param>
/// <param name="Errors">Parts of it that could not be read (a child that is not an object), for the problem list.</param>
internal sealed record RuleFileRegion(
    string Code,
    IReadOnlyList<KeyValuePair<string, string>> Names,
    IReadOnlyList<string>? Langs,
    IReadOnlyList<KeyValuePair<string, RuleFileDay?>> Days,
    IReadOnlyList<RuleFileRegion> Children,
    IReadOnlyList<string> Errors);

/// <summary>
/// One day entry as written. A null member is one the entry does not have, so that a state's entry for an inherited
/// rule key can override some members and keep the rest (Data.js' <c>Object.assign</c>).
/// </summary>
/// <param name="Id">The holiday's stable id.</param>
/// <param name="Name">Its names by language, in file order.</param>
/// <param name="Type"><c>public</c>, <c>bank</c>, <c>school</c>, <c>optional</c> or <c>observance</c>.</param>
/// <param name="Substitute">Whether its substitute days are reported as substitutes.</param>
/// <param name="Active">Ranges in which it applies.</param>
/// <param name="Disable"><c>YYYY</c>, <c>YYYY-MM</c> or <c>YYYY-MM-DD</c>: occurrences that do not happen.</param>
/// <param name="Enable"><c>YYYY-MM-DD</c>: the dates that replace disabled occurrences.</param>
/// <param name="Error">Why the entry cannot be used (it is not an object, or a member has the wrong shape), else null.</param>
internal sealed record RuleFileDay(
    string? Id,
    IReadOnlyList<KeyValuePair<string, string>>? Name,
    string? Type,
    bool? Substitute,
    IReadOnlyList<RuleFileActive>? Active,
    IReadOnlyList<string>? Disable,
    IReadOnlyList<string>? Enable,
    string? Error = null)
{
    /// <summary>
    /// Data.js' <c>_assign</c>: this entry's members over <paramref name="inherited"/>'s. A missing <c>type</c> is
    /// <c>public</c> again, not the inherited type, exactly as Data.js does.
    /// </summary>
    public RuleFileDay Over(RuleFileDay? inherited) =>
        inherited is null
            ? this
            : new RuleFileDay(
                Id ?? inherited.Id,
                Name ?? inherited.Name,
                Type,
                Substitute ?? inherited.Substitute,
                Active ?? inherited.Active,
                Disable ?? inherited.Disable,
                Enable ?? inherited.Enable);
}

/// <summary>One <c>active</c> range: dates as written (<c>YYYY</c>, <c>YYYY-MM</c> or <c>YYYY-MM-DD</c>), either may be null.</summary>
internal sealed record RuleFileActive(string? From, string? To);
