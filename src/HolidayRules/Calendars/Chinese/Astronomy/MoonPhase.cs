namespace HolidayRules.Calendars.Chinese.Astronomy;

/// <summary>Port of astronomia's <c>moonphase.js</c> (<c>meanLunarMonth</c>, <c>newMoon</c>): Meeus chapter 49.</summary>
internal static class MoonPhase
{
    private const double Ck = 1 / 1236.85;
    private const double D2R = Math.PI / 180;

    /// <summary>Mean synodic lunar month in days.</summary>
    public const double MeanLunarMonth = 29.530588861;

    // new coefficients
    private static readonly double[] Nc =
    [
        -0.4072, 0.17241, 0.01608, 0.01039, 0.00739, -0.00514, 0.00208, -0.00111, -0.00057, 0.00056, -0.00042,
        0.00042, 0.00038, -0.00024, -0.00017, -0.00007, 0.00004, 0.00004, 0.00003, 0.00003, -0.00003, 0.00003,
        -0.00002, -0.00002, 0.00002,
    ];

    // additional corrections
    private static readonly double[] Ac =
    [
        0.000325, 0.000165, 0.000164, 0.000126, 0.00011, 0.000062, 0.00006, 0.000056, 0.000047, 0.000042, 0.00004,
        0.000037, 0.000035, 0.000023,
    ];

    // (49.1) p. 349
    private static double Mean(double t) =>
        AstroBase.Horner(t, 2451550.09766, 29.530588861 / Ck, 0.00015437, -0.00000015, 0.00000000073);

    // k at the quarter q nearest decimal year y.
    private static double Snap(double y, double q)
    {
        var k = (y - 2000) * 12.3685; // (49.2) p. 350
        return Math.Floor(k - q + 0.5) + q;
    }

    /// <summary>The JDE of the New Moon nearest the decimal year <paramref name="year"/>.</summary>
    public static double NewMoon(double year)
    {
        var m = new Mp(year, 0);
        return Mean(m.T) + m.Nfc(Nc) + m.A();
    }

    private sealed class Mp
    {
        private readonly double[] _a = new double[14];
        private readonly double _e;
        private readonly double _m;
        private readonly double _mPrime;
        private readonly double _f;
        private readonly double _omega;

        public double T { get; }

        public Mp(double y, double q)
        {
            var k = Snap(y, q);
            var t = T = k * Ck; // (49.3) p. 350
            _e = AstroBase.Horner(t, 1, -0.002516, -0.0000074);
            _m = AstroBase.Horner(t, 2.5534 * D2R, 29.1053567 * D2R / Ck, -0.0000014 * D2R, -0.00000011 * D2R);
            _mPrime = AstroBase.Horner(
                t, 201.5643 * D2R, 385.81693528 * D2R / Ck, 0.0107582 * D2R, 0.00001238 * D2R, -0.000000058 * D2R);
            _f = AstroBase.Horner(
                t, 160.7108 * D2R, 390.67050284 * D2R / Ck, -0.0016118 * D2R, -0.00000227 * D2R, 0.000000011 * D2R);
            _omega = AstroBase.Horner(t, 124.7746 * D2R, -1.56375588 * D2R / Ck, 0.0020672 * D2R, 0.00000215 * D2R);
            _a[0] = 299.7 * D2R + 0.107408 * D2R * k - 0.009173 * t * t;
            _a[1] = 251.88 * D2R + 0.016321 * D2R * k;
            _a[2] = 251.83 * D2R + 26.651886 * D2R * k;
            _a[3] = 349.42 * D2R + 36.412478 * D2R * k;
            _a[4] = 84.66 * D2R + 18.206239 * D2R * k;
            _a[5] = 141.74 * D2R + 53.303771 * D2R * k;
            _a[6] = 207.17 * D2R + 2.453732 * D2R * k;
            _a[7] = 154.84 * D2R + 7.30686 * D2R * k;
            _a[8] = 34.52 * D2R + 27.261239 * D2R * k;
            _a[9] = 207.19 * D2R + 0.121824 * D2R * k;
            _a[10] = 291.34 * D2R + 1.844379 * D2R * k;
            _a[11] = 161.72 * D2R + 24.198154 * D2R * k;
            _a[12] = 239.56 * D2R + 25.513099 * D2R * k;
            _a[13] = 331.55 * D2R + 3.592518 * D2R * k;
        }

        // New-moon (or full-moon) periodic corrections.
        public double Nfc(double[] c)
        {
            double m = _m, mp = _mPrime, e = _e, f = _f, om = _omega;
            return c[0] * Math.Sin(mp) +
                c[1] * Math.Sin(m) * e +
                c[2] * Math.Sin(2 * mp) +
                c[3] * Math.Sin(2 * f) +
                c[4] * Math.Sin(mp - m) * e +
                c[5] * Math.Sin(mp + m) * e +
                c[6] * Math.Sin(2 * m) * e * e +
                c[7] * Math.Sin(mp - 2 * f) +
                c[8] * Math.Sin(mp + 2 * f) +
                c[9] * Math.Sin(2 * mp + m) * e +
                c[10] * Math.Sin(3 * mp) +
                c[11] * Math.Sin(m + 2 * f) * e +
                c[12] * Math.Sin(m - 2 * f) * e +
                c[13] * Math.Sin(2 * mp - m) * e +
                c[14] * Math.Sin(om) +
                c[15] * Math.Sin(mp + 2 * m) +
                c[16] * Math.Sin(2 * (mp - f)) +
                c[17] * Math.Sin(3 * m) +
                c[18] * Math.Sin(mp + m - 2 * f) +
                c[19] * Math.Sin(2 * (mp + f)) +
                c[20] * Math.Sin(mp + m + 2 * f) +
                c[21] * Math.Sin(mp - m + 2 * f) +
                c[22] * Math.Sin(mp - m - 2 * f) +
                c[23] * Math.Sin(3 * mp + m) +
                c[24] * Math.Sin(4 * mp);
        }

        // Additional periodic corrections.
        public double A()
        {
            double a = 0;
            for (var i = 0; i < Ac.Length; i++)
            {
                a += Ac[i] * Math.Sin(_a[i]);
            }

            return a;
        }
    }
}
