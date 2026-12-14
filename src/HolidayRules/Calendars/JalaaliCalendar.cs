using HolidayRules.Evaluation;
using HolidayRules.Parsing;

namespace HolidayRules.Calendars;

/// <summary>
/// Port of JalaaliCalendarPlugin.js over jalaali-js 2.0.1 (Borkowski's algorithm, Jalaali years -61..3177; a year
/// outside that gives no dates where jalaali-js throws).
/// </summary>
internal sealed class JalaaliCalendar : ICalendar
{
    private const int MinYear = -61;
    private const int MaxYear = 3177;
    private static readonly int[] Breaks =
    [
        -61, 9, 38, 199, 426, 686, 756, 818, 1111, 1181, 1210, 1635, 2060, 2097, 2192, 2262, 2324, 2394, 2456, 3178,
    ];

    public string[] FnNames => ["jalaali"];

    public IReadOnlyList<CalendarDate> Calculate(RuleNode node, int year)
    {
        var jalaali = (JalaaliNode)node;

        // toJalaali(year, 1, 1).jy: 1 January falls before Nowruz, so the Jalaali year is gy - 622.
        var nowruzYear = year - 622;
        if (nowruzYear is < MinYear or > MaxYear) return [];
        if (jalaali.Year != 0 && nowruzYear != jalaali.Year) return [];

        var jy = jalaali.Year != 0 ? jalaali.Year : nowruzYear;
        var (gy, gm, gd) = ToGregorian(jy, jalaali.Month, jalaali.Day);
        var date = new CalDate(gy, gm, gd);
        return [new CalendarDate(date.Year, date.Month, date.Day)];
    }

    private static (int Year, int Month, int Day) ToGregorian(int jy, int jm, int jd) => D2G(J2D(jy, jm, jd));

    private static long J2D(int jy, int jm, int jd)
    {
        var (gy, march) = JalCalShort(jy);
        return G2D(gy, 3, march) + (jm - 1) * 31 - Div(jm, 7) * (jm - 7) + jd - 1;
    }

    private static (int Gy, int March) JalCalShort(int jy)
    {
        var gy = jy + 621;
        var leapJ = -14;
        var jp = Breaks[0];
        var jump = 0;
        for (var i = 1; i < Breaks.Length; i++)
        {
            var jm = Breaks[i];
            jump = jm - jp;
            if (jy < jm) break;
            leapJ += Div(jump, 33) * 8 + Div(Mod(jump, 33), 4);
            jp = jm;
        }

        var n = jy - jp;
        leapJ += Div(n, 33) * 8 + Div(Mod(n, 33) + 3, 4);
        if (Mod(jump, 33) == 4 && jump - n == 4) leapJ++;

        var leapG = Div(gy, 4) - Div((Div(gy, 100) + 1) * 3, 4) - 150;
        return (gy, 20 + leapJ - leapG);
    }

    private static long G2D(int gy, int gm, int gd)
    {
        long d = Div((gy + Div(gm - 8, 6) + 100100) * 1461L, 4)
            + Div(153 * Mod(gm + 9, 12) + 2, 5) + gd - 34840408;
        return d - Div(Div(gy + 100100 + Div(gm - 8, 6), 100) * 3L, 4) + 752;
    }

    private static (int Year, int Month, int Day) D2G(long jdn)
    {
        var j = 4 * jdn + 139361631;
        j += Div(Div(4 * jdn + 183187720, 146097) * 3, 4) * 4 - 3908;
        var i = Div(Mod(j, 1461), 4) * 5 + 308;
        var gd = (int)(Div(Mod(i, 153), 5) + 1);
        var gm = (int)(Mod(Div(i, 153), 12) + 1);
        var gy = (int)(Div(j, 1461) - 100100 + Div(8 - gm, 6));
        return (gy, gm, gd);
    }

    // JS ~~(a / b): truncating division; mod keeps the sign of the divisor's complement as jalaali-js does.
    private static int Div(int a, int b) => a / b;

    private static long Div(long a, long b) => a / b;

    private static int Mod(int a, int b) => a - a / b * b;

    private static long Mod(long a, long b) => a - a / b * b;
}
