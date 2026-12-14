using System.Text.Json;

namespace HolidayRules.Calendars.Chinese.Astronomy;

/// <summary>
/// Port of astronomia's <c>planetposition.js</c> (<c>Planet.position</c> for VSOP87B data) and the part of
/// <c>precess.js</c> it uses (<c>eclipticPosition</c> from J2000 without proper motion, <c>EclipticPrecessor</c>).
/// The only planet is Earth: astronomia's <c>data/vsop87Bearth.js</c>, embedded as <c>Calendars/Data/vsop87Bearth.json</c>.
/// </summary>
internal sealed class PlanetPosition
{
    private static readonly Lazy<PlanetPosition> LazyEarth = new(() => Load("HolidayRules.Calendars.Data.vsop87Bearth.json"));

    // Series by power of τ; each term is [A, B, C] for A·cos(B + C·τ).
    private readonly double[][][] _l;
    private readonly double[][][] _b;
    private readonly double[][][] _r;

    private PlanetPosition(double[][][] l, double[][][] b, double[][][] r)
    {
        _l = l;
        _b = b;
        _r = r;
    }

    /// <summary>VSOP87B Earth.</summary>
    public static PlanetPosition Earth => LazyEarth.Value;

    /// <summary>
    /// Heliocentric ecliptic position at the equinox and ecliptic of date: longitude and latitude in radians, range
    /// in AU.
    /// </summary>
    public Coord Position(double jde)
    {
        var t = AstroBase.J2000Century(jde);
        var tau = t * 0.1;
        var lon = AstroBase.Pmod(Sum(tau, _l), 2 * Math.PI);
        var lat = Sum(tau, _b);
        var range = Sum(tau, _r);

        // type 'B': precess from J2000 to the date.
        var (toLon, toLat) = EclipticPositionFrom2000(lon, lat, AstroBase.JDEToJulianYear(jde));
        return new Coord(toLon, toLat, range);
    }

    private static double Sum(double t, double[][][] series)
    {
        var coeffs = new double[series.Length];
        for (var x = 0; x < series.Length; x++)
        {
            coeffs[x] = 0;
            var terms = series[x];
            for (var y = terms.Length - 1; y >= 0; y--)
            {
                var term = terms[y];
                coeffs[x] += term[0] * Math.Cos(term[1] + term[2] * t);
            }
        }

        return AstroBase.Horner(t, coeffs);
    }

    // precess.js constants
    private const double D = Math.PI / 180;
    private const double S = D / 3600;

    // coefficients from (21.5) p. 136, for epochFrom = 2000
    private static readonly double[] EtaT = [47.0029 * S, -0.03302 * S, 0.00006 * S];
    private static readonly double[] PiT = [174.876384 * D, -869.8089 * S, 0.03536 * S];
    private static readonly double[] PT = [5029.0966 * S, 1.11113 * S, -0.000006 * S];

    // eclipticPosition(eclFrom, 2000, epochTo): new EclipticPrecessor(2000, epochTo).precess(eclFrom).
    private static (double Lon, double Lat) EclipticPositionFrom2000(double lon, double lat, double epochTo)
    {
        const double epochFrom = 2000;
        var t = (epochTo - epochFrom) * 0.01;
        var pi = AstroBase.Horner(t, PiT);
        var p = AstroBase.Horner(t, PT) * t;
        var eta = AstroBase.Horner(t, EtaT) * t;
        var sEta = Math.Sin(eta);
        var cEta = Math.Cos(eta);

        // (21.7) p. 137
        var sBeta = Math.Sin(lat);
        var cBeta = Math.Cos(lat);
        var sd = Math.Sin(pi - lon);
        var cd = Math.Cos(pi - lon);
        var a = cEta * cBeta * sd - sEta * sBeta;
        var b = cBeta * cd;
        var c = cEta * sBeta + sEta * cBeta * sd;
        var toLon = p + pi - Math.Atan2(a, b);
        var toLat = c < AstroBase.CosSmallAngle
            ? Math.Asin(c)
            : Math.Acos(double.Hypot(a, b)); // near pole
        return (toLon, toLat);
    }

    private static PlanetPosition Load(string resourceName)
    {
        using var stream = typeof(PlanetPosition).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"The embedded table '{resourceName}' is missing.");
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        return new PlanetPosition(Read(root.GetProperty("L")), Read(root.GetProperty("B")), Read(root.GetProperty("R")));

        static double[][][] Read(JsonElement series) => series.EnumerateArray()
            .Select(power => power.EnumerateArray()
                .Select(term => term.EnumerateArray().Select(v => v.GetDouble()).ToArray())
                .ToArray())
            .ToArray();
    }
}
