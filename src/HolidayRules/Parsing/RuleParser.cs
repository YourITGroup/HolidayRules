using System.Text.RegularExpressions;

namespace HolidayRules.Parsing;

/// <summary>
/// Port of date-holidays-parser 4.0.1 <c>Parser.js</c> and its calendar plugins' <c>parse</c> functions.
/// Grammar regexes, tokenising order and the reordering step follow the JavaScript. Calendars that
/// the engine does not evaluate (bengali-revised, tibetan, equinox) still parse.
/// </summary>
internal static class RuleParser
{
    private static readonly string[] DefaultFns =
    [
        // The editor extensions come first: "1st monday in every month" would otherwise start as a dateDir.
        "_everyWeeks", "_weekdayEveryMonth",
        "_date", "_dateMonth", "_ruleDateIfThen", "_ruleWeekday", "_ruleYear", "_ruleDateDir",
        "_ruleIfHoliday", "_ruleBridge", "_ruleTime", "_ruleDuration", "_ruleModifier", "_ruleSameDay",
        "_ruleActiveFrom", "_ruleActiveTo"
    ];

    private static readonly string[] TimeAndDurationFns = ["_ruleTime", "_ruleDuration"];

    /// <summary>Parses a rule string. On error <see cref="ParseResult.Nodes"/> is null.</summary>
    public static ParseResult Parse(string rule)
    {
        var session = new Session(DefaultFns, CalendarPlugins.All);
        session.Parse(rule);
        return session.Error == 0
            ? new ParseResult(session.Tokens, null)
            : new ParseResult(null, session.ErrorMessage ?? $"Cannot parse '{session.Remaining}'");
    }

    private static string[] Weekdays =>
        ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

    private static string? LowerCaseWeekday(string? weekday) =>
        weekday is not null && Weekdays.Contains(weekday) ? weekday.ToLowerInvariant() : weekday;

    private static string? LowerCaseWeekdayWithoutDay(string weekday) =>
        weekday == "day" ? null : LowerCaseWeekday(weekday);

    private static readonly Regex CommaSplit = new("(?:,\\s?)", RegexOptions.CultureInvariant);

    private static List<string> SplitList(string list) =>
        CommaSplit.Split(list).Select(w => LowerCaseWeekday(w)!).ToList();

    /// <summary>JavaScript <c>toNumber</c>: parseInt, undefined when there is no number.</summary>
    private static int? ToNumber(Group g)
    {
        if (!g.Success || g.Length == 0) return null;
        return Saturate(g.Value);
    }

    private static int Saturate(string digits)
    {
        var d = double.Parse(digits, System.Globalization.CultureInfo.InvariantCulture);
        return d > int.MaxValue ? int.MaxValue : (int)d;
    }

    // Grammar, composed the way Parser.js composes it (the "replace" substitutions, in the same order).
    private const string WeekdaysRaw =
        "[Ss]unday|[Mm]onday|[Tt]uesday|[Ww]ednesday|[Tt]hursday|[Ff]riday|[Ss]aturday|day";
    private const string MonthsRaw =
        "January|February|March|April|May|June|July|August|September|October|November|December";
    private const string DaysRaw = $"({WeekdaysRaw})s?";
    private const string DirectionRaw = "(before|after|next|previous|in)";
    private const string CountsRaw = "([0-9]+)(?:st|nd|rd|th)?";
    private const string TypeRaw = "(public|bank|school|observance|optional)";
    private const string WeekdayList = $"((?:(?:{WeekdaysRaw})(?:,\\s?)?)*)";

    private static Regex Rx(string pattern) => new(pattern, RegexOptions.CultureInvariant);

    private static readonly Regex DateMonthRx = Rx($"^({MonthsRaw})");
    private static readonly Regex DateRx = Rx("^(?:0*([0-9]{1,4})-)?0?([0-9]{1,2})-0?([0-9]{1,2})");
    private static readonly Regex TimeRx = Rx("^(?:T?0?([0-9]{1,2}):0?([0-9]{1,2})|T0?([0-9]{1,2}))");
    private static readonly Regex DurationRx = Rx("^P(?:([0-9]+)D)?(?:T(?:([0-9]+)H)?(?:([0-9]+)M)?)?");
    private static readonly Regex ModifierRx = Rx("^(substitutes|and|if equal|then|if)\\b");
    private static readonly Regex RuleYearRx =
        Rx("^(?:in (even|odd|leap|non-leap) years|every ([0-9]+) years? since 0*([0-9]{1,4}))");
    // Not anchored: Parser.js' rule_weekday has no ^ either.
    private static readonly Regex RuleWeekdayRx = Rx($"(not )?on {WeekdayList}");
    private static readonly Regex RuleDateIfThenRx = Rx($"^if {WeekdayList} then (?:{DirectionRaw} {DaysRaw})?");
    private static readonly Regex RuleDayDirDateRx = Rx($"^(?:{CountsRaw} )?{DaysRaw} {DirectionRaw}");
    private static readonly Regex RuleBridgeRx = Rx($"^is (?:{TypeRaw} )?holiday");
    private static readonly Regex RuleIfHolidayRx = Rx(
        $"^if is (?:{TypeRaw} )?holiday then (?:{CountsRaw} )?(?:{DirectionRaw} {DaysRaw})?(?: omit {WeekdayList})?");
    private static readonly Regex RuleSameDayRx = Rx("^#[0-9]+");
    private static readonly Regex RuleActiveFromRx =
        Rx("^since (0*[0-9]{1,4})(?:-0*([0-9]{1,2})(?:-0*([0-9]{1,2})|)|)(?: and|)");
    private static readonly Regex RuleActiveToRx =
        Rx("^prior to (0*[0-9]{1,4})(?:-0*([0-9]{1,2})(?:-0*([0-9]{1,2})|)|)");
    // Editor extensions (not in Parser.js).
    private static readonly Regex EveryWeeksRx =
        Rx("^every ([0-9]+) weeks? since 0*([0-9]{1,4})-0?([0-9]{1,2})-0?([0-9]{1,2})");
    private static readonly Regex WeekdayEveryMonthRx = Rx(
        "^(?:(last)|([0-9]+)(?:st|nd|rd|th)?) ([Ss]unday|[Mm]onday|[Tt]uesday|[Ww]ednesday|[Tt]hursday|[Ff]riday|[Ss]aturday) in every month");
    private static readonly Regex SpaceRx = Rx("^\\s+");

    private static readonly Dictionary<string, int> Months =
        MonthsRaw.Split('|').Select((m, i) => (m, i)).ToDictionary(t => t.m, t => t.i + 1);

    /// <summary>One <c>Parser</c> instance: its function list, plugin registry, tokens and working string.</summary>
    private sealed class Session(string[] fns, IReadOnlyList<ICalendarPlugin> plugins)
    {
        public List<RuleNode> Tokens { get; private set; } = [];
        public int Error { get; private set; }
        public string? ErrorMessage { get; private set; }
        public string Str { get; set; } = "";
        public string Remaining => Str;

        public void Parse(string rule)
        {
            Str = rule;
            Error = 0;
            ErrorMessage = null;
            Tokens = [];
            Tokenize();
            Reorder();
        }

        // dateDir: [dateDir2, dateDir1, fn] --> [fn, dateDir1, dateDir2]
        private void Reorder()
        {
            var tmp = new List<RuleNode>();
            var res = new List<RuleNode>();
            foreach (var token in Tokens)
            {
                if (token is DateDirNode)
                {
                    tmp.Add(token);
                }
                else
                {
                    res.Add(token);
                    while (tmp.Count > 0)
                    {
                        res.Add(tmp[^1]);
                        tmp.RemoveAt(tmp.Count - 1);
                    }
                }

                // no modifiers before a date
                if (token is DateFnNode && res[0] is ModifierNode)
                {
                    while (res[0] is ModifierNode)
                    {
                        var first = res[0];
                        res.RemoveAt(0);
                        res.Add(first);
                    }
                }
            }
            Tokens = res;
        }

        private void Tokenize()
        {
            string? last = null;
            while (Str.Length > 0)
            {
                var result = ParseCalendar(Str);
                if (result.Kind == CalendarParseKind.Invalid)
                {
                    Error++;
                    ErrorMessage = result.Message;
                    break;
                }
                if (result.Kind == CalendarParseKind.Match)
                {
                    Tokens.Add(result.Node!);
                    Shorten(Str[..result.Consumed]);
                }
                else
                {
                    foreach (var fn in fns)
                    {
                        if (Run(fn)) break;
                    }
                }
                Space();
                if (last == Str)
                {
                    Error++;
                    break;
                }
                last = Str;
            }
        }

        private CalendarParseResult ParseCalendar(string remaining)
        {
            CalendarParseResult? found = null;
            foreach (var plugin in plugins)
            {
                var result = plugin.Parse(remaining);
                if (result.Kind == CalendarParseKind.NoMatch) continue;
                if (found is not null) return CalendarParseResult.Invalid("ambiguous calendar plugin match");
                found = result;
            }
            return found ?? CalendarParseResult.NoMatch;
        }

        private bool Run(string fn) => fn switch
        {
            "_everyWeeks" => EveryWeeks(),
            "_weekdayEveryMonth" => WeekdayEveryMonth(),
            "_date" => DateRule(),
            "_dateMonth" => DateMonth(),
            "_ruleDateIfThen" => RuleDateIfThen(),
            "_ruleWeekday" => RuleWeekday(),
            "_ruleYear" => RuleYear(),
            "_ruleDateDir" => RuleDateDir(),
            "_ruleIfHoliday" => RuleIfHoliday(),
            "_ruleBridge" => RuleBridge(),
            "_ruleTime" => RuleTime(),
            "_ruleDuration" => RuleDuration(),
            "_ruleModifier" => RuleModifier(),
            "_ruleSameDay" => RuleSameDay(),
            "_ruleActiveFrom" => RuleActiveFrom(),
            "_ruleActiveTo" => RuleActiveTo(),
            _ => throw new InvalidOperationException(fn)
        };

        private void Shorten(string cap0) => Str = Str[cap0.Length..];

        private bool Space()
        {
            var m = SpaceRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            return true;
        }

        private bool EveryWeeks()
        {
            var m = EveryWeeksRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            var weeks = ToNumber(m.Groups[1]) ?? 0;
            // 520,000 weeks (about 10,000 years) already exceeds the range of DateOnly; beyond it 7 * N could overflow.
            if (weeks is < 1 or > 520_000)
            {
                Fail("'every N weeks' needs N between 1 and 520000");
                return true;
            }
            var year = ToNumber(m.Groups[2]) ?? 0;
            var month = ToNumber(m.Groups[3]) ?? 0;
            var day = ToNumber(m.Groups[4]) ?? 0;
            if (year < 1 || month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
            {
                Fail("'every N weeks since' needs a real date");
                return true;
            }
            Tokens.Add(new EveryWeeksNode(weeks, new DateOnly(year, month, day)));
            return true;
        }

        private bool WeekdayEveryMonth()
        {
            var m = WeekdayEveryMonthRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            var count = m.Groups[1].Success ? -1 : ToNumber(m.Groups[2]) ?? 0;
            if (count == 0)
            {
                Fail("the weekday number must be at least 1");
                return true;
            }
            var weekday = Enum.Parse<DayOfWeek>(m.Groups[3].Value, ignoreCase: true);
            Tokens.Add(new WeekdayInEveryMonthNode(count, weekday));
            return true;
        }

        private void Fail(string message)
        {
            Error++;
            ErrorMessage = message;
        }

        private bool DateRule()
        {
            var m = DateRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            Tokens.Add(new GregorianNode(ToNumber(m.Groups[1]), ToNumber(m.Groups[2]), ToNumber(m.Groups[3])));
            return true;
        }

        private bool DateMonth()
        {
            var m = DateMonthRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            Tokens.Add(new GregorianNode(null, Months[m.Groups[1].Value], 1));
            return true;
        }

        private bool RuleSameDay()
        {
            var m = RuleSameDayRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            return true;
        }

        private bool RuleModifier()
        {
            var m = ModifierRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            Tokens.Add(new ModifierNode(m.Groups[1].Value));
            return true;
        }

        private bool RuleTime()
        {
            var m = TimeRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            var hour = ToNumber(m.Groups[1]) ?? 0;
            var minute = ToNumber(m.Groups[2]) ?? 0;
            hour = hour != 0 ? hour : ToNumber(m.Groups[3]) ?? 0;
            Tokens.Add(new TimeNode(hour, minute));
            return true;
        }

        private bool RuleDuration()
        {
            var m = DurationRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            var days = ToNumber(m.Groups[1]) ?? 0;
            var hours = ToNumber(m.Groups[2]) ?? 0;
            var minutes = ToNumber(m.Groups[3]) ?? 0;
            // duration is calculated in hours
            Tokens.Add(new DurationNode(days * 24 + hours + minutes / 60.0));
            return true;
        }

        private bool RuleDateIfThen()
        {
            var m = RuleDateIfThenRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            var ifList = SplitList(m.Groups[1].Value);
            var direction = m.Groups[2].Success ? m.Groups[2].Value : null;
            var then = m.Groups[3].Success ? LowerCaseWeekday(m.Groups[3].Value) : null;
            // a sub-parser that only checks for time and duration
            var p = new Session(TimeAndDurationFns, []);
            p.Parse(Str);
            Str = " " + p.Str; // ' ' required such that the tokenize loop finalizes
            Tokens.Add(new DateIfThenNode(ifList, direction, then, p.Tokens.Count > 0 ? p.Tokens : null));
            return true;
        }

        private bool RuleWeekday()
        {
            var m = RuleWeekdayRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            Tokens.Add(new WeekdayNode(m.Groups[1].Success && m.Groups[1].Length > 0, SplitList(m.Groups[2].Value)));
            return true;
        }

        private bool RuleDateDir()
        {
            var m = RuleDayDirDateRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            var direction = m.Groups[3].Success ? m.Groups[3].Value : null;
            if (direction == "in") direction = "after";
            Tokens.Add(new DateDirNode(
                ToNumber(m.Groups[1]) is { } count and not 0 ? count : 1,
                m.Groups[2].Success ? LowerCaseWeekday(m.Groups[2].Value) : null,
                direction));
            return true;
        }

        private bool RuleYear()
        {
            var m = RuleYearRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            Tokens.Add(new YearNode(
                m.Groups[1].Success ? m.Groups[1].Value : null,
                ToNumber(m.Groups[2]),
                ToNumber(m.Groups[3])));
            return true;
        }

        private bool RuleIfHoliday()
        {
            var m = RuleIfHolidayRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            var omit = CommaSplit.Split(m.Groups[5].Success ? m.Groups[5].Value : "")
                .Select(LowerCaseWeekdayWithoutDay)
                .Where(w => !string.IsNullOrEmpty(w))
                .Select(w => w!)
                .ToList();
            Tokens.Add(new IfHolidayNode(
                m.Groups[1].Success ? m.Groups[1].Value : null,
                ToNumber(m.Groups[2]) is { } count and not 0 ? count : 1,
                m.Groups[3].Success ? m.Groups[3].Value : null,
                m.Groups[4].Success ? LowerCaseWeekday(m.Groups[4].Value) : null,
                omit));
            return true;
        }

        private bool RuleBridge()
        {
            var m = RuleBridgeRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            Tokens.Add(new BridgeNode(m.Groups[1].Success ? m.Groups[1].Value : null));
            return true;
        }

        private bool RuleActiveFrom()
        {
            var m = RuleActiveFromRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            Tokens.Add(new ActiveFromNode(
                ToNumber(m.Groups[1]),
                ToNumber(m.Groups[2]) is { } month and not 0 ? month : 1,
                ToNumber(m.Groups[3]) is { } day and not 0 ? day : 1));
            return true;
        }

        private bool RuleActiveTo()
        {
            var m = RuleActiveToRx.Match(Str);
            if (!m.Success) return false;
            Shorten(m.Value);
            Tokens.Add(new ActiveToNode(
                ToNumber(m.Groups[1]),
                ToNumber(m.Groups[2]) is { } month and not 0 ? month : 1,
                ToNumber(m.Groups[3]) is { } day and not 0 ? day : 1));
            return true;
        }
    }

    internal enum CalendarParseKind { NoMatch, Match, Invalid }

    internal sealed record CalendarParseResult(CalendarParseKind Kind, int Consumed, CalendarNode? Node, string? Message)
    {
        public static readonly CalendarParseResult NoMatch = new(CalendarParseKind.NoMatch, 0, null, null);
        public static CalendarParseResult Match(int consumed, CalendarNode node) => new(CalendarParseKind.Match, consumed, node, null);
        public static CalendarParseResult Invalid(string message) => new(CalendarParseKind.Invalid, 0, null, message);
    }

    internal interface ICalendarPlugin
    {
        CalendarParseResult Parse(string remainingRule);
    }

    /// <summary>The nine calendar plugins' <c>parse</c> functions, in date-holidays' registration order.</summary>
    private static class CalendarPlugins
    {
        public static readonly IReadOnlyList<ICalendarPlugin> All =
        [
            new Plugin(Easter), new Plugin(Equinox), new Plugin(Hebrew), new Plugin(Hijri),
            new Plugin(Julian), new Plugin(Jalaali), new Plugin(Chinese), new Plugin(BengaliRevised),
            new Plugin(Tibetan)
        ];

        private sealed class Plugin(Func<string, CalendarParseResult> parse) : ICalendarPlugin
        {
            public CalendarParseResult Parse(string remainingRule) => parse(remainingRule);
        }

        /// <summary>JavaScript <c>Number(x) || 0</c> for a digit group (absent or empty is 0).</summary>
        private static int N(Group g) => g.Success && g.Length > 0 ? Saturate(g.Value) : 0;

        private static readonly Regex EasterRx =
            Rx("^(easter|orthodox)(?: ([-+]?[0-9]{1,2}) ?(?:days?|d)?)?");

        private static CalendarParseResult Easter(string s)
        {
            var m = EasterRx.Match(s);
            if (!m.Success) return CalendarParseResult.NoMatch;
            var offset = m.Groups[2].Success ? int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) : 0;
            return CalendarParseResult.Match(m.Length, new EasterNode(m.Groups[1].Value, offset));
        }

        private static readonly Regex EquinoxRx = Rx(
            "^([Mm]arch|[Jj]une|[Ss]eptember|[Dd]ecember) (?:equinox|solstice)(?: in ([^\\s]*|[+-][0-9]{2}:[0-9]{2}))?");

        private static CalendarParseResult Equinox(string s)
        {
            var m = EquinoxRx.Match(s);
            if (!m.Success) return CalendarParseResult.NoMatch;
            var tz = m.Groups[2].Success && m.Groups[2].Length > 0 ? m.Groups[2].Value : "GMT";
            return CalendarParseResult.Match(m.Length, new EquinoxNode(m.Groups[1].Value.ToLowerInvariant(), tz));
        }

        private static readonly Dictionary<string, int> HebrewMonths = new()
        {
            ["Nisan"] = 1, ["Iyyar"] = 2, ["Sivan"] = 3, ["Tamuz"] = 4, ["Av"] = 5, ["Elul"] = 6,
            ["Tishrei"] = 7, ["Cheshvan"] = 8, ["Kislev"] = 9, ["Tevet"] = 10, ["Shvat"] = 11,
            ["AdarII"] = 13, ["Adar"] = 12
        };

        private static readonly Regex HebrewRx =
            Rx($"^0?([0-9]{{1,2}}) ({string.Join('|', HebrewMonths.Keys)})(?: 0*([0-9]{{1,}}))?");

        private static CalendarParseResult Hebrew(string s)
        {
            var m = HebrewRx.Match(s);
            if (!m.Success) return CalendarParseResult.NoMatch;
            return CalendarParseResult.Match(m.Length,
                new HebrewNode(N(m.Groups[1]), HebrewMonths[m.Groups[2].Value], N(m.Groups[3])));
        }

        private static readonly string[] HijriMonths =
        [
            "Muharram", "Safar", "Rabi al-awwal", "Rabi al-thani", "Jumada al-awwal", "Jumada al-thani",
            "Rajab", "Shaban", "Ramadan", "Shawwal", "Dhu al-Qidah", "Dhu al-Hijjah"
        ];

        private static readonly Regex HijriRx =
            Rx($"^0?([0-9]{{1,2}}) ({string.Join('|', HijriMonths)})(?: 0*([0-9]{{1,}}))?");

        private static CalendarParseResult Hijri(string s)
        {
            var m = HijriRx.Match(s);
            if (!m.Success) return CalendarParseResult.NoMatch;
            return CalendarParseResult.Match(m.Length,
                new HijriNode(N(m.Groups[1]), Array.IndexOf(HijriMonths, m.Groups[2].Value) + 1, N(m.Groups[3])));
        }

        private static readonly Regex JulianRx = Rx("^julian (?:0*([0-9]{1,4})-)?0?([0-9]{1,2})-0?([0-9]{1,2})");

        private static CalendarParseResult Julian(string s)
        {
            var m = JulianRx.Match(s);
            if (!m.Success) return CalendarParseResult.NoMatch;
            return CalendarParseResult.Match(m.Length, new JulianNode(N(m.Groups[1]), N(m.Groups[2]), N(m.Groups[3])));
        }

        private static readonly string[] JalaaliMonths =
        [
            "Farvardin", "Ordibehesht", "Khordad", "Tir", "Mordad", "Shahrivar", "Mehr", "Aban", "Azar", "Dey",
            "Bahman", "Esfand"
        ];

        private static readonly Regex JalaaliRx =
            Rx($"^0?([0-9]{{1,2}}) ({string.Join('|', JalaaliMonths)})(?: 0*([0-9]{{1,}}))?");

        private static CalendarParseResult Jalaali(string s)
        {
            var m = JalaaliRx.Match(s);
            if (!m.Success) return CalendarParseResult.NoMatch;
            return CalendarParseResult.Match(m.Length,
                new JalaaliNode(N(m.Groups[1]), Array.IndexOf(JalaaliMonths, m.Groups[2].Value) + 1, N(m.Groups[3])));
        }

        private static readonly Regex ChineseSolarRx = Rx(
            "^(chinese|korean|vietnamese) (?:([0-9]+)-([0-9]{1,2})-)?([0-9]{1,2})-([0-9]{1,2}) solarterm");
        private static readonly Regex ChineseLunarRx = Rx(
            "^(chinese|korean|vietnamese) (?:([0-9]+)-([0-9]{1,2})-)?([0-9]{1,2})-([01])-([0-9]{1,2})");

        private static CalendarParseResult Chinese(string s)
        {
            var solar = ChineseSolarRx.Match(s);
            if (solar.Success)
            {
                return CalendarParseResult.Match(solar.Length, new ChineseNode(
                    solar.Groups[1].Value, N(solar.Groups[2]), N(solar.Groups[3]), 0, false,
                    N(solar.Groups[5]), N(solar.Groups[4])));
            }
            var lunar = ChineseLunarRx.Match(s);
            if (!lunar.Success) return CalendarParseResult.NoMatch;
            return CalendarParseResult.Match(lunar.Length, new ChineseNode(
                lunar.Groups[1].Value, N(lunar.Groups[2]), N(lunar.Groups[3]), N(lunar.Groups[4]),
                N(lunar.Groups[5]) != 0, N(lunar.Groups[6]), 0));
        }

        private static readonly Regex BengaliRx =
            Rx("^(bengali-revised) (?:-?0*([0-9]{1,4})-)?0?([0-9]{1,2})-0?([0-9]{1,2})");

        private static CalendarParseResult BengaliRevised(string s)
        {
            var m = BengaliRx.Match(s);
            if (!m.Success) return CalendarParseResult.NoMatch;
            return CalendarParseResult.Match(m.Length,
                new BengaliRevisedNode(N(m.Groups[2]), N(m.Groups[3]), N(m.Groups[4])));
        }

        private static readonly Regex TibetanRx = Rx(
            "^(tibetan|mongolian|bhutanese) (?:([0-9]+)-([0-9]{1,2})-)?([0-9]{1,2})-([01])-([0-9]{1,2})(?:-([01]))?");

        private static CalendarParseResult Tibetan(string s)
        {
            var m = TibetanRx.Match(s);
            if (!m.Success) return CalendarParseResult.NoMatch;
            return CalendarParseResult.Match(m.Length, new TibetanNode(
                m.Groups[1].Value, N(m.Groups[2]), N(m.Groups[3]), N(m.Groups[4]), N(m.Groups[5]) != 0,
                N(m.Groups[6]), N(m.Groups[7]) != 0));
        }
    }
}
