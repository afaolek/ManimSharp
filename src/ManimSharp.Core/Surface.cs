using System.Numerics;

namespace ManimSharp.Core;

/// <summary>A solid, lit surface. Points holds a grid of vertices, not Bezier curves.</summary>
public class Surface : VMobject
{
    private static readonly Vector3 Light = Vector3.Normalize(new(-0.4f, 0.6f, 0.7f));

    private readonly int _n; // squares along each direction

    public Surface(Func<float, float, Vector3> at, Range u, Range v, int resolution = 60)
    {
        _n = resolution;
        for (var i = 0; i <= _n; i++)
            for (var j = 0; j <= _n; j++)
                Points.Add(at(float.Lerp(u.Min, u.Max, (float)i / _n),
                              float.Lerp(v.Min, v.Max, (float)j / _n)));
        StrokeWidth = 0;
        FillColor = Rgba.Blue;
        FillOpacity = 1;
    }

    /// <summary>The surface z = f(x, y).</summary>
    public static Surface Graph(Func<float, float, float> f, Range x, Range y, int resolution = 60) =>
        new((a, b) => new(a, b, f(a, b)), x, y, resolution);

    private int Index(int i, int j) => i * (_n + 1) + j;

    /// <summary>Vertex indices, three per triangle.</summary>
    public IEnumerable<(int A, int B, int C)> Triangles()
    {
        for (var i = 0; i < _n; i++)
            for (var j = 0; j < _n; j++)
            {
                yield return (Index(i, j), Index(i + 1, j), Index(i + 1, j + 1));
                yield return (Index(i, j), Index(i + 1, j + 1), Index(i, j + 1));
            }
    }

    public Vector3 Normal(int index)
    {
        var (i, j) = (index / (_n + 1), index % (_n + 1));

        Vector3 At(int a, int b)
        {
            var du = Points[Index(Math.Min(a + 1, _n), b)] - Points[Index(Math.Max(a - 1, 0), b)];
            var dv = Points[Index(a, Math.Min(b + 1, _n))] - Points[Index(a, Math.Max(b - 1, 0))];
            return Vector3.Cross(du, dv);
        }

        var normal = At(i, j);
        // At a pole a whole edge meets in one point, so borrow the neighbouring row.
        if (normal.LengthSquared() < 1e-12f)
            normal = At(Math.Clamp(i, 1, _n - 1), Math.Clamp(j, 1, _n - 1));
        return normal.LengthSquared() < 1e-12f ? Vector3.UnitZ : Vector3.Normalize(normal);
    }

    /// <summary>Lights both sides. The normal is in view coordinates.</summary>
    public static Rgba Shade(Vector3 normal, Rgba color)
    {
        if (normal.Z < 0) normal = -normal;
        var facing = Vector3.Dot(normal, Light);
        var diffuse = 0.35f + 0.65f * MathF.Max(facing, 0);
        var bounce = 2 * facing * normal - Light;
        var shine = facing > 0 ? 0.25f * MathF.Pow(MathF.Max(bounce.Z, 0), 16) : 0;
        float Lit(float c) => Math.Clamp(c * diffuse + shine, 0, 1);
        return new(Lit(color.R), Lit(color.G), Lit(color.B), color.A);
    }

    /// <summary>Reveals the surface along its first direction.</summary>
    public override void BecomePartial(VMobject source, float from, float to)
    {
        var all = source.Points.ToArray();
        Vector3 At(float row, int j)
        {
            var i = Math.Min((int)row, _n - 1);
            return Vector3.Lerp(all[Index(i, j)], all[Index(i + 1, j)], row - i);
        }

        var (low, high) = (Math.Clamp(from, 0, 1) * _n, Math.Clamp(to, 0, 1) * _n);
        for (var i = 0; i <= _n; i++)
            for (var j = 0; j <= _n; j++)
                Points[Index(i, j)] = At(Math.Clamp(i, low, MathF.Max(low, high)), j);
    }

    /// <summary>A mesh of the surface z = f(x, y).</summary>
    public static VMobject Wireframe(Func<float, float, float> f, Range x, Range y, int samples = 40)
    {
        var mesh = new VMobject { StrokeWidth = 0 };

        VMobject Curve(Func<float, Vector3> at)
        {
            var line = new VMobject { StrokeColor = Rgba.White, StrokeWidth = 1 };
            line.SetAsCorners([.. Enumerable.Range(0, samples + 1).Select(i => at((float)i / samples))]);
            return line;
        }

        foreach (var a in x.Ticks())
            mesh.Add(Curve(t => { var b = float.Lerp(y.Min, y.Max, t); return new(a, b, f(a, b)); }));
        foreach (var b in y.Ticks())
            mesh.Add(Curve(t => { var a = float.Lerp(x.Min, x.Max, t); return new(a, b, f(a, b)); }));
        return mesh;
    }
}
