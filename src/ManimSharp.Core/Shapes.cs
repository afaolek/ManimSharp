using System.Numerics;

namespace ManimSharp.Core;

public class Line : VMobject
{
    public Line(Vector3 start, Vector3 end) => SetAsCorners(start, end);
}

public class Polygon : VMobject
{
    public Polygon(params ReadOnlySpan<Vector3> vertices)
    {
        SetAsCorners(vertices);
        ClosePath();
    }
}

public class Square(float side = 2) : Polygon(
    new(side / 2, side / 2, 0), new(-side / 2, side / 2, 0),
    new(-side / 2, -side / 2, 0), new(side / 2, -side / 2, 0));

public class Arc : VMobject
{
    public Arc(float startAngle, float angle, float radius = 1, int curves = 8)
    {
        var step = angle / curves;
        // Handles lie where the tangents at neighbouring anchors meet.
        var handleRadius = radius / MathF.Cos(step / 2);
        StartNewPath(At(startAngle, radius));
        for (var i = 0; i < curves; i++)
        {
            var a = startAngle + i * step;
            AddQuadTo(At(a + step / 2, handleRadius), At(a + step, radius));
        }

        static Vector3 At(float a, float r) => new(r * MathF.Cos(a), r * MathF.Sin(a), 0);
    }
}

public class Circle(float radius = 1) : Arc(0, MathF.Tau, radius);
