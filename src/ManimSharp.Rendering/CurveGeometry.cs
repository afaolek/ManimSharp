using System.Numerics;
using System.Runtime.InteropServices;
using ManimSharp.Core;

namespace ManimSharp.Rendering;

[StructLayout(LayoutKind.Sequential)]
internal record struct FillVertex(Vector3 Position, Vector2 Curve);

[StructLayout(LayoutKind.Sequential)]
internal record struct StrokeVertex(Vector2 Position, Vector2 Start, Vector2 Handle, Vector2 End,
    Vector3 Depths, Vector2 Radii, Vector4 StartColor, Vector4 EndColor);

/// <summary>
/// Builds the few triangles the shaders need. Each path is a list of
/// quadratic control points: anchor, handle, anchor, ...
/// </summary>
internal static class CurveGeometry
{
    private static readonly Vector2 Solid = new(0, 1);

    public static FillVertex[] Fill(List<List<Vector3>> paths)
    {
        var result = new List<FillVertex>();
        foreach (var path in paths)
            for (var i = 0; i + 2 < path.Count; i += 2)
            {
                var (a, h, c) = (path[i], path[i + 1], path[i + 2]);
                // The straight-edged polygon through the anchors...
                result.Add(new(path[0], Solid));
                result.Add(new(a, Solid));
                result.Add(new(c, Solid));
                // ...plus or minus the sliver between each chord and its curve.
                result.Add(new(a, new(0, 0)));
                result.Add(new(h, new(0.5f, 0)));
                result.Add(new(c, new(1, 1)));
            }
        return [.. result];
    }

    /// <summary>One box per curve. Colour and width are read at both ends of each piece.</summary>
    public static StrokeVertex[] Stroke(List<List<Vector3>> paths, IReadOnlyList<Rgba> colors,
        IReadOnlyList<float> widths, float scale, float opacity)
    {
        var curves = paths.Sum(p => p.Count / 2);
        if (curves == 0) return [];

        // Split curves when there are more stops than curves to carry them.
        var stops = Math.Max(colors.Count, widths.Count);
        var pieces = Math.Max(1, (int)Math.Ceiling((stops - 1) / (double)curves));
        var total = curves * pieces;

        var result = new List<StrokeVertex>();
        var k = 0;
        foreach (var path in paths)
            for (var i = 0; i + 2 < path.Count; i += 2)
                for (var j = 0; j < pieces; j++, k++)
                {
                    float t0 = (float)j / pieces, t1 = (float)(j + 1) / pieces;
                    var (p0, p1, p2) = (path[i], path[i + 1], path[i + 2]);
                    Vector3 On(float t) => Vector3.Lerp(Vector3.Lerp(p0, p1, t), Vector3.Lerp(p1, p2, t), t);
                    var first = On(t0);
                    var last = On(t1);
                    var middle = first + (Vector3.Lerp(p1, p2, t0) - Vector3.Lerp(p0, p1, t0)) * (t1 - t0);

                    float u0 = (float)k / total, u1 = (float)(k + 1) / total;
                    var radii = new Vector2(Gradient.At(widths, u0), Gradient.At(widths, u1)) * (scale / 2);
                    Vector4 Color(float u)
                    {
                        var c = Gradient.At(colors, u);
                        return new(c.R, c.G, c.B, c.A * opacity);
                    }

                    Vector2 a = Flat(first), h = Flat(middle), c = Flat(last);
                    var depths = new Vector3(first.Z, middle.Z, last.Z);
                    var radius = new Vector2(MathF.Max(radii.X, radii.Y));
                    var min = Vector2.Min(a, Vector2.Min(h, c)) - radius;
                    var max = Vector2.Max(a, Vector2.Max(h, c)) + radius;
                    var (startColor, endColor) = (Color(u0), Color(u1));

                    foreach (var corner in (ReadOnlySpan<Vector2>)
                             [min, new(max.X, min.Y), max, min, max, new(min.X, max.Y)])
                        result.Add(new(corner, a, h, c, depths, radii, startColor, endColor));
                }
        return [.. result];

        static Vector2 Flat(Vector3 v) => new(v.X, v.Y);
    }

    /// <summary>A rectangle over the shape, so that covering it touches few pixels.</summary>
    public static FillVertex[] Cover(List<List<Vector3>> paths, float margin)
    {
        var min = new Vector2(float.MaxValue);
        var max = new Vector2(float.MinValue);
        foreach (var path in paths)
            foreach (var p in path)
            {
                min = Vector2.Min(min, new(p.X, p.Y));
                max = Vector2.Max(max, new(p.X, p.Y));
            }
        min -= new Vector2(margin);
        max += new Vector2(margin);

        FillVertex At(float x, float y) => new(new(x, y, 0), Solid);
        return [At(min.X, min.Y), At(max.X, min.Y), At(max.X, max.Y),
                At(min.X, min.Y), At(max.X, max.Y), At(min.X, max.Y)];
    }
}
