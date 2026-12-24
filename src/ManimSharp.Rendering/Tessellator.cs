using System.Numerics;
using ManimSharp.Core;

namespace ManimSharp.Rendering;

/// <summary>Turns Bezier paths into triangles.</summary>
internal static class Tessellator
{
    private const int StepsPerCurve = 16;
    private const int DiscSides = 12;

    public static List<List<Vector3>> Flatten(VMobject v)
    {
        var lines = new List<List<Vector3>>();
        foreach (var path in v.Subpaths())
        {
            if (path.Count < 3) continue;
            var line = new List<Vector3> { path[0] };
            for (var i = 0; i + 2 < path.Count; i += 2)
                for (var s = 1; s <= StepsPerCurve; s++)
                    line.Add(VMobject.Evaluate(path[i], path[i + 1], path[i + 2],
                                               (float)s / StepsPerCurve));
            lines.Add(line);
        }
        return lines;
    }

    /// <summary>A triangle fan per subpath. The stencil test sorts out concavity and holes.</summary>
    public static List<Vector3> Fill(List<List<Vector3>> lines)
    {
        var triangles = new List<Vector3>();
        foreach (var line in lines)
            for (var i = 1; i + 1 < line.Count; i++)
                triangles.AddRange([line[0], line[i], line[i + 1]]);
        return triangles;
    }

    /// <summary>A quad per segment, with a disc at each point for round joins and caps.</summary>
    public static List<Vector3> Stroke(List<List<Vector3>> lines, float width)
    {
        var triangles = new List<Vector3>();
        var radius = width / 2;
        foreach (var line in lines)
        {
            for (var i = 0; i < line.Count; i++)
            {
                var p = line[i];
                for (var s = 0; s < DiscSides; s++)
                    triangles.AddRange([p, p + Rim(s), p + Rim(s + 1)]);

                if (i + 1 == line.Count) continue;
                var q = line[i + 1];
                var d = q - p;
                if (d.LengthSquared() < 1e-12f) continue;
                var n = Vector3.Normalize(new Vector3(-d.Y, d.X, 0)) * radius;
                triangles.AddRange([p + n, p - n, q + n, q + n, p - n, q - n]);
            }
        }
        return triangles;

        Vector3 Rim(int s)
        {
            var a = MathF.Tau * s / DiscSides;
            return new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * radius;
        }
    }
}
