namespace HolidayRules.Calendars.Chinese.Astronomy;

/// <summary>
/// Port of astronomia's <c>julian.js</c> as the Chinese calendar uses it: <c>CalendarGregorian</c> (always the
/// proleptic Gregorian calendar, a fractional day) with <c>CalendarToJD</c> and <c>JDToCalendar</c>.
/// </summary>
internal sealed class Julian
{
    // Index m holds the days before month m in a common year (index 0 unused).
    private static readonly int[] DaysOfYear = [0, 0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334];

    public int Year { get; set; }

    public int Month { get; set; }

    /// <summary>Day of the month with the time of day as a fraction (may drop below 1 after removing ΔT).</summary>
    public double Day { get; set; }

    /// <summary><c>new CalendarGregorian(year, month, day)</c>.</summary>
    public Julian(int year = 0, int month = 1, double day = 1)
    {
        Year = year;
        Month = month;
        Day = day;
    }

    /// <summary>A new calendar set from a Julian ephemeris day (<c>new CalendarGregorian().fromJDE(jde)</c>).</summary>
    public static Julian FromJDE(double jde) => new Julian().SetFromJDE(jde);

    /// <summary>The calendar date as a decimal year.</summary>
    public double ToYear()
    {
        var (_, f) = AstroBase.Modf(Day);
        var n = DayOfYear() - 1 + f;
        var days = LeapYearGregorian(Year) ? 366 : 365;
        return Year + n / days;
    }

    public double ToJD() => CalendarToJD(Year, Month, Day, isJulian: false);

    public Julian SetFromJD(double jd)
    {
        (Year, Month, Day) = JDToCalendar(jd, isJulian: false);
        return this;
    }

    public Julian SetFromJDE(double jde)
    {
        SetFromJD(jde);
        var dT = DeltaT.Seconds(ToYear()); // in seconds
        Day -= dT / 86400;
        return this;
    }

    /// <summary>The Julian ephemeris day; like the JS, this adds ΔT to <see cref="Day"/> first.</summary>
    public double ToJDE()
    {
        var dT = DeltaT.Seconds(ToYear()); // in seconds
        Day += dT / 86400;
        return ToJD();
    }

    /// <summary>
    /// <c>toDate().getTime()</c>: milliseconds since 1970-01-01 UTC of the proleptic Gregorian date, the day fraction
    /// added in milliseconds.
    /// </summary>
    public double ToUnixMilliseconds() =>
        DaysFromCivil(Year, Month) * 86400000d + JsMath.Round((Day - 1) * 86400000);

    // DayOfYearGregorian(y, m, d): the whole day only.
    private double DayOfYear()
    {
        var k = LeapYearGregorian(Year) && Month > 1 ? 1 : 0;
        return k + DaysOfYear[Month] + Math.Truncate(Day);
    }

    public static bool LeapYearGregorian(int y) => (y % 4 == 0 && y % 100 != 0) || y % 400 == 0;

    /// <summary>Calendar date to Julian day, (7.1) p. 61.</summary>
    public static double CalendarToJD(double y, double m, double d, bool isJulian)
    {
        double b = 0;
        if (m < 3)
        {
            y--;
            m += 12;
        }

        if (!isJulian)
        {
            var a = AstroBase.FloorDiv(y, 100);
            b = 2 - a + AstroBase.FloorDiv(a, 4);
        }

        // (7.1) p. 61
        var jd = AstroBase.FloorDiv(36525 * Math.Truncate(y + 4716), 100)
            + (AstroBase.FloorDiv(306 * (m + 1), 10) + b)
            + d
            - 1524.5;
        return jd;
    }

    /// <summary>Julian day to calendar date (year, month, fractional day).</summary>
    public static (int Year, int Month, double Day) JDToCalendar(double jd, bool isJulian)
    {
        var (z, f) = AstroBase.Modf(jd + 0.5);
        var a = z;
        if (!isJulian)
        {
            var alpha = AstroBase.FloorDiv(z * 100 - 186721625, 3652425);
            a = z + 1 + alpha - AstroBase.FloorDiv(alpha, 4);
        }

        var b = a + 1524;
        var c = AstroBase.FloorDiv(b * 100 - 12210, 36525);
        var d = AstroBase.FloorDiv(36525 * c, 100);
        var e = Math.Truncate(AstroBase.FloorDiv((b - d) * 1e4, 306001));
        var day = Math.Truncate(b - d) - AstroBase.FloorDiv(306001 * e, 1e4) + f;
        var month = e is 14 or 15 ? e - 13 : e - 1;
        var year = month < 3 ? Math.Truncate(c) - 4715 : Math.Truncate(c) - 4716;
        return ((int)year, (int)month, day);
    }

    // Days from 1970-01-01 to the first of the month (proleptic Gregorian), as Date.UTC/setUTCFullYear count them.
    private static double DaysFromCivil(long y, int m)
    {
        y -= m <= 2 ? 1 : 0;
        var era = (y >= 0 ? y : y - 399) / 400;
        var yoe = y - era * 400;
        var doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5;
        var doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
        return era * 146097 + doe - 719468;
    }
}
