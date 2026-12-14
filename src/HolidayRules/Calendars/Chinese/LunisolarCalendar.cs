using System.Collections.Concurrent;
using HolidayRules.Calendars.Chinese.Astronomy;
using HolidayRules.Evaluation;
using HolidayRules.Parsing;

namespace HolidayRules.Calendars.Chinese;

/// <summary>
/// Port of ChineseCalendarPlugin.js: Chinese, Korean and Vietnamese lunisolar dates (<c>chinese 01-0-01</c>) and solar
/// terms (<c>chinese 5-01 solarterm</c>), computed with date-chinese 2.2.2 over astronomia 4.3.1.
/// </summary>
internal sealed class LunisolarCalendar : ICalendar
{
    private static readonly ChineseCalendar Chinese = new();
    private static readonly ChineseCalendar Korean = new KoreanCalendar();
    private static readonly ChineseCalendar Vietnamese = new VietnameseCalendar();

    public string[] FnNames => ["chinese", "korean", "vietnamese"];

    public IReadOnlyList<CalendarDate> Calculate(RuleNode node, int year)
    {
        var rule = (ChineseNode)node;
        // date-chinese reads year 0 as "the year of the date's own cycle", which the plugin never sets; nothing real
        // asks for it.
        if (year < 1) return [];

        var calendar = rule.Fn switch
        {
            "korean" => Korean,
            "vietnamese" => Vietnamese,
            _ => Chinese,
        };

        CalDate date;
        if (rule.Solarterm != 0)
        {
            // new CalDate(calendar.fromJDE(calendar.solarTerm(term, year)).toGregorian()).setOffset(day - 1)
            var (y, m, d) = calendar.ToGregorian(calendar.FromJDE(calendar.SolarTerm(rule.Solarterm, year)));
            date = new CalDate(y, m, d).SetOffset(rule.Day - 1);
        }
        else
        {
            // calendar.set(cycle, year, month, leapMonth, day); calendar.fromJDE(calendar.toJDE(year)).toGregorian()
            var lunar = new ChineseDate(rule.Cycle, rule.Year, rule.Month, rule.LeapMonth, rule.Day);
            var (y, m, d) = calendar.ToGregorian(calendar.FromJDE(calendar.ToJDE(lunar, year)));
            date = new CalDate(y, m, d);
        }

        return [new CalendarDate(date.Year, date.Month, date.Day)];
    }
}

/// <summary>A date in the Chinese calendar: 60-year cycle, year of the cycle, month, leap month, day.</summary>
internal sealed record ChineseDate(int Cycle, int Year, int Month, bool Leap, int Day);

/// <summary>
/// Port of date-chinese 2.2.2's <c>CalendarChinese</c> (the conversions the plugin reaches). The JS caches results on
/// each instance, and they depend only on the calendar's time zone; here the cache belongs to the calendar and is
/// shared between calls, and the date itself is a separate <see cref="ChineseDate"/>. Times are Julian ephemeris days
/// (JDE); "midnight" is local midnight in the calendar's time zone.
/// </summary>
internal class ChineseCalendar
{
    private const double LunarOffset = MoonPhase.MeanLunarMonth / 2;
    private const double P = 180 / Math.PI;

    private readonly ConcurrentDictionary<double, double> _lon = new();
    private readonly ConcurrentDictionary<int, double> _ny = new();
    private readonly ConcurrentDictionary<int, double> _m11 = new();
    private readonly ConcurrentDictionary<int, int> _leap = new();

    /// <summary>The Chinese calendar, starting in 2636 BCE (Chalmers).</summary>
    public ChineseCalendar() : this(-2636, new Julian(-2636, 2, 15).ToJDE())
    {
    }

    protected ChineseCalendar(int epochY, double epoch)
    {
        EpochY = epochY;
        Epoch = epoch;
    }

    private int EpochY { get; }

    private double Epoch { get; }

    private static PlanetPosition Earth => PlanetPosition.Earth;

    /// <summary>The offset of the calendar's time zone from UTC, in days, at <paramref name="gcal"/>.</summary>
    protected virtual double TimeshiftUTC(Julian gcal) =>
        gcal.ToYear() >= 1929
            ? 8.0 / 24 // +8:00:00h Standard China time zone (120° East)
            : 1397.0 / 180 / 24; // +7:45:40h Beijing (116°25´ East)

    private static double ToYear(double jde) => Julian.FromJDE(jde).ToYear();

    private int YearFromEpochCycle(ChineseDate date) => EpochY + (date.Cycle - 1) * 60 + (date.Year - 1);

    /// <summary>The Chinese date at <paramref name="jde"/> (<c>fromJDE</c>).</summary>
    public ChineseDate FromJDE(double jde)
    {
        var j = Midnight(jde);
        var gc = Julian.FromJDE(j);
        if (gc.Month == 1 && gc.Day < 20) gc.Year--; // chinese new year never starts before 20/01
        return From(j, gc.Year);
    }

    // _from: common conversion from a JDE at midnight and its Gregorian year.
    private ChineseDate From(double j, int year)
    {
        var ny = NewYear(year);
        if (ny > j) ny = NewYear(year - 1);
        var nm = PreviousNewMoon(j);
        if (nm < ny) nm = ny;

        var years = 1.5 + (ny - Epoch) / AstroBase.BesselianYear;
        var cycle = 1 + (int)Math.Truncate((years - 1) / 60);
        var yearOfCycle = 1 + (int)Math.Truncate((years - 1) % 60);

        // count the months from month 11 which holds the december solstice
        var (gyear, m11) = Sui(nm);
        var leapIndex = LeapIndex(gyear);
        var m = (int)JsMath.Round((nm - m11) / MoonPhase.MeanLunarMonth);
        var leap = leapIndex > 0 && m == leapIndex;
        if (leapIndex > 0 && m >= leapIndex) m--;
        var month = (m + 10) % 12 + 1;

        var day = 1 + (int)Math.Truncate(JsMath.ToFixed(j, 3) - JsMath.ToFixed(nm, 3));
        return new ChineseDate(cycle, yearOfCycle, month, leap, day);
    }

    /// <summary>The Gregorian date of <paramref name="date"/> in the calendar's time zone (<c>toGregorian()</c>).</summary>
    public (int Year, int Month, int Day) ToGregorian(ChineseDate date)
    {
        var jde = ToJDE(date, 0);
        var gc = Julian.FromJDE(jde + 0.5); // add 0.5 as day get truncated
        return (gc.Year, gc.Month, (int)Math.Truncate(gc.Day));
    }

    /// <summary>
    /// <paramref name="date"/> as a JDE at midnight, in the sui of Gregorian year <paramref name="gyear"/>, or of the
    /// date's own cycle and year when <paramref name="gyear"/> is 0 (<c>toJDE</c>).
    /// </summary>
    public double ToJDE(ChineseDate date, int gyear)
    {
        var years = gyear != 0 ? gyear : YearFromEpochCycle(date);
        // months 11 and 12 belong to the sui which starts in `years`
        var suiYear = date.Month >= 11 ? years : years - 1;
        var leapIndex = LeapIndex(suiYear);
        var m = (date.Month + 1) % 12; // months since month 11
        if (date.Leap || (leapIndex > 0 && m >= leapIndex)) m++;
        var nm = Month11(suiYear);
        for (var i = 0; i < m; i++)
        {
            nm = NextNewMoon(Midnight(nm + LunarOffset));
        }

        return nm + date.Day - 1;
    }

    // midnight: truncate `jde` to the start of its day in the calendar's time zone.
    private double Midnight(double jde)
    {
        var gcal = Julian.FromJDE(jde);
        var ts = 0.5 - TimeshiftUTC(gcal);
        var mn = Math.Truncate(gcal.ToJD() - ts) + ts;
        mn = gcal.SetFromJD(mn).ToJDE();
        if (JsMath.ToFixed(jde, 5) == JsMath.ToFixed(mn, 5) + 1) return jde;
        return mn;
    }

    // inMajorSolarTerm(jde).term: the major solar term Z1..Z12 of the month starting at new moon `jde`.
    private int MajorSolarTerm(double jde)
    {
        var lonRad = _lon.GetOrAdd(jde, static j => Solar.ApparentVSOP87(Earth, j).Lon);
        var lon = lonRad * P - 1e-13;
        return (int)((2 + Math.Floor(lon / 30)) % 12) + 1;
    }

    // _hasNoMajorTerm: the month starting at new moon `jde` holds no major solar term.
    private bool HasNoMajorTerm(double jde)
    {
        var t1 = MajorSolarTerm(jde);
        var next = NextNewMoon(Midnight(jde + LunarOffset));
        var t2 = MajorSolarTerm(next);
        return t1 == t2;
    }

    // _month11: start of month 11, the month which holds the december solstice.
    private double Month11(int gyear) => _m11.GetOrAdd(gyear, y =>
    {
        var sue = Solstice.December2(y, Earth);
        var day = Midnight(sue);
        // previousNewMoon may return an earlier new moon; step to the last one
        var m11 = PreviousNewMoon(day);
        var next = NextNewMoon(Midnight(m11 + LunarOffset));
        while (next <= day)
        {
            m11 = next;
            next = NextNewMoon(Midnight(m11 + LunarOffset));
        }

        return m11;
    });

    // _sui: the sui (span from one month 11 to the next) which holds `jde`: its Gregorian year and start.
    private (int GYear, double M11) Sui(double jde)
    {
        var gyear = Julian.FromJDE(jde).Year;
        var m11 = Month11(gyear);
        if (m11 > jde)
        {
            gyear--;
            m11 = Month11(gyear);
        }

        return (gyear, m11);
    }

    // _leapIndex: the leap month of the sui starting in `gyear`, counted from month 11; 0 if none. Only a sui with 13
    // months has one: its first month without a major solar term.
    private int LeapIndex(int gyear) => _leap.GetOrAdd(gyear, y =>
    {
        var m11 = Month11(y);
        var next = Month11(y + 1);
        var leapIndex = 0;
        if (JsMath.Round((next - m11) / MoonPhase.MeanLunarMonth) == 13)
        {
            var nm = m11;
            for (var i = 1; i < 13; i++)
            {
                nm = NextNewMoon(Midnight(nm + LunarOffset));
                if (HasNoMajorTerm(nm))
                {
                    leapIndex = i;
                    break;
                }
            }
        }

        return leapIndex;
    });

    // nextNewMoon: the next new moon since `jde`, at midnight.
    private double NextNewMoon(double jde)
    {
        var nm = Midnight(MoonPhase.NewMoon(ToYear(jde)));
        var cnt = 0;
        while (nm < jde && cnt++ < 4)
        {
            nm = Midnight(MoonPhase.NewMoon(ToYear(jde + cnt * LunarOffset)));
        }

        return nm;
    }

    // previousNewMoon: the previous new moon since `jde`, at midnight.
    private double PreviousNewMoon(double jde)
    {
        var nm = Midnight(MoonPhase.NewMoon(ToYear(jde)));
        var cnt = 0;
        while (nm > jde && cnt++ < 4)
        {
            nm = Midnight(MoonPhase.NewMoon(ToYear(jde - cnt * LunarOffset)));
        }

        return nm;
    }

    // newYear: Chinese new year (month 1) of a Gregorian year: two months after month 11 of the previous year, one
    // more if month 11 or 12 is followed by a leap month.
    private double NewYear(int gyear) => _ny.GetOrAdd(gyear, y =>
    {
        var leapIndex = LeapIndex(y - 1);
        var months = leapIndex is 1 or 2 ? 3 : 2;
        var ny = Month11(y - 1);
        for (var i = 0; i < months; i++)
        {
            ny = NextNewMoon(Midnight(ny + LunarOffset));
        }

        return ny;
    });

    /// <summary>
    /// The JDE at midnight of jiéqì solar term <paramref name="term"/> (1..24) in Gregorian year
    /// <paramref name="gyear"/>; terms 1..3 (from <c>lìchūn</c>) are counted from the previous year's longitude.
    /// </summary>
    public double SolarTerm(int term, int gyear)
    {
        if (term <= 3) gyear--;
        var lon = (term + 20) % 24 * 15 % 360;
        var st = Solstice.Longitude(gyear, Earth, lon / P);
        return Midnight(st);
    }
}

/// <summary>Port of date-chinese's <c>CalendarKorean</c>: Seoul time, with its 20th-century changes of zone.</summary>
internal sealed class KoreanCalendar : ChineseCalendar
{
    /// <summary>The Korean calendar, starting in 2333 BCE (Dangun era).</summary>
    public KoreanCalendar() : base(-2333, new Julian(-2333, 1, 27).ToJDE())
    {
    }

    // https://en.wikipedia.org/wiki/Time_in_South_Korea: from each instant (UTC), newest first, the shift that applies.
    private static readonly (double UnixMilliseconds, double Shift)[] UtcDates =
    [
        (Ms(1961, 10, 9, 15, 0), 9.0 / 24), // 1961-10-10T00:00:00+0900, +9:00:00h (135° East)
        (Ms(1954, 3, 20, 15, 30), 8.5 / 24), // 1954-03-21T00:00:00+0830
        (Ms(1911, 12, 31, 15, 0), 9.0 / 24), // 1912-01-01T00:00:00+0900
        (Ms(1908, 3, 31, 15, 30), 8.5 / 24), // 1908-04-01T00:00:00+0830
    ];

    private static double Ms(int year, int month, int day, int hour, int minute) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    protected override double TimeshiftUTC(Julian gcal)
    {
        var date = gcal.ToUnixMilliseconds();
        foreach (var (since, shift) in UtcDates)
        {
            if (date >= since) return shift;
        }

        return 3809.0 / 450 / 24; // +8:27:52h Seoul City Hall 126°58'E
    }
}

/// <summary>Port of date-chinese's <c>CalendarVietnamese</c>: UTC+7 since 1968, China's time zone before.</summary>
internal sealed class VietnameseCalendar : ChineseCalendar
{
    protected override double TimeshiftUTC(Julian gcal) =>
        gcal.ToYear() >= 1968
            ? 7.0 / 24 // +7:00:00h
            : 8.0 / 24; // +8:00:00h Standard China time zone (120° East)
}
