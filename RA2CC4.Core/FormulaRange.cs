namespace RA2CC4.Core;

public static class FormulaRange
{
    public const double AutoLimit = 4096;

    public static async Task<(double[][] Samples, bool FlatTail)> SampleAsync(
        Func<double[], Task<double[]>> evaluate, double? maximum)
    {
        if (maximum is double m && (!double.IsFinite(m) || m <= 0))
            throw new ArgumentException("Max X must be positive and finite.");

        var end = maximum ?? AutoLimit;
        var probes = Enumerable.Range(0, 769).Select(i => end * Math.Pow(2, (i - 768) / 24d))
            .Prepend(0d).Distinct().ToArray();
        var values = await evaluate(probes);
        if (!double.IsFinite(values[0]))
            values[0] = await EstimateOrigin(end, evaluate);
        var invalid = Array.FindIndex(values, y => !double.IsFinite(y));
        var flat = false;
        if (invalid > 0)
            end = await FindBoundary(probes[invalid - 1], probes[invalid], evaluate);
        else if (maximum is null)
            (end, flat) = ChooseEnd(probes, values);

        var pivot = Math.Min(1, end / 4);
        var xs = Enumerable.Range(0, 3001).Select(i => i == 3000 ? end : i <= 1000
            ? pivot * Math.Pow(i / 1000d, 4)
            : Math.Pow(Math.Sqrt(pivot) + (Math.Sqrt(end) - Math.Sqrt(pivot)) * ((i - 1000) / 2000d), 2))
            .Distinct().ToArray();
        var ys = await evaluate(xs);
        ys[0] = values[0];
        invalid = Array.FindIndex(ys, y => !double.IsFinite(y));
        var count = invalid < 0 ? xs.Length : invalid;
        var samples = xs.Take(count).Select((x, i) => new[] { x, ys[i] }).ToList();
        if (invalid > 0)
        {
            flat = false;
            var boundary = await FindBoundary(xs[invalid - 1], xs[invalid], evaluate);
            if (boundary > xs[invalid - 1])
                samples.Add([boundary, (await evaluate([boundary]))[0]]);
        }
        if (samples.Count < 32) throw new InvalidOperationException("The curve needs a finite interval starting at X = 0.");
        return (samples.ToArray(), flat);
    }

    private static async Task<double> EstimateOrigin(double end, Func<double[], Task<double[]>> evaluate)
    {
        var scale = Math.Min(1, end);
        var y = await evaluate([scale * 1e-4, scale * 1e-8, scale * 1e-12, scale * 1e-16]);
        if (y.All(double.IsFinite))
        {
            if (y[2] == y[3]) return y[3];
            var ratio = (y[3] - y[2]) / (y[2] - y[1]);
            var previous = (y[2] - y[1]) / (y[1] - y[0]);
            if (ratio >= 0 && ratio < 1 && previous >= 0 && previous < 1)
            {
                var limit = y[3] + (y[3] - y[2]) * ratio / (1 - ratio);
                var check = y[2] + (y[2] - y[1]) * previous / (1 - previous);
                var tolerance = 1e-9 * y.Max(v => Math.Abs(v));
                if (double.IsFinite(limit) && Math.Abs(limit - check) <= tolerance)
                    return Math.Abs(limit) <= tolerance ? 0 : limit;
            }
        }
        throw new InvalidOperationException("Could not estimate a finite value as X approaches 0 from the right.");
    }

    private static async Task<double> FindBoundary(double low, double high, Func<double[], Task<double[]>> evaluate)
    {
        for (var pass = 0; pass < 7; pass++)
        {
            var xs = Enumerable.Range(1, 63).Select(i => low + (high - low) * (i / 64d)).ToArray();
            if (xs[0] <= low || xs[^1] >= high) break;
            var ys = await evaluate(xs);
            var index = Array.FindIndex(ys, y => !double.IsFinite(y));
            if (index >= 0) high = xs[index];
            if (index != 0) low = xs[index < 0 ? xs.Length - 1 : index - 1];
        }
        return low;
    }

    private static (double, bool) ChooseEnd(double[] x, double[] y)
    {
        var last = x.Length - 1;
        var span = y.Max() - y.Min();
        if (span == 0) return (1, true);
        var first = last;
        while (first > 0 && Math.Abs(y[first - 1] - y[last]) <= span * 1e-6) first--;
        if (first <= last - 24)
            return (x[first + 1], true);

        var slope = (y[last] - y[last - 24]) / (x[last] - x[last - 24]);
        first = last;
        while (first > 0 && Math.Abs(y[first - 1] - y[last] + slope * (x[last] - x[first - 1])) <= span * 1e-12)
            first--;
        if (first <= last - 24)
            return (Math.Max(1, x[first + 4]), false);
        return (AutoLimit, false);
    }
}
