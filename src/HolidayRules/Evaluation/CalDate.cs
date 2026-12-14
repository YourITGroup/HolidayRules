namespace HolidayRules.Evaluation;

/// <summary>
/// Port of caldate 3.0.0's <c>CalDate</c>: a mutable wall-clock date-time whose fields are normalised lazily
/// (so <c>02-29</c> in a non-leap year stays <c>02-29</c> until read, exactly as in date-holidays). Arithmetic is
/// done on a proleptic Gregorian day count, so it never throws and has no time zone. Also carries the per-date
/// flags Rule.js hangs on its dates.
/// </summary>
internal sealed class CalDate
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int Day { get; set; }
    public int Hour { get; set; }
    public int Minute { get; set; }
    public int Second { get; set; }

    /// <summary>Duration in hours.</summary>
    public double Duration { get; set; } = 24;

    // Rule.js' per-date marks.
    public bool Substitute { get; set; }
    public bool Locked { get; set; }
    public bool Filtered { get; set; }
    public int? CalendarOffsetMinutes { get; set; }
    public double? CalendarDuration { get; set; }

    /// <summary>caldate's default: 1900-01-01.</summary>
    public CalDate() : this(1900, 1, 1)
    {
    }

    /// <summary>caldate's <c>set({year, month, day, ...})</c>: missing month and day become 1.</summary>
    public CalDate(int? year, int? month, int? day, int hour = 0, int minute = 0, int second = 0)
    {
        Year = year ?? 0;
        Month = month is null or 0 ? 1 : month.Value;
        Day = day is null or 0 ? 1 : day.Value;
        Hour = hour;
        Minute = minute;
        Second = second;
    }

    /// <summary><c>new CalDate(other)</c>: copies the fields (not the Rule.js marks); a zero duration becomes 24.</summary>
    public CalDate(CalDate other)
    {
        Year = other.Year;
        Month = other.Month == 0 ? 1 : other.Month;
        Day = other.Day == 0 ? 1 : other.Day;
        Hour = other.Hour;
        Minute = other.Minute;
        Second = other.Second;
        Duration = other.Duration == 0 ? 24 : other.Duration;
    }

    private CalDate(long seconds)
    {
        var (y, m, d, h, mi, s) = FromSeconds(seconds);
        Year = y;
        Month = m;
        Day = d;
        Hour = h;
        Minute = mi;
        Second = s;
    }

    /// <summary>The instant as seconds since 1970-01-01 00:00 (wall clock), normalising overflowing fields.</summary>
    public long ToSeconds()
    {
        long y = Year;
        if (y is >= 0 and <= 99) y += 1900; // JS: new Date(year 0..99, ...) means 1900..1999
        long m0 = Month - 1;
        y += FloorDiv(m0, 12);
        var m = (int)FloorMod(m0, 12) + 1;
        var days = DaysFromCivil(y, m, 1) + (Day - 1);
        return days * 86400 + Hour * 3600L + Minute * 60L + Second;
    }

    /// <summary>The normalised fields.</summary>
    public (int Year, int Month, int Day, int Hour, int Minute, int Second) Local() => FromSeconds(ToSeconds());

    /// <summary>0 = Sunday ... 6 = Saturday.</summary>
    public int GetDay() => DayOfWeek(FloorDiv(ToSeconds(), 86400));

    /// <summary>caldate's <c>isEqualDate</c>; normalises this date first, compares the other's raw fields.</summary>
    public bool IsEqualDate(CalDate other)
    {
        Update();
        return Year == other.Year && Month == other.Month && Day == other.Day;
    }

    /// <summary>caldate's <c>setOffset</c>; <paramref name="unit"/> is <c>d</c>, <c>h</c> or <c>m</c>.</summary>
    public CalDate SetOffset(double number, char unit = 'd')
    {
        if (number != 0 && !double.IsNaN(number))
        {
            int oDay = 0, oHour = 0, oMinute, oSecond;
            if (unit == 'd')
            {
                oDay = Trunc(number);
                number -= oDay;
                number *= 24;
            }

            if (unit == 'm')
            {
                oHour = Trunc(number / 60);
                number -= oHour * 60;
            }

            if (unit is 'd' or 'h')
            {
                oHour = Trunc(number % 24);
                number -= oHour;
                number *= 60;
            }

            oMinute = Trunc(number % 60);
            number -= oMinute;
            number *= 60;
            oSecond = Trunc(number % 60);

            Day += oDay;
            Hour += oHour;
            Minute += oMinute;
            Second += oSecond;
        }

        Update();
        return this;
    }

    /// <summary>caldate's <c>setTime</c>: the holiday still ends at midnight.</summary>
    public CalDate SetTime(int hour, int minute, int second = 0)
    {
        Duration = 24 - (hour + minute / 60.0 + second / 3600.0);
        Hour = hour;
        Minute = minute;
        Second = second;
        Update();
        return this;
    }

    public CalDate SetDuration(double hours)
    {
        Duration = hours;
        return this;
    }

    /// <summary>Normalises the fields (only when a year is set, as caldate does).</summary>
    public CalDate Update()
    {
        if (Year != 0)
        {
            var (y, m, d, h, mi, s) = Local();
            Year = y;
            Month = m;
            Day = d;
            Hour = h;
            Minute = mi;
            Second = s;
        }

        return this;
    }

    /// <summary>The exclusive end: this date-time plus <see cref="Duration"/>.</summary>
    public CalDate ToEndDate() =>
        new(ToSeconds() + (long)Math.Floor(Duration * 3600 + 0.5));

    private static int Trunc(double v) => (int)Math.Truncate(v);

    private static long FloorDiv(long a, long b) => (a - FloorMod(a, b)) / b;

    private static long FloorMod(long a, long b) => ((a % b) + b) % b;

    // 1970-01-01 was a Thursday (4).
    private static int DayOfWeek(long days) => (int)FloorMod(days + 4, 7);

    // Howard Hinnant's civil-date algorithms, proleptic Gregorian.
    private static long DaysFromCivil(long y, int m, int d)
    {
        y -= m <= 2 ? 1 : 0;
        var era = (y >= 0 ? y : y - 399) / 400;
        var yoe = y - era * 400;
        var doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5 + d - 1;
        var doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
        return era * 146097 + doe - 719468;
    }

    private static (int Year, int Month, int Day, int Hour, int Minute, int Second) FromSeconds(long seconds)
    {
        var days = FloorDiv(seconds, 86400);
        var rem = (int)FloorMod(seconds, 86400);
        var z = days + 719468;
        var era = (z >= 0 ? z : z - 146096) / 146097;
        var doe = z - era * 146097;
        var yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
        var doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
        var mp = (5 * doy + 2) / 153;
        var d = (int)(doy - (153 * mp + 2) / 5 + 1);
        var m = (int)(mp < 10 ? mp + 3 : mp - 9);
        var y = yoe + era * 400 + (m <= 2 ? 1 : 0);
        return ((int)y, m, d, rem / 3600, rem % 3600 / 60, rem % 60);
    }
}
