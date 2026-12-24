using System.Numerics;

namespace ManimSharp.Core;

public class Rectangle(float width = 4, float height = 2) : Polygon(
    new(width / 2, height / 2, 0), new(-width / 2, height / 2, 0),
    new(-width / 2, -height / 2, 0), new(width / 2, -height / 2, 0));

public class RoundedRectangle : VMobject
{
    public RoundedRectangle(float width = 4, float height = 2, float radius = 0.5f)
    {
        var r = Math.Clamp(radius, 0.001f, MathF.Min(width, height) / 2);
        float x = width / 2, y = height / 2;
        StartNewPath(new(x, y - r, 0));
        Corner(new(x - r, y - r, 0), 0);
        AddLineTo(new(-x + r, y, 0));
        Corner(new(-x + r, y - r, 0), MathF.PI / 2);
        AddLineTo(new(-x, -y + r, 0));
        Corner(new(-x + r, -y + r, 0), MathF.PI);
        AddLineTo(new(x - r, -y, 0));
        Corner(new(x - r, -y + r, 0), 3 * MathF.PI / 2);
        ClosePath();

        void Corner(Vector3 centre, float from)
        {
            var arc = new Arc(from, MathF.PI / 2, r, 3);
            for (var i = 0; i < arc.CurveCount; i++)
            {
                var (_, h, a) = arc.Curve(i);
                AddQuadTo(centre + h, centre + a);
            }
        }
    }
}

public class RegularPolygon(int sides = 6, float radius = 1, float startAngle = 0)
    : Polygon([.. Enumerable.Range(0, sides).Select(i =>
        radius * new Vector3(MathF.Cos(startAngle + i * MathF.Tau / sides),
                             MathF.Sin(startAngle + i * MathF.Tau / sides), 0))]);

public class Triangle(float radius = 1) : RegularPolygon(3, radius, MathF.PI / 2);

public class Ellipse : Circle
{
    public Ellipse(float width = 2, float height = 1) =>
        ApplyFunction(p => new(p.X * width / 2, p.Y * height / 2, p.Z));
}

/// <summary>A piece of a ring. Angles are in radians.</summary>
public class AnnularSector : VMobject
{
    public AnnularSector(float innerRadius = 1, float outerRadius = 2, float startAngle = 0,
                         float angle = MathF.PI / 2)
    {
        var outer = new Arc(startAngle, angle, outerRadius);
        Points.AddRange(outer.Points);
        if (innerRadius > 0)
        {
            var inner = new Arc(startAngle + angle, -angle, innerRadius);
            AddLineTo(inner.Points[0]);
            for (var i = 0; i < inner.CurveCount; i++)
            {
                var (_, h, a) = inner.Curve(i);
                AddQuadTo(h, a);
            }
        }
        else AddLineTo(Vector3.Zero);
        ClosePath();
        (FillOpacity, StrokeWidth) = (1, 0);
    }
}

public class Sector(float radius = 1, float startAngle = 0, float angle = MathF.PI / 2)
    : AnnularSector(0, radius, startAngle, angle);

public class Annulus : VMobject
{
    public Annulus(float innerRadius = 1, float outerRadius = 2)
    {
        Points.AddRange(new Arc(0, MathF.Tau, outerRadius).Points);
        var hole = new Arc(0, -MathF.Tau, innerRadius);
        StartNewPath(hole.Points[0]);
        Points.AddRange(hole.Points.Skip(1));
        (FillOpacity, StrokeWidth) = (1, 0);
    }
}

public class CubicBezier : VMobject
{
    public CubicBezier(Vector3 start, Vector3 control1, Vector3 control2, Vector3 end)
    {
        StartNewPath(start);
        AddCubicTo(control1, control2, end, 4);
    }
}

/// <summary>The arc from one point to another that turns through the given angle.</summary>
public class ArcBetweenPoints : VMobject
{
    public ArcBetweenPoints(Vector3 start, Vector3 end, float angle = MathF.PI / 2)
    {
        var chord = end - start;
        if (MathF.Abs(angle) < 1e-3f || chord.LengthSquared() < 1e-12f)
        {
            SetAsCorners(start, end);
            return;
        }
        var radius = chord.Length() / (2 * MathF.Sin(angle / 2));
        var side = Vector3.Normalize(new(-chord.Y, chord.X, 0));
        var centre = (start + end) / 2 + side * radius * MathF.Cos(angle / 2);
        var from = MathF.Atan2(start.Y - centre.Y, start.X - centre.X);
        var arc = new Arc(from, angle, MathF.Abs(radius));
        Points.AddRange(arc.Points.Select(p => p + new Vector3(centre.X, centre.Y, start.Z)));
    }
}

/// <summary>A right-angle mark.</summary>
public class Elbow : VMobject
{
    public Elbow(float size = 0.2f, float angle = 0)
    {
        SetAsCorners(new(0, size, 0), new(size, size, 0), new(size, 0, 0));
        this.Rotate(angle, about: Vector3.Zero);
    }
}

/// <summary>A filled arrow head with its point at the given place.</summary>
public class ArrowTip : Polygon
{
    public ArrowTip(Vector3 point, Vector3 direction, float size = 0.25f) : base(Corners(point, direction, size)) =>
        (FillOpacity, StrokeWidth) = (1, 0);

    private static Vector3[] Corners(Vector3 point, Vector3 direction, float size)
    {
        var along = Vector3.Normalize(direction);
        var across = new Vector3(-along.Y, along.X, 0) * size / 2;
        return [point, point - along * size + across, point - along * size - across];
    }
}

/// <summary>An arrow from the origin. (Named to avoid System.Numerics.Vector.)</summary>
public class VectorArrow(Vector3 direction) : Arrow(Vector3.Zero, direction);

public class DoubleArrow : VGroup
{
    public DoubleArrow(Vector3 start, Vector3 end, float tip = 0.25f)
    {
        var along = Vector3.Normalize(end - start);
        Add(new Line(start + along * tip, end - along * tip),
            new ArrowTip(start, -along, tip), new ArrowTip(end, along, tip));
    }
}

public class CurvedArrow : VGroup
{
    public CurvedArrow(Vector3 start, Vector3 end, float angle = MathF.PI / 2, float tip = 0.25f, bool bothEnds = false)
    {
        var full = new ArcBetweenPoints(start, end, angle);
        var length = Vector3.Distance(start, end);
        var trim = Math.Clamp(tip * 0.8f / length, 0, 0.45f);
        var shaft = new VMobject();
        shaft.BecomePartial(full, bothEnds ? trim : 0, 1 - trim);
        Add(shaft);
        if (bothEnds) Add(new ArrowTip(start, start - full.PointFromProportion(trim), tip));
        Add(new ArrowTip(end, end - full.PointFromProportion(1 - trim), tip));
    }
}

public class CurvedDoubleArrow(Vector3 start, Vector3 end, float angle = MathF.PI / 2)
    : CurvedArrow(start, end, angle, bothEnds: true);

public class DashedLine : VMobject
{
    public DashedLine(Vector3 start, Vector3 end, float dash = 0.1f, float gap = 0.08f)
    {
        var length = Vector3.Distance(start, end);
        var count = Math.Max(1, (int)MathF.Round((length + gap) / (dash + gap)));
        var size = length / (count + (count - 1) * gap / dash);
        var step = size * (1 + gap / dash);
        var along = Vector3.Normalize(end - start);
        for (var i = 0; i < count; i++)
        {
            var from = start + along * (i * step);
            StartNewPath(from).AddLineTo(from + along * size);
        }
    }
}

/// <summary>A dashed version of any path, in the same style.</summary>
public class DashedVMobject : VMobject
{
    public DashedVMobject(VMobject source, int dashes = 15, float filled = 0.5f)
    {
        const int samples = 6;
        for (var i = 0; i < dashes; i++)
        {
            Vector3 At(int k) => source.PointFromProportion((i + filled * k / samples) / dashes);
            StartNewPath(At(0));
            for (var k = 1; k <= samples; k++) AddLineTo(At(k));
        }
        (StrokeColors, StrokeWidths) = (source.StrokeColors, source.StrokeWidths);
    }
}

public class BackgroundRectangle : Rectangle
{
    public BackgroundRectangle(Mobject target, float buff = 0.1f, float opacity = 0.75f, Rgba? color = null)
        : base(target.Width + 2 * buff, target.Height + 2 * buff)
    {
        this.Shift(target.Center);
        (FillColor, FillOpacity, StrokeWidth) = (color ?? Rgba.Black, opacity, 0);
    }
}

public static class BackgroundExtensions
{
    /// <summary>A group of a dark backing rectangle and the object, drawn in that order.</summary>
    public static VGroup WithBackground(this VMobject m, float buff = 0.1f, float opacity = 0.75f) =>
        new(new BackgroundRectangle(m, buff, opacity), m);
}

/// <summary>Two lines crossing out an object.</summary>
public class Cross : VGroup
{
    public Cross(Mobject target, Rgba? color = null, float width = 8) : base(
        new Line(target.GetCorner(Dir.Up + Dir.Left), target.GetCorner(Dir.Down + Dir.Right)),
        new Line(target.GetCorner(Dir.Up + Dir.Right), target.GetCorner(Dir.Down + Dir.Left))) =>
        this.SetStroke(color ?? Rgba.Red, width);
}

public class Underline(Mobject target, float buff = 0.1f) : Line(
    target.GetCorner(Dir.Down + Dir.Left) - new Vector3(0, buff, 0),
    target.GetCorner(Dir.Down + Dir.Right) - new Vector3(0, buff, 0));

public class ScreenRectangle(float height = 4, float aspect = 16f / 9) : Rectangle(height * aspect, height);

public class FullScreenRectangle : ScreenRectangle
{
    public FullScreenRectangle() : base(8) =>
        (FillColor, FillOpacity, StrokeWidth) = (Rgba.FromHex(0x222222), 1, 0);
}

/// <summary>Dims everything behind it.</summary>
public class FullScreenFadeRectangle : ScreenRectangle
{
    public FullScreenFadeRectangle(float opacity = 0.7f) : base(8) =>
        (FillColor, FillOpacity, StrokeWidth) = (Rgba.Black, opacity, 0);
}
