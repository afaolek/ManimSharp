using System.Numerics;

namespace ManimSharp.Core;

internal static class Solid
{
    /// <summary>Two unit directions at right angles to the given one and to each other.</summary>
    public static (Vector3 A, Vector3 B) Across(Vector3 along)
    {
        var helper = MathF.Abs(along.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX;
        var a = Vector3.Normalize(Vector3.Cross(helper, along));
        return (a, Vector3.Cross(Vector3.Normalize(along), a));
    }
}

public class Sphere(float radius = 1, int resolution = 40) : Surface(
    (u, v) => radius * new Vector3(MathF.Sin(v) * MathF.Cos(u), MathF.Sin(v) * MathF.Sin(u), MathF.Cos(v)),
    new Range(0, MathF.Tau), new Range(0, MathF.PI), resolution);

/// <summary>The curved side of a cylinder, along the z axis.</summary>
public class Cylinder(float radius = 1, float height = 2, int resolution = 32) : Surface(
    (u, v) => new(radius * MathF.Cos(u), radius * MathF.Sin(u), v),
    new Range(0, MathF.Tau), new Range(-height / 2, height / 2), resolution);

public class Cone(float radius = 1, float height = 2, int resolution = 32) : Surface(
    (u, v) => new(radius * (1 - v) * MathF.Cos(u), radius * (1 - v) * MathF.Sin(u), (v - 0.5f) * height),
    new Range(0, MathF.Tau), new Range(0, 1), resolution);

public class Torus(float ringRadius = 2, float tubeRadius = 0.6f, int resolution = 40) : Surface(
    (u, v) => new((ringRadius + tubeRadius * MathF.Cos(v)) * MathF.Cos(u),
                  (ringRadius + tubeRadius * MathF.Cos(v)) * MathF.Sin(u), tubeRadius * MathF.Sin(v)),
    new Range(0, MathF.Tau), new Range(0, MathF.Tau), resolution);

public class Disk3D(float radius = 1, int resolution = 32) : Surface(
    (u, v) => new(v * MathF.Cos(u), v * MathF.Sin(u), 0),
    new Range(0, MathF.Tau), new Range(0, radius), resolution);

/// <summary>A flat lit square, or any parallelogram given its centre and two sides.</summary>
public class Square3D : Surface
{
    public Square3D(float side = 2, int resolution = 8)
        : this(Vector3.Zero, Vector3.UnitX * side, Vector3.UnitY * side, resolution) { }

    public Square3D(Vector3 centre, Vector3 across, Vector3 up, int resolution = 8)
        : base((u, v) => centre + u * across + v * up, new Range(-0.5f, 0.5f), new Range(-0.5f, 0.5f), resolution) { }
}

/// <summary>A solid box made of six lit faces.</summary>
public class Prism : VGroup
{
    public Prism(float width = 3, float depth = 2, float height = 1)
    {
        Vector3 x = new(width, 0, 0), y = new(0, depth, 0), z = new(0, 0, height);
        Add(new Square3D(z / 2, x, y), new Square3D(-z / 2, x, -y),
            new Square3D(x / 2, y, z), new Square3D(-x / 2, -y, z),
            new Square3D(y / 2, -x, z), new Square3D(-y / 2, x, z));
    }
}

public class Cube(float side = 2) : Prism(side, side, side);

/// <summary>A box made of flat outlined faces, whose edges you can see.</summary>
public class VPrism : VGroup
{
    public VPrism(float width = 3, float depth = 2, float height = 1)
    {
        foreach (var face in new Prism(width, depth, height).Submobjects.Cast<Surface>())
        {
            var n = face.Resolution + 1;
            Add(new Polygon(face.Points[0], face.Points[n * (n - 1)], face.Points[n * n - 1], face.Points[n - 1])
            { FillColor = Rgba.Blue, FillOpacity = 0.75f, StrokeWidth = 2 });
        }
    }
}

public class VCube(float side = 2) : VPrism(side, side, side);

public class Dodecahedron : VGroup
{
    public Dodecahedron(float radius = 1.5f)
    {
        var g = (1 + MathF.Sqrt(5)) / 2;
        var corners = new List<Vector3>();
        var faces = new List<Vector3>();
        float[] signs = [-1, 1];
        foreach (var a in signs)
            foreach (var b in signs)
            {
                foreach (var c in signs) corners.Add(new(a, b, c));
                corners.AddRange([new(0, a / g, b * g), new(a / g, b * g, 0), new(a * g, 0, b / g)]);
                faces.AddRange([new(0, a * g, b), new(a, 0, b * g), new(a * g, b, 0)]);
            }

        var scale = radius / MathF.Sqrt(3);
        foreach (var normal in faces)
        {
            var five = corners.OrderByDescending(p => Vector3.Dot(p, normal)).Take(5).ToList();
            var centre = five.Aggregate(Vector3.Add) / 5;
            var (u, v) = Solid.Across(normal);
            Add(new Polygon([.. five.OrderBy(p => MathF.Atan2(Vector3.Dot(p - centre, v), Vector3.Dot(p - centre, u)))
                                    .Select(p => p * scale)])
            { FillColor = Rgba.Blue, FillOpacity = 0.75f, StrokeWidth = 2 });
        }
    }
}

/// <summary>A solid rod between two points.</summary>
public class Line3D : Surface
{
    public Line3D(Vector3 start, Vector3 end, float radius = 0.03f)
        : base(Rod(start, end, radius), new Range(0, MathF.Tau), new Range(0, 1), 16) { }

    private static Func<float, float, Vector3> Rod(Vector3 start, Vector3 end, float radius)
    {
        var (a, b) = Solid.Across(end - start);
        return (u, v) => Vector3.Lerp(start, end, v) + radius * (MathF.Cos(u) * a + MathF.Sin(u) * b);
    }
}

public class Arrow3D : VGroup
{
    public Arrow3D(Vector3 start, Vector3 end, float radius = 0.04f, float tip = 0.3f)
    {
        var along = Vector3.Normalize(end - start);
        var neck = end - along * tip;
        var (a, b) = Solid.Across(along);
        var head = new Surface((u, v) => Vector3.Lerp(neck, end, v) + radius * 3 * (1 - v) *
            (MathF.Cos(u) * a + MathF.Sin(u) * b), new Range(0, MathF.Tau), new Range(0, 1), 16)
        { FillColor = Rgba.White };
        Add(new Line3D(start, neck, radius) { FillColor = Rgba.White }, head);
    }
}

/// <summary>Grid lines lying on a surface.</summary>
public class SurfaceMesh : VGroup
{
    public SurfaceMesh(Surface surface, int uLines = 16, int vLines = 12, Rgba? color = null)
    {
        var n = surface.Resolution;
        VMobject Curve(Func<int, int> index)
        {
            var line = new VMobject { StrokeColor = color ?? Rgba.White, StrokeWidth = 1 };
            line.SetAsCorners([.. Enumerable.Range(0, n + 1).Select(k => surface.Points[index(k)])]);
            return line;
        }
        for (var i = 0; i < uLines; i++)
        {
            var row = (int)MathF.Round((float)i * n / Math.Max(uLines - 1, 1));
            Add(Curve(k => row * (n + 1) + k));
        }
        for (var j = 0; j < vLines; j++)
        {
            var column = (int)MathF.Round((float)j * n / Math.Max(vLines - 1, 1));
            Add(Curve(k => k * (n + 1) + column));
        }
    }
}
