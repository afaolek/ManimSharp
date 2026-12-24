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

public class Axes : VMobject, ICoordinateSystem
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

    /// <summary>The graph of a function, not yet added to the scene.</summary>
    public VMobject Plot(Func<float, float> f, float? from = null, float? to = null, int segments = 200) =>
        Graphing.Plot(this, f, from, to, segments);
}
