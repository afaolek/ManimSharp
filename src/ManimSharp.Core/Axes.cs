using System.Numerics;

namespace ManimSharp.Core;

public readonly record struct Range(float Min, float Max, float Step = 1)
{
    public float Length => Max - Min;

    public IEnumerable<float> Ticks()
    {
        var (min, step) = (Min, Step);
        var first = (int)MathF.Ceiling(min / step - 1e-4f);
        var last = (int)MathF.Floor(Max / step + 1e-4f);
        return Enumerable.Range(first, Math.Max(last - first + 1, 0)).Select(i => i * step);
    }
}

public class Dot : Circle
{
    public Dot(Vector3 at = default, float radius = 0.08f) : base(radius)
    {
        StrokeWidth = 0;
        FillOpacity = 1;
        ApplyFunction(p => p + at);
    }
}

public class Axes : VMobject
{
    public Range X { get; }
    public Range Y { get; }

    public Axes(Range x, Range y, float width = 10, float height = 6)
    {
        (X, Y) = (x, y);

        // Each axis crosses the other at zero, or at the nearest edge.
        var y0 = Math.Clamp(0, y.Min, y.Max);
        var x0 = Math.Clamp(0, x.Min, x.Max);
        Vector3 At(float a, float b) => new(
            ((a - x.Min) / x.Length - 0.5f) * width,
            ((b - y.Min) / y.Length - 0.5f) * height, 0);

        var ticks = new VMobject();
        var size = new Vector3(0.08f, 0.08f, 0);
        foreach (var t in x.Ticks())
            ticks.StartNewPath(At(t, y0) - size * Vector3.UnitY)
                 .AddLineTo(At(t, y0) + size * Vector3.UnitY);
        foreach (var t in y.Ticks())
            ticks.StartNewPath(At(x0, t) - size * Vector3.UnitX)
                 .AddLineTo(At(x0, t) + size * Vector3.UnitX);

        Add(new Line(At(x.Min, y0), At(x.Max, y0)), new Line(At(x0, y.Min), At(x0, y.Max)), ticks);
    }

    /// <summary>Graph coordinates to scene point; follows the axes if they move.</summary>
    public Vector3 C2P(float x, float y)
    {
        var across = (VMobject)Submobjects[0];
        var up = (VMobject)Submobjects[1];
        return across.Points[0]
             + (x - X.Min) / X.Length * (across.Points[^1] - across.Points[0])
             + (y - Math.Clamp(0, Y.Min, Y.Max)) / Y.Length * (up.Points[^1] - up.Points[0]);
    }

    /// <summary>Graph of f, broken where it is undefined or leaves the y range.</summary>
    public VMobject Plot(Func<float, float> f, float? from = null, float? to = null, int segments = 200)
    {
        var (a, b) = (from ?? X.Min, to ?? X.Max);
        var graph = new VMobject { StrokeColor = Rgba.Blue };
        var drawing = false;
        bool Visible(float y) => float.IsFinite(y) && y >= Y.Min - 1e-4f && y <= Y.Max + 1e-4f;

        for (var i = 0; i < segments; i++)
        {
            var x0 = float.Lerp(a, b, (float)i / segments);
            var x1 = float.Lerp(a, b, (float)(i + 1) / segments);
            float y0 = f(x0), ym = f((x0 + x1) / 2), y1 = f(x1);
            if (!(Visible(y0) && Visible(ym) && Visible(y1))) { drawing = false; continue; }

            var start = C2P(x0, y0);
            var end = C2P(x1, y1);
            if (!drawing) graph.StartNewPath(start);
            // Choose the handle so the curve passes through the midpoint.
            graph.AddQuadTo(2 * C2P((x0 + x1) / 2, ym) - (start + end) / 2, end);
            drawing = true;
        }
        return graph;
    }
}
