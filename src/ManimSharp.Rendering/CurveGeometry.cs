using System.Numerics;
using System.Runtime.InteropServices;

namespace ManimSharp.Rendering;

[StructLayout(LayoutKind.Sequential)]
internal record struct FillVertex(Vector3 Position, Vector2 Curve);

[StructLayout(LayoutKind.Sequential)]
internal record struct StrokeVertex(Vector2 Position, Vector2 Start, Vector2 Handle, Vector2 End, Vector3 Depths);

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

    /// <summary>One box per curve, big enough to hold its stroke.</summary>
    public static StrokeVertex[] Stroke(List<List<Vector3>> paths, float radius)
    {
        var result = new List<StrokeVertex>();
        foreach (var path in paths)
            for (var i = 0; i + 2 < path.Count; i += 2)
            {
                Vector2 a = Flat(path[i]), h = Flat(path[i + 1]), c = Flat(path[i + 2]);
                var depths = new Vector3(path[i].Z, path[i + 1].Z, path[i + 2].Z);
                var min = Vector2.Min(a, Vector2.Min(h, c)) - new Vector2(radius);
                var max = Vector2.Max(a, Vector2.Max(h, c)) + new Vector2(radius);

                foreach (var corner in (ReadOnlySpan<Vector2>)
                         [min, new(max.X, min.Y), max, min, max, new(min.X, max.Y)])
                    result.Add(new(corner, a, h, c, depths));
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
