using System.Text.Json;

namespace HolidayRules.Calendars.Chinese.Astronomy;

/// <summary>
/// Port of astronomia's <c>deltat.js</c> (<c>deltaT</c>) and the parts of <c>interpolation.js</c> it uses
/// (<c>Len3</c>, <c>len3ForInterpolateX</c>). The tables are astronomia's <c>data/deltat.js</c>, converted to the embedded
/// <c>Calendars/Data/deltat.json</c>.
/// </summary>
internal static class DeltaT
{
    private sealed record Table(double First, double Last, double[] Values, int[]? FirstYM);

    private sealed record Tables(Table Historic, Table Data, Table Prediction);

    private static readonly Lazy<Tables> Data = new(Load);

    /// <summary>ΔT = TD − UT in seconds for a decimal year.</summary>
    public static double Seconds(double dyear)
    {
        var t = Data.Value;
        double deltaT;
        if (dyear < -500)
        {
            deltaT = AstroBase.Horner((dyear - 1820) * 0.01, -20, 0, 32);
        }
        else if (dyear < 500)
        {
            deltaT = AstroBase.Horner(
                dyear * 0.01, 10583.6, -1014.41, 33.78311, -5.952053, -0.1798452, 0.022174192, 0.0090316521);
        }
        else if (dyear < 1600)
        {
            deltaT = AstroBase.Horner(
                (dyear - 1000) * 0.01, 1574.2, -556.01, 71.23472, 0.319781, -0.8503463, -0.005050998, 0.0083572073);
        }
        else if (dyear < t.Historic.First)
        {
            deltaT = AstroBase.Horner(dyear - 1600, 120, -0.9808, -0.01532, 1.0 / 7129);
        }
        else if (dyear < t.Data.First)
        {
            deltaT = Interpolate(dyear, t.Historic);
        }
        else if (dyear < t.Data.Last - 0.25)
        {
            // -0.25 ~= do not consider last 3 months in dataset
            deltaT = InterpolateData(dyear, t.Data);
        }
        else if (dyear < t.Prediction.Last)
        {
            deltaT = Interpolate(dyear, t.Prediction);
        }
        else if (dyear < 2050)
        {
            deltaT = AstroBase.Horner((dyear - 2000) / 100, 62.92, 32.217, 55.89);
        }
        else if (dyear < 2150)
        {
            deltaT = AstroBase.Horner((dyear - 1820) / 100, -205.72, 56.28, 32);
        }
        else
        {
            var u = (dyear - 1820) / 100;
            deltaT = -20 + 32 * u * u;
        }

        return deltaT;
    }

    private static double Interpolate(double dyear, Table data) =>
        Len3ForInterpolateX(dyear, data.First, data.Last, data.Values).InterpolateX(dyear);

    // The finals2000A data set has one entry per month, so the points are not equidistant; interpolate from the
    // current month over the following two points.
    private static double InterpolateData(double dyear, Table data)
    {
        var fyear = data.FirstYM![0];
        var fmonth = data.FirstYM[1];
        var (year, month, first, last) = MonthOfYear(dyear);
        var pos = 12 * (year - fyear) + (month - fmonth);
        var table = data.Values.AsSpan().Slice(pos, Math.Min(3, data.Values.Length - pos)).ToArray();
        return new Len3(first, last, table).InterpolateX(dyear);
    }

    // monthOfYear.data[0][m] = new Calendar(1999, m, 1).toYear() - 1999 (non leap year), [1] the same for 2000.
    private static readonly double[][] MonthFractions =
    [
        [
            0, 0, 0.08493150684921602, 0.16164383561635987, 0.24657534246580326, 0.3287671232876619,
            0.4136986301368779, 0.4958904109589639, 0.5808219178081799, 0.6657534246576233, 0.747945205479482,
            0.832876712328698, 0.915068493150784,
        ],
        [
            0, 0, 0.08743169398917416, 0.1639344262296163, 0.24863387978143692, 0.3306010928961314,
            0.4153005464481794, 0.49726775956287383, 0.5819672131146945, 0.6666666666667425, 0.7486338797814369,
            0.8333333333332575, 0.9153005464481794,
        ],
    ];

    private static (int Year, int Month, double First, double Last) MonthOfYear(double dyear)
    {
        var year = (int)dyear; // dyear | 0
        var f = dyear - year;
        var data = MonthFractions[Julian.LeapYearGregorian(year) ? 1 : 0];

        var month = 12;
        while (month > 0 && data[month] > f)
        {
            month--;
        }

        var first = year + data[month];
        var last = month < 11 ? year + data[month + 2] : year + 1 + data[(month + 2) % 12];
        return (year, month, first, last);
    }

    private static Len3 Len3ForInterpolateX(double x, double x1, double xN, double[] y)
    {
        var y3 = y;
        if (y.Length > 3)
        {
            var interval = (xN - x1) / (y.Length - 1);
            if (interval == 0) throw new InvalidOperationException("Argument x3 (or x5) cannot equal x1");
            var nearestX = (int)Math.Truncate((x - x1) / interval + 0.5);
            if (nearestX < 1) nearestX = 1;
            else if (nearestX > y.Length - 2) nearestX = y.Length - 2;
            y3 = y[(nearestX - 1)..(nearestX + 2)];
            xN = x1 + (nearestX + 1) * interval;
            x1 = x1 + (nearestX - 1) * interval;
        }

        return new Len3(x1, xN, y3);
    }

    /// <summary>Interpolation over three equally spaced rows (Meeus chapter 3).</summary>
    private sealed class Len3
    {
        private readonly double _y1;
        private readonly double _c;
        private readonly double _abSum;
        private readonly double _xSum;
        private readonly double _xDiff;

        public Len3(double x1, double x3, double[] y)
        {
            if (y.Length != 3) throw new InvalidOperationException("Argument y must be length 3");
            if (x3 == x1) throw new InvalidOperationException("Argument x3 (or x5) cannot equal x1");
            _y1 = y[1];
            // differences. (3.1) p. 23
            var a = y[1] - y[0];
            var b = y[2] - y[1];
            _c = b - a;
            _abSum = a + b;
            _xSum = x3 + x1;
            _xDiff = x3 - x1;
        }

        public double InterpolateX(double x)
        {
            var n = (2 * x - _xSum) / _xDiff;
            // (3.3)
            return _y1 + n * 0.5 * (_abSum + n * _c);
        }
    }

    private static Tables Load()
    {
        using var stream = typeof(DeltaT).Assembly.GetManifestResourceStream("HolidayRules.Calendars.Data.deltat.json")
            ?? throw new InvalidOperationException("The embedded table 'deltat.json' is missing.");
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        return new Tables(Read(root.GetProperty("historic")), Read(root.GetProperty("data")), Read(root.GetProperty("prediction")));

        static Table Read(JsonElement e) => new(
            e.GetProperty("first").GetDouble(),
            e.GetProperty("last").GetDouble(),
            e.GetProperty("table").EnumerateArray().Select(v => v.GetDouble()).ToArray(),
            e.TryGetProperty("firstYM", out var ym) ? ym.EnumerateArray().Select(v => v.GetInt32()).ToArray() : null);
    }
}
