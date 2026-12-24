using System.Numerics;

namespace ManimSharp.Core;

public interface ICoordinateSystem
{
    Range X { get; }
    Range Y { get; }
    Vector3 C2P(float x, float y);
}

/// <summary>Where a Riemann rectangle reads its height.</summary>
public enum RiemannSample { Left, Middle, Right }

/// <summary>Graphs and the things drawn on them. Nothing is added to the scene for you.</summary>
public static class Graphing
{
    public static VMobject Plot(this ICoordinateSystem axes, Func<float, float> f, float? from = null,
                                float? to = null, int segments = 200)
    {
        var (a, b) = (from ?? axes.X.Min, to ?? axes.X.Max);
        var (low, high) = (axes.Y.Min - 1e-4f, axes.Y.Max + 1e-4f);
        var graph = new VMobject { StrokeColor = Rgba.Blue };
        var drawing = false;
        bool Visible(float y) => float.IsFinite(y) && y >= low && y <= high;

        for (var i = 0; i < segments; i++)
        {
            var x0 = float.Lerp(a, b, (float)i / segments);
            var x1 = float.Lerp(a, b, (float)(i + 1) / segments);
            float y0 = f(x0), ym = f((x0 + x1) / 2), y1 = f(x1);
            if (!(Visible(y0) && Visible(ym) && Visible(y1))) { drawing = false; continue; }

            var start = axes.C2P(x0, y0);
            var end = axes.C2P(x1, y1);
            if (!drawing) graph.StartNewPath(start);
            // Choose the handle so the curve passes through the midpoint.
            graph.AddQuadTo(2 * axes.C2P((x0 + x1) / 2, ym) - (start + end) / 2, end);
            drawing = true;
        }
        return graph;
    }

    public static VMobject PlotParametric(this ICoordinateSystem axes, Func<float, Vector2> f,
                                          float from, float to, int segments = 200) =>
        new ParametricCurve(t => { var p = f(t); return axes.C2P(p.X, p.Y); }, from, to, segments);

    public static VMobject PlotImplicit(this ICoordinateSystem axes, Func<float, float, float> f,
                                        int resolution = 200)
    {
        var curve = new ImplicitCurve(f, axes.X, axes.Y, resolution);
        curve.ApplyFunction(p => axes.C2P(p.X, p.Y));
        return curve;
    }

    /// <summary>The shaded region between a graph and another graph (the x axis by default).</summary>
    public static VMobject Area(this ICoordinateSystem axes, Func<float, float> f, float from, float to,
                                Func<float, float>? below = null, float opacity = 0.5f, int segments = 100)
    {
        below ??= _ => 0;
        var area = new VMobject { StrokeWidth = 0, FillColor = Rgba.Blue, FillOpacity = opacity };
        float At(int i) => float.Lerp(from, to, (float)i / segments);

        area.StartNewPath(axes.C2P(from, f(from)));
        for (var i = 1; i <= segments; i++) area.AddLineTo(axes.C2P(At(i), f(At(i))));
        for (var i = segments; i >= 0; i--) area.AddLineTo(axes.C2P(At(i), below(At(i))));
        return area.ClosePath();
    }

    public static VGroup RiemannRectangles(this ICoordinateSystem axes, Func<float, float> f, float from,
        float to, float dx = 0.5f, RiemannSample sample = RiemannSample.Left)
    {
        var count = Math.Max(1, (int)MathF.Round((to - from) / dx));
        var width = (to - from) / count;
        var offset = sample switch { RiemannSample.Left => 0f, RiemannSample.Middle => 0.5f, _ => 1f };
        var bars = new VGroup();
        for (var i = 0; i < count; i++)
        {
            var x = from + i * width;
            var y = f(x + offset * width);
            bars.Add(new Polygon(axes.C2P(x, 0), axes.C2P(x + width, 0), axes.C2P(x + width, y), axes.C2P(x, y))
            { StrokeColor = Rgba.Black, StrokeWidth = 2, FillOpacity = 0.8f });
        }
        for (var i = 0; i < count; i++)
            ((VMobject)bars.Submobjects[i]).FillColor =
                Rgba.Lerp(Rgba.Blue, Rgba.Green, count == 1 ? 0 : (float)i / (count - 1));
        return bars;
    }

    public static float Slope(Func<float, float> f, float x, float h = 1e-2f) => (f(x + h) - f(x - h)) / (2 * h);

    public static Line TangentLine(this ICoordinateSystem axes, Func<float, float> f, float x, float length = 4)
    {
        const float h = 1e-2f;
        var along = Vector3.Normalize(axes.C2P(x + h, f(x + h)) - axes.C2P(x - h, f(x - h)));
        var point = axes.C2P(x, f(x));
        return new Line(point - along * length / 2, point + along * length / 2) { StrokeColor = Rgba.Yellow };
    }

    /// <summary>The line through the graph at x and x + dx.</summary>
    public static Line SecantLine(this ICoordinateSystem axes, Func<float, float> f, float x, float dx,
                                  float length = 4)
    {
        var a = axes.C2P(x, f(x));
        var b = axes.C2P(x + dx, f(x + dx));
        var along = Vector3.Normalize(b - a);
        var middle = (a + b) / 2;
        return new Line(middle - along * length / 2, middle + along * length / 2) { StrokeColor = Rgba.Pink };
    }

    public static DashedLine DropLine(this ICoordinateSystem axes, float x, float y) =>
        new(axes.C2P(x, 0), axes.C2P(x, y));

    public static DashedLine AcrossLine(this ICoordinateSystem axes, float x, float y) =>
        new(axes.C2P(0, y), axes.C2P(x, y));
}

/// <summary>The path traced by a function of one variable.</summary>
public class ParametricCurve : VMobject
{
    public ParametricCurve(Func<float, Vector3> f, float from, float to, int segments = 200)
    {
        var drawing = false;
        static bool Finite(Vector3 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);
        for (var i = 0; i < segments; i++)
        {
            var t0 = float.Lerp(from, to, (float)i / segments);
            var t1 = float.Lerp(from, to, (float)(i + 1) / segments);
            Vector3 a = f(t0), m = f((t0 + t1) / 2), b = f(t1);
            if (!(Finite(a) && Finite(m) && Finite(b))) { drawing = false; continue; }
            if (!drawing) StartNewPath(a);
            AddQuadTo(2 * m - (a + b) / 2, b);
            drawing = true;
        }
    }
}

public class FunctionGraph : ParametricCurve
{
    public FunctionGraph(Func<float, float> f, float from = -7, float to = 7, int segments = 200)
        : base(x => new(x, f(x), 0), from, to, segments) => StrokeColor = Rgba.Yellow;
}

/// <summary>The curve f(x, y) = 0.</summary>
public class ImplicitCurve : VMobject
{
    public ImplicitCurve(Func<float, float, float> f, Range x, Range y, int resolution = 200)
    {
        var n = resolution;
        float Xs(int i) => float.Lerp(x.Min, x.Max, (float)i / n);
        float Ys(int j) => float.Lerp(y.Min, y.Max, (float)j / n);
        var values = new float[n + 1, n + 1];
        for (var i = 0; i <= n; i++)
            for (var j = 0; j <= n; j++) values[i, j] = f(Xs(i), Ys(j));

        // Each crossing sits on one grid edge; cells join crossings in pairs.
        var points = new Dictionary<(int I, int J, bool Up), Vector3>();
        var links = new Dictionary<(int, int, bool), List<(int, int, bool)>>();

        (int, int, bool)? Cross(int i, int j, bool up)
        {
            var (i2, j2) = up ? (i, j + 1) : (i + 1, j);
            float a = values[i, j], b = values[i2, j2];
            if (!float.IsFinite(a) || !float.IsFinite(b) || a > 0 == b > 0) return null;
            var t = a / (a - b);
            points[(i, j, up)] = Vector3.Lerp(new(Xs(i), Ys(j), 0), new(Xs(i2), Ys(j2), 0), t);
            return (i, j, up);
        }

        void Join((int, int, bool) a, (int, int, bool) b)
        {
            (links.TryGetValue(a, out var la) ? la : links[a] = []).Add(b);
            (links.TryGetValue(b, out var lb) ? lb : links[b] = []).Add(a);
        }

        for (var i = 0; i < n; i++)
            for (var j = 0; j < n; j++)
            {
                var found = new[] { Cross(i, j, false), Cross(i + 1, j, true), Cross(i, j + 1, false), Cross(i, j, true) }
                    .Where(c => c is not null).Select(c => c!.Value).ToList();
                for (var k = 0; k + 1 < found.Count; k += 2) Join(found[k], found[k + 1]);
            }

        // Follow the links into long paths: open ends first, then closed loops.
        foreach (var start in links.Keys.OrderBy(k => links[k].Count).ToList())
        {
            if (links[start].Count == 0) continue;
            StartNewPath(points[start]);
            var at = start;
            while (links[at].Count > 0)
            {
                var next = links[at][0];
                links[at].Remove(next);
                links[next].Remove(at);
                AddLineTo(points[next]);
                at = next;
            }
        }
    }
}

public class NumberLine : VGroup
{
    public Range Range { get; }

    public NumberLine(Range range, float? length = null, float tickSize = 0.1f, bool includeTip = false)
    {
        Range = range;
        var half = (length ?? range.Length) / 2;
        var line = new Line(new(-half, 0, 0), new(half, 0, 0)) { StrokeWidth = 2 };
        Add(line);
        var ticks = new VMobject { StrokeWidth = 2 };
        foreach (var t in range.Ticks())
        {
            var p = N2P(t);
            ticks.StartNewPath(p - new Vector3(0, tickSize, 0)).AddLineTo(p + new Vector3(0, tickSize, 0));
        }
        Add(ticks);
        if (includeTip) Add(new ArrowTip(new(half + 0.25f, 0, 0), Vector3.UnitX));
    }

    /// <summary>Number to point.</summary>
    public Vector3 N2P(float number)
    {
        var line = Submobjects[0];
        return Vector3.Lerp(line.Start, line.End, (number - Range.Min) / Range.Length);
    }

    /// <summary>Point to the number nearest to it on the line.</summary>
    public float P2N(Vector3 point)
    {
        var line = Submobjects[0];
        var along = line.End - line.Start;
        return Range.Min + Vector3.Dot(point - line.Start, along) / along.LengthSquared() * Range.Length;
    }
}

public class UnitInterval(float length = 10) : NumberLine(new Range(0, 1, 0.1f), length);

/// <summary>A number plane whose points are complex numbers.</summary>
public class ComplexPlane(int halfWidth = 7, int halfHeight = 4) : NumberPlane(halfWidth, halfHeight)
{
    public Vector3 N2P(Complex z) => C2P((float)z.Real, (float)z.Imaginary);

    public Complex P2N(Vector3 point)
    {
        var c = P2C(point);
        return new(c.X, c.Y);
    }
}

/// <summary>Moves every point as a complex function would, taking the screen origin as zero.</summary>
public class ApplyComplexFunction(Mobject target, Func<Complex, Complex> f) : ApplyPointwise(target, p =>
{
    var z = f(new Complex(p.X, p.Y));
    return new((float)z.Real, (float)z.Imaginary, p.Z);
});

public class ComplexValueTracker(Complex value = default) : VMobject
{
    public Complex Value { get; set; } = value;
}

public class ChangeComplexValue(ComplexValueTracker tracker, Complex to) : Animation(tracker)
{
    private Complex _from;
    public override void Begin() => _from = tracker.Value;
    public override void Interpolate(float alpha) => tracker.Value = _from + (to - _from) * alpha;
}

/// <summary>A tracker that changes by equal ratios in equal times. Values must be positive.</summary>
public class ExponentialValueTracker(float value = 1) : ValueTracker(value)
{
    public override float Between(float from, float to, float alpha) => from * MathF.Pow(to / from, alpha);
}

public class BarChart : VGroup
{
    private readonly float _max;

    public BarChart(float[] values, float? max = null, float width = 8, float height = 4)
    {
        _max = max ?? MathF.Max(values.Max(), 1e-6f);
        float left = -width / 2, bottom = -height / 2, slot = width / values.Length;
        Add(new Line(new(left, bottom, 0), new(left + width, bottom, 0)),
            new Line(new(left, bottom, 0), new(left, bottom + height, 0)));
        var bars = new VGroup();
        for (var i = 0; i < values.Length; i++)
        {
            var bar = new Rectangle(slot * 0.6f, 1) { FillOpacity = 0.8f, StrokeWidth = 2 };
            bar.Shift(new(left + slot * (i + 0.5f), bottom, 0));
            bar.FillColor = Rgba.Lerp(Rgba.Blue, Rgba.Yellow, values.Length == 1 ? 0 : (float)i / (values.Length - 1));
            bars.Add(bar);
        }
        Add(bars);
        SetValues(values);
    }

    public VGroup Bars => (VGroup)Submobjects[2];

    /// <summary>Changes the bar heights at once; wrap it in Animate to show the change.</summary>
    public BarChart SetValues(params float[] values)
    {
        var axis = Submobjects[1];
        var up = (axis.End - axis.Start) / _max;
        var floor = Submobjects[0].Start.Y;
        for (var i = 0; i < Math.Min(values.Length, Bars.Submobjects.Count); i++)
        {
            var bar = Bars[i];
            var (min, max) = bar.Bounds();
            var top = floor + values[i] * up.Y;
            bar.SetAsCorners(new(max.X, top, 0), new(min.X, top, 0), new(min.X, floor, 0),
                             new(max.X, floor, 0), new(max.X, top, 0));
        }
        return this;
    }
}

/// <summary>A square standing for all outcomes, cut into regions by probability.</summary>
public class SampleSpace : VGroup
{
    public SampleSpace(float width = 3, float height = 3) =>
        Add(new Rectangle(width, height) { StrokeWidth = 2 });

    public VMobject Whole => (VMobject)Submobjects[0];

    /// <summary>
    /// Cuts a region in the given proportions, along Dir.Right or Dir.Down. The last piece takes what is left.
    /// </summary>
    public VGroup Divide(Vector3 direction, float[] proportions, Mobject? region = null)
    {
        var (min, max) = (region ?? Whole).Bounds();
        var across = MathF.Abs(direction.X) > 0;
        var all = proportions.Append(MathF.Max(0, 1 - proportions.Sum())).Where(p => p > 1e-6f).ToArray();
        var pieces = new VGroup();
        var done = 0f;
        for (var i = 0; i < all.Length; i++)
        {
            float a = done, b = done += all[i];
            var piece = across
                ? new Rectangle((max.X - min.X) * (b - a), max.Y - min.Y)
                    .Shift(new(min.X + (max.X - min.X) * (a + b) / 2, (min.Y + max.Y) / 2, 0))
                : new Rectangle(max.X - min.X, (max.Y - min.Y) * (b - a))
                    .Shift(new((min.X + max.X) / 2, max.Y - (max.Y - min.Y) * (a + b) / 2, 0));
            piece.StrokeWidth = 2;
            piece.FillOpacity = 0.7f;
            piece.FillColor = Rgba.Lerp(Rgba.Blue, Rgba.Green, all.Length == 1 ? 0 : (float)i / (all.Length - 1));
            pieces.Add(piece);
        }
        Add(pieces);
        return pieces;
    }
}
