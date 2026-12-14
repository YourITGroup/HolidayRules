using System.Globalization;
using System.Numerics;

namespace HolidayRules.Calendars.Chinese.Astronomy;

// Ports of the astronomia 4.3.1 code the Chinese calendar reaches. Operations are kept in the JS order, on doubles:
// the calendar compares new moons with local midnight, so a reordered operation can move a date by a day.

/// <summary>Port of astronomia's <c>base.js</c> (the functions and constants the Chinese calendar reaches).</summary>
internal static class AstroBase
{
    /// <summary>J2000 is the Julian date corresponding to January 1.5, year 2000.</summary>
    public const double J2000 = 2451545.0;

    public const double JulianYear = 365.25;

    public const double JulianCentury = 36525;

    /// <summary>BesselianYear in days; equals mean tropical year.</summary>
    public const double BesselianYear = 365.2421988;

    /// <summary>Threshold for switching between trigonometric functions and Pythagorean approximations (10′).</summary>
    public static readonly double SmallAngle = 10 * Math.PI / 180 / 60;

    public static readonly double CosSmallAngle = Math.Cos(SmallAngle);

    /// <summary>Julian year for a Julian ephemeris day.</summary>
    public static double JDEToJulianYear(double jde) => 2000 + (jde - J2000) / JulianYear;

    /// <summary>Julian centuries since J2000 (T in many series).</summary>
    public static double J2000Century(double jde) => (jde - J2000) / JulianCentury;

    /// <summary>A positive floating-point <paramref name="x"/> mod <paramref name="y"/>.</summary>
    public static double Pmod(double x, double y)
    {
        var r = x % y;
        if (r < 0) r += y;
        return r;
    }

    /// <summary>Evaluates the polynomial with coefficients <paramref name="c"/> (constant term first) at <paramref name="x"/>.</summary>
    public static double Horner(double x, params ReadOnlySpan<double> c)
    {
        var i = c.Length - 1;
        var y = c[i];
        while (i > 0)
        {
            i--;
            y = y * x + c[i];
        }

        return y;
    }

    /// <summary>The floor of the fractional value <c>x / y</c>.</summary>
    public static double FloorDiv(double x, double y) => Math.Floor(x / y);

    /// <summary>Integer part (truncated) and absolute fractional part.</summary>
    public static (double Int, double Frac) Modf(double value)
    {
        var i = Math.Truncate(value);
        return (i, Math.Abs(value - i));
    }
}

/// <summary>Ecliptic (or equatorial) coordinates in radians, with an optional range in AU (astronomia's <c>base.Coord</c>).</summary>
internal readonly record struct Coord(double Lon, double Lat, double Range = 0);

/// <summary>JavaScript number semantics the ported code depends on.</summary>
internal static class JsMath
{
    /// <summary>JS <c>Math.round</c>: rounds .5 up toward +∞ (unlike <see cref="Math.Round(double)"/>).</summary>
    public static double Round(double x)
    {
        var f = Math.Floor(x);
        return x - f >= 0.5 ? f + 1 : f;
    }

    /// <summary>
    /// JS <c>parseFloat(x.toFixed(digits))</c>: rounds the exact binary value to <paramref name="digits"/> decimals,
    /// ties away from zero, then reads the decimal back as the nearest double.
    /// </summary>
    public static double ToFixed(double x, int digits)
    {
        if (double.IsNaN(x) || double.IsInfinity(x) || Math.Abs(x) >= 1e21) return x;

        var negative = x < 0;
        var bits = BitConverter.DoubleToInt64Bits(Math.Abs(x));
        var exponent = (int)((bits >> 52) & 0x7FF);
        var mantissa = bits & 0xFFFFFFFFFFFFFL;
        if (exponent == 0) exponent = 1;
        else mantissa |= 1L << 52;
        exponent -= 1075; // |x| = mantissa * 2^exponent

        var scaled = new BigInteger(mantissa) * BigInteger.Pow(10, digits);
        BigInteger n;
        if (exponent >= 0)
        {
            n = scaled << exponent;
        }
        else
        {
            // The nearest integer to scaled / 2^-exponent; a tie picks the larger.
            var denominator = BigInteger.One << -exponent;
            n = (scaled * 2 + denominator) / (denominator * 2);
        }

        var text = n.ToString(CultureInfo.InvariantCulture).PadLeft(digits + 1, '0');
        if (digits > 0) text = text.Insert(text.Length - digits, ".");
        return double.Parse(negative ? "-" + text : text, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
