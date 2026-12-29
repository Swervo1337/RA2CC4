namespace RA2CC4.Core;

public sealed class ParametricFormulaCurve
{
    private const int ValidationSteps = 256;
    private readonly string _xExpression;
    private readonly string _yExpression;
    private readonly double _tEnd;

    public double MaxInput { get; }

    private ParametricFormulaCurve(string xExpression, string yExpression)
    {
        _xExpression = xExpression;
        _yExpression = yExpression;
        var x0 = XAt(0);
        if (Math.Abs(x0) > 1e-8)
            throw new InvalidOperationException("For profile generation, x(t) must start at 0.");

        _tEnd = FindEndParameter();
        var previous = XAt(0);
        var end = XAt(_tEnd);
        if (end <= previous) throw new InvalidOperationException("x(t) must increase from 0 so it can be used as a curve input.");
        for (var i = 1; i <= ValidationSteps; i++)
        {
            var current = XAt(_tEnd * i / ValidationSteps);
            if (!(current > previous))
                throw new InvalidOperationException("x(t) must increase steadily to generate a profile.");
            previous = current;
        }
        MaxInput = end;
        if (!double.IsFinite(MaxInput) || MaxInput <= 0)
            throw new InvalidOperationException("The formula must produce a positive input range.");
        _ = YAt(_tEnd);
    }

    public static ParametricFormulaCurve Parse(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression)) throw new FormatException("Enter a coordinate pair such as (1/(1-t)-1, t+1).");
        var body = expression.Trim();
        if (body.StartsWith('(') && body.EndsWith(')')) body = body[1..^1];
        var depth = 0;
        for (var i = 0; i < body.Length; i++)
        {
            if (body[i] == '(') depth++;
            else if (body[i] == ')') depth--;
            else if (body[i] == ',' && depth == 0)
            {
                var x = body[..i].Trim();
                var y = body[(i + 1)..].Trim();
                if (x.Length == 0 || y.Length == 0) break;
                return new ParametricFormulaCurve(x, y);
            }
        }
        throw new FormatException("Enter a parametric pair as (x(t), y(t)).");
    }

    public double Evaluate(double input)
    {
        if (input <= 0) return YAt(0);
        if (input >= MaxInput) return YAt(_tEnd);
        var low = 0d;
        var high = _tEnd;
        for (var i = 0; i < 56; i++)
        {
            var middle = (low + high) * 0.5;
            if (XAt(middle) < input) low = middle;
            else high = middle;
        }
        return YAt((low + high) * 0.5);
    }

    public IReadOnlyList<(double X, double Y)> SampleParameter(int count)
    {
        count = Math.Clamp(count, 2, 4096);
        var points = new (double X, double Y)[count + 1];
        for (var i = 0; i <= count; i++)
        {
            var t = _tEnd * i / count;
            points[i] = (XAt(t), YAt(t));
        }
        return points;
    }

    public IReadOnlyList<(double X, double Y)> SampleInput(int count)
    {
        count = Math.Clamp(count, 2, 4096);
        var points = new (double X, double Y)[count + 1];
        for (var i = 0; i <= count; i++)
        {
            var fraction = i / (double)count;
            var input = MaxInput * fraction * fraction;
            points[i] = (input, Evaluate(input));
        }
        return points;
    }

    private double FindEndParameter()
    {
        var defaultEnd = 10d;
        var t = 1d;
        var convergedIntervals = 0;
        try
        {
            var startY = YAt(0);
            var previousY = YAt(t);
            var minY = Math.Min(startY, previousY);
            var maxY = Math.Max(startY, previousY);
            var previousDelta = Math.Abs(previousY - startY);
            while (t < 4096)
            {
                var nextT = t * 2;
                var x = XAt(nextT);
                var y = YAt(nextT);
                if (x > 10_000 || y > 1e30) break;
                var delta = Math.Abs(y - previousY);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
                var range = maxY - minY;
                if (range > 1e-9 && delta <= range * 0.002 && delta <= previousDelta * 0.75)
                    convergedIntervals++;
                else
                    convergedIntervals = 0;
                if (convergedIntervals >= 2) return nextT;
                previousDelta = delta;
                t = nextT;
            }
        }
        catch { }

        if (t >= defaultEnd) return defaultEnd;

        var low = 0d;
        var high = 1d;
        for (var i = 0; i < 48; i++)
        {
            var middle = (low + high) * 0.5;
            try
            {
                var x = XAt(middle);
                var y = YAt(middle);
                if (x > 0 && x <= 10_000 && y <= 1e30) low = middle;
                else high = middle;
            }
            catch { high = middle; }
        }
        var end = Math.Max(0, low - 0.01);
        if (end <= 0) throw new InvalidOperationException("Could not find a finite part of the curve between t=0 and t=1.");
        return end;
    }

    private double XAt(double t) => FormulaExpression.Evaluate(_xExpression, "t", t);
    private double YAt(double t) => FormulaExpression.Evaluate(_yExpression, "t", t);
}
