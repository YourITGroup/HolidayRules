namespace HolidayRules.Calendars.Chinese.Astronomy;

/// <summary>
/// Port of astronomia's <c>nutation.js</c> (<c>nutation</c>, nutation in longitude only: the solar position needs
/// no Δε): Meeus chapter 22, 1980 IAU theory, terms &lt; .0003″ neglected.
/// </summary>
internal static class Nutation
{
    // Table 22.A: d, m, n, f, ω, s0, s1 (the c0, c1 columns feed Δε only).
    private static readonly double[][] Table22A =
    [
        [0, 0, 0, 0, 1, -171996, -174.2],
        [-2, 0, 0, 2, 2, -13187, -1.6],
        [0, 0, 0, 2, 2, -2274, -0.2],
        [0, 0, 0, 0, 2, 2062, 0.2],
        [0, 1, 0, 0, 0, 1426, -3.4],
        [0, 0, 1, 0, 0, 712, 0.1],
        [-2, 1, 0, 2, 2, -517, 1.2],
        [0, 0, 0, 2, 1, -386, -0.4],
        [0, 0, 1, 2, 2, -301, 0],
        [-2, -1, 0, 2, 2, 217, -0.5],
        [-2, 0, 1, 0, 0, -158, 0],
        [-2, 0, 0, 2, 1, 129, 0.1],
        [0, 0, -1, 2, 2, 123, 0],
        [2, 0, 0, 0, 0, 63, 0],
        [0, 0, 1, 0, 1, 63, 0.1],
        [2, 0, -1, 2, 2, -59, 0],
        [0, 0, -1, 0, 1, -58, -0.1],
        [0, 0, 1, 2, 1, -51, 0],
        [-2, 0, 2, 0, 0, 48, 0],
        [0, 0, -2, 2, 1, 46, 0],
        [2, 0, 0, 2, 2, -38, 0],
        [0, 0, 2, 2, 2, -31, 0],
        [0, 0, 2, 0, 0, 29, 0],
        [-2, 0, 1, 2, 2, 29, 0],
        [0, 0, 0, 2, 0, 26, 0],
        [-2, 0, 0, 2, 0, -22, 0],
        [0, 0, -1, 2, 1, 21, 0],
        [0, 2, 0, 0, 0, 17, -0.1],
        [2, 0, -1, 0, 1, 16, 0],
        [-2, 2, 0, 2, 2, -16, 0.1],
        [0, 1, 0, 0, 1, -15, 0],
        [-2, 0, 1, 0, 1, -13, 0],
        [0, -1, 0, 0, 1, -12, 0],
        [0, 0, 2, -2, 0, 11, 0],
        [2, 0, -1, 2, 1, -10, 0],
        [2, 0, 1, 2, 2, -8, 0],
        [0, 1, 0, 2, 2, 7, 0],
        [-2, 1, 1, 0, 0, -7, 0],
        [0, -1, 0, 2, 2, -7, 0],
        [2, 0, 0, 2, 1, -7, 0],
        [2, 0, 1, 0, 0, 6, 0],
        [-2, 0, 2, 2, 2, 6, 0],
        [-2, 0, 1, 2, 1, 6, 0],
        [2, 0, -2, 0, 1, -6, 0],
        [2, 0, 0, 0, 1, -6, 0],
        [0, -1, 1, 0, 0, 5, 0],
        [-2, -1, 0, 2, 1, -5, 0],
        [-2, 0, 0, 0, 1, -5, 0],
        [0, 0, 2, 2, 1, -5, 0],
        [-2, 0, 2, 0, 1, 4, 0],
        [-2, 1, 0, 2, 1, 4, 0],
        [0, 0, 1, -2, 0, 4, 0],
        [-1, 0, 1, 0, 0, -4, 0],
        [-2, 1, 0, 0, 0, -4, 0],
        [1, 0, 0, 0, 0, -4, 0],
        [0, 0, 1, 2, 0, 3, 0],
        [0, 0, -2, 2, 2, -3, 0],
        [-1, -1, 1, 0, 0, -3, 0],
        [0, 1, 1, 0, 0, -3, 0],
        [0, -1, 1, 2, 2, -3, 0],
        [2, -1, -1, 2, 2, -3, 0],
        [0, 0, 3, 2, 2, -3, 0],
        [2, -1, 0, 2, 2, -3, 0],
    ];

    /// <summary>Nutation in longitude (Δψ) in radians for a Julian ephemeris day.</summary>
    public static double InLongitude(double jde)
    {
        var t = AstroBase.J2000Century(jde);
        // Mean elongation of the Moon from the sun
        var d = AstroBase.Horner(t, 297.85036, 445267.11148, -0.0019142, 1.0 / 189474) * Math.PI / 180;
        // Mean anomaly of the Sun (Earth)
        var m = AstroBase.Horner(t, 357.52772, 35999.05034, -0.0001603, -1.0 / 300000) * Math.PI / 180;
        // Mean anomaly of the Moon
        var n = AstroBase.Horner(t, 134.96298, 477198.867398, 0.0086972, 1.0 / 56250) * Math.PI / 180;
        // Moon's argument of latitude
        var f = AstroBase.Horner(t, 93.27191, 483202.017538, -0.0036825, 1.0 / 327270) * Math.PI / 180;
        // Longitude of the ascending node of the Moon's mean orbit on the ecliptic
        var omega = AstroBase.Horner(t, 125.04452, -1934.136261, 0.0020708, 1.0 / 450000) * Math.PI / 180;
        double deltaPsi = 0;
        // sum in reverse order to accumulate smaller terms first
        for (var i = Table22A.Length - 1; i >= 0; i--)
        {
            var row = Table22A[i];
            var arg = row[0] * d + row[1] * m + row[2] * n + row[3] * f + row[4] * omega;
            deltaPsi += Math.Sin(arg) * (row[5] + row[6] * t);
        }

        deltaPsi *= 0.0001 / 3600 * (Math.PI / 180);
        return deltaPsi;
    }
}
