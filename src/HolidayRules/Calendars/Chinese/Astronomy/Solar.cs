namespace HolidayRules.Calendars.Chinese.Astronomy;

/// <summary>Port of astronomia's <c>solar.js</c> (<c>trueVSOP87</c>, <c>apparentVSOP87</c>, <c>aberration</c>): Meeus chapter 25.</summary>
internal static class Solar
{
    /// <summary>
    /// The true geometric position of the sun as ecliptic coordinates, by full VSOP87, at the equator and equinox of
    /// date in the FK5 frame; without nutation or aberration.
    /// </summary>
    public static Coord TrueVSOP87(PlanetPosition planet, double jde)
    {
        var (lon, lat, range) = planet.Position(jde);
        var s = lon + Math.PI;
        // FK5 correction.
        var lambdaP = AstroBase.Horner(AstroBase.J2000Century(jde), s, -1.397 * Math.PI / 180, -0.00031 * Math.PI / 180);
        var sLambdaP = Math.Sin(lambdaP);
        var cLambdaP = Math.Cos(lambdaP);
        var deltaBeta = 0.03916 / 3600 * Math.PI / 180 * (cLambdaP - sLambdaP);
        // (25.9) p. 166
        lon = AstroBase.Pmod(s - 0.09033 / 3600 * Math.PI / 180, 2 * Math.PI);
        lat = deltaBeta - lat;
        return new Coord(lon, lat, range);
    }

    /// <summary>
    /// The apparent position of the sun as ecliptic coordinates, by VSOP87, including nutation and aberration:
    /// longitude and latitude in radians, range in AU.
    /// </summary>
    public static Coord ApparentVSOP87(PlanetPosition planet, double jde)
    {
        var (lon, lat, range) = TrueVSOP87(planet, jde);
        var deltaPsi = Nutation.InLongitude(jde);
        var a = Aberration(range);
        lon = lon + deltaPsi + a;
        return new Coord(lon, lat, range);
    }

    // (25.10) p. 167, the low precision formula.
    private static double Aberration(double range) => -20.4898 / 3600 * Math.PI / 180 / range;
}
