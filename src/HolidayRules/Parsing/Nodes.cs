namespace HolidayRules.Parsing;

// One record per token shape that date-holidays' Parser.js emits. Field names are Parser.js' own, in
// PascalCase. A nullable member is one Parser.js leaves `undefined` (and JSON.stringify then omits).

/// <summary>A token produced by <see cref="RuleParser"/>.</summary>
internal abstract record RuleNode;

/// <summary>A token with an <c>fn</c>: the date a rule is anchored on (Gregorian or a calendar plugin).</summary>
internal abstract record DateFnNode(string Fn) : RuleNode;

/// <summary>A Gregorian date: <c>MM-DD</c>, <c>YYYY-MM-DD</c> or a bare month name (day 1).</summary>
internal sealed record GregorianNode(int? Year, int? Month, int? Day) : DateFnNode("gregorian");

/// <summary>A calendar plugin's token: <c>fn</c> plus the plugin's parsed value (Parser.js' hidden <c>calendar</c>).</summary>
internal abstract record CalendarNode(string Fn) : DateFnNode(Fn);

internal sealed record EasterNode(string Type, int Offset) : CalendarNode("easter");

internal sealed record EquinoxNode(string Season, string Timezone) : CalendarNode("equinox");

internal sealed record HebrewNode(int Day, int Month, int Year) : CalendarNode("hebrew");

/// <summary>Hijri; Parser.js names its fn <c>islamic</c>.</summary>
internal sealed record HijriNode(int Day, int Month, int Year) : CalendarNode("islamic");

internal sealed record JalaaliNode(int Day, int Month, int Year) : CalendarNode("jalaali");

internal sealed record JulianNode(int Year, int Month, int Day) : CalendarNode("julian");

/// <summary>Chinese, Korean or Vietnamese (named by <paramref name="Fn"/>); a solar term when <paramref name="Solarterm"/> is non-zero.</summary>
internal sealed record ChineseNode(string Fn, int Cycle, int Year, int Month, bool LeapMonth, int Day, int Solarterm)
    : CalendarNode(Fn);

/// <summary>Tibetan, Mongolian or Bhutanese (named by <paramref name="Fn"/>). Parsed, not evaluated.</summary>
internal sealed record TibetanNode(string Fn, int Cycle, int Year, int Month, bool LeapMonth, int Day, bool LeapDay)
    : CalendarNode(Fn);

/// <summary>Bengali revised calendar. Parsed, not evaluated.</summary>
internal sealed record BengaliRevisedNode(int Year, int Month, int Day) : CalendarNode("bengali-revised");

/// <summary>
/// Editor extension (not date-holidays): <c>every N weeks since YYYY-MM-DD</c>. A date source like the calendars:
/// every <c>since + k * 7 * N</c> days, k at least 0. Its <c>fn</c> is <c>everyWeeks</c>.
/// </summary>
internal sealed record EveryWeeksNode(int Weeks, DateOnly Since) : DateFnNode("everyWeeks");

/// <summary>
/// Editor extension (not date-holidays): <c>&lt;nth|last&gt; &lt;weekday&gt; in every month</c>. <paramref name="Count"/>
/// is -1 for <c>last</c>. A month without such a day gives no date. Its <c>fn</c> is <c>weekdayEveryMonth</c>.
/// </summary>
internal sealed record WeekdayInEveryMonthNode(int Count, DayOfWeek Weekday) : DateFnNode("weekdayEveryMonth");

/// <summary><c>substitutes</c>, <c>and</c>, <c>if equal</c>, <c>then</c>, <c>if</c>.</summary>
internal sealed record ModifierNode(string Modifier) : RuleNode;

internal sealed record TimeNode(int Hour, int Minute) : RuleNode;

/// <summary>Duration in hours (ISO 8601 <c>P4D</c> is 96).</summary>
internal sealed record DurationNode(double Duration) : RuleNode;

/// <summary><c>if sunday then next monday</c>, optionally with trailing time/duration rules.</summary>
internal sealed record DateIfThenNode(
    IReadOnlyList<string> If, string? Direction, string? Then, IReadOnlyList<RuleNode>? Rules) : RuleNode;

/// <summary><c>on monday, tuesday</c> / <c>not on saturday</c>.</summary>
internal sealed record WeekdayNode(bool Not, IReadOnlyList<string> If) : RuleNode;

/// <summary><c>2nd monday after</c>, <c>sunday before</c> (<c>in</c> is stored as <c>after</c>).</summary>
internal sealed record DateDirNode(int Count, string? Weekday, string? Direction) : RuleNode;

/// <summary><c>in even years</c> or <c>every 4 years since 1902</c>.</summary>
internal sealed record YearNode(string? Cardinality, int? Every, int? Since) : RuleNode;

/// <summary>Parser.js' <c>ruleIfHoliday</c>: <c>if is holiday then next monday omit saturday</c>.</summary>
internal sealed record IfHolidayNode(
    string? Type, int Count, string? Direction, string? Weekday, IReadOnlyList<string> Omit) : RuleNode;

/// <summary><c>is holiday</c>.</summary>
internal sealed record BridgeNode(string? Type) : RuleNode;

internal sealed record ActiveFromNode(int? Year, int Month, int Day) : RuleNode;

internal sealed record ActiveToNode(int? Year, int Month, int Day) : RuleNode;

/// <summary>The outcome of <see cref="RuleParser.Parse"/>: tokens, or null tokens and an error.</summary>
internal sealed record ParseResult(IReadOnlyList<RuleNode>? Nodes, string? Error);
