using System.Numerics;

namespace ManimSharp.Core;

/// <summary>A solid, lit surface. Points holds a grid of vertices, not Bezier curves.</summary>
public class Surface : VMobject
{
    private static readonly Vector3 Light = Vector3.Normalize(new(-0.4f, 0.6f, 0.7f));

    private readonly int _n; // squares along each direction

    /// <summary>Squares along each direction of the grid.</summary>
    public int Resolution => _n;

    /// <summary>How the surface reflects light.</summary>
    public Material Material { get; set; } = Material.Default;

    /// <summary>A picture wrapped over the surface, such as a map on a sphere.</summary>
    public ImageMobject? Texture { get; set; }

    /// <summary>One colour for each point, set by ColorBy.</summary>
    public IReadOnlyList<Rgba>? VertexColors { get; private set; }

    /// <summary>Colours each point by its position, for example by height.</summary>
    public Surface ColorBy(Func<Vector3, Rgba> color)
    {
        VertexColors = [.. Points.Select(color)];
        return this;
    }

    public override void Interpolate(Mobject from, Mobject to, float alpha)
    {
        base.Interpolate(from, to, alpha);
        if (from is not Surface a || to is not Surface b) return;
        Texture = alpha < 0.5f ? a.Texture : b.Texture;
        if (a.VertexColors is null && b.VertexColors is null) { VertexColors = null; return; }
        VertexColors = [.. Enumerable.Range(0, Points.Count).Select(i =>
            Rgba.Lerp(a.VertexColors?[i] ?? a.FillColor, b.VertexColors?[i] ?? b.FillColor, alpha))];
    }

    /// <summary>For surfaces that are not grids.</summary>
    protected Surface()
    {
        StrokeWidth = 0;
        FillColor = Rgba.Blue;
        FillOpacity = 1;
    }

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
    public virtual IEnumerable<(int A, int B, int C)> Triangles()
    {
        for (var i = 0; i < _n; i++)
            for (var j = 0; j < _n; j++)
            {
                yield return (Index(i, j), Index(i + 1, j), Index(i + 1, j + 1));
                yield return (Index(i, j), Index(i + 1, j + 1), Index(i, j + 1));
            }
    }

    /// <summary>The place in the texture, from 0 to 1, for one point.</summary>
    public virtual Vector2 Uv(int index) =>
        new((float)(index / (_n + 1)) / _n, (float)(index % (_n + 1)) / _n);

    /// <summary>One direction facing out of the surface for each point.</summary>
    public virtual IReadOnlyList<Vector3> Normals() => [.. Enumerable.Range(0, Points.Count).Select(Normal)];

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
        var (diffuse, shine) = Material.Default.Light(normal, Vector3.Normalize(new(-0.4f, 0.6f, 0.7f)));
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

/// <summary>Lighting of a surface: light everywhere, light from the lamp, and the highlight.</summary>
public readonly record struct Material(float Ambient = 0.35f, float Diffuse = 0.65f, float Shine = 0.25f,
                                       float Sharpness = 16)
{
    public static Material Default => new(0.35f);
    public static Material Matte => new(0.4f, 0.6f, 0);
    public static Material Glossy => new(0.3f, 0.7f, 0.6f, 40);
    public static Material Flat => new(1, 0, 0);

    /// <summary>The factor for the base colour and the added highlight, for a normal and light in view axes.</summary>
    public (float Diffuse, float Shine) Light(Vector3 normal, Vector3 light)
    {
        if (normal.Z < 0) normal = -normal;
        var facing = Vector3.Dot(normal, light);
        var bounce = 2 * facing * normal - light;
        var shine = facing > 0 && Shine > 0 ? Shine * MathF.Pow(MathF.Max(bounce.Z, 0), Sharpness) : 0;
        return (Ambient + Diffuse * MathF.Max(facing, 0), shine);
    }
}
