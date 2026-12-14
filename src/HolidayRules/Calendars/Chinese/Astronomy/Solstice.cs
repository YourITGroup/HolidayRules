namespace HolidayRules.Calendars.Chinese.Astronomy;

/// <summary>Port of astronomia's <c>solstice.js</c> (<c>december2</c>, <c>longitude</c>): Meeus chapter 27, accurate to a second.</summary>
internal static class Solstice
{
    // table 27.a - for years from -1000 to +1000
    private static readonly double[] Mc0 = [1721139.29189, 365242.1374, 0.06134, 0.00111, -0.00071];
    private static readonly double[] Jc0 = [1721233.25401, 365241.72562, -0.05323, 0.00907, 0.00025];
    private static readonly double[] Sc0 = [1721325.70455, 365242.49558, -0.11677, -0.00297, 0.00074];
    private static readonly double[] Dc0 = [1721414.39987, 365242.88257, -0.00769, -0.00933, -0.00006];

    // table 27.b - for years from +1000 to +3000
    private static readonly double[] Mc2 = [2451623.80984, 365242.37404, 0.05169, -0.00411, -0.00057];
    private static readonly double[] Jc2 = [2451716.56767, 365241.62603, 0.00325, 0.00888, -0.0003];
    private static readonly double[] Sc2 = [2451810.21715, 365242.01767, -0.11575, 0.00337, 0.00078];
    private static readonly double[] Dc2 = [2451900.05952, 365242.74049, -0.06223, -0.00823, 0.00032];

    /// <summary>The JDE of the December solstice of <paramref name="year"/>.</summary>
    public static double December2(double year, PlanetPosition planet) => Longitude(year, planet, Math.PI * 3 / 2);

    /// <summary>The JDE in <paramref name="year"/> at which the geocentric solar longitude is <paramref name="lon"/> radians.</summary>
    public static double Longitude(double year, PlanetPosition planet, double lon)
    {
        double[][] ct;
        if (year < 1000)
        {
            ct = [Mc0, Jc0, Sc0, Dc0];
        }
        else
        {
            ct = [Mc2, Jc2, Sc2, Dc2];
            year -= 2000;
        }

        lon %= Math.PI * 2;

        double[] c;
        if (lon < Math.PI / 2) c = ct[0];
        else if (lon < Math.PI) c = ct[1];
        else if (lon < Math.PI * 3 / 2) c = ct[2];
        else c = ct[3];

        return Eq2(year, planet, lon, c);
    }

    private static double Eq2(double year, PlanetPosition planet, double lon, double[] c)
    {
        var j0 = AstroBase.Horner(year * 0.001, c);

        for (;;)
        {
            var a = Solar.ApparentVSOP87(planet, j0);
            var correction = 58 * Math.Sin(lon - a.Lon); // (27.1) p. 180
            j0 += correction;
            if (Math.Abs(correction) < 0.000005) break;
        }

        return j0;
    }
}
