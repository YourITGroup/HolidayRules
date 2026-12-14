namespace HolidayRules;

/// <summary>A country, state or region in a <see cref="HolidayCatalog"/>.</summary>
/// <param name="Path">The codes from the country down, joined with <c>/</c> as in the rule file (<c>AU/VIC</c>).</param>
/// <param name="Code">This level's own code (<c>VIC</c>).</param>
/// <param name="Name">The name in the first language that matched, or the code when the file has no names.</param>
/// <param name="HasChildren">True when it has states or regions below it.</param>
public sealed record RegionInfo(string Path, string Code, string Name, bool HasChildren);
