using System.Numerics;

namespace ManimSharp.Core;

public static class Dir
{
    public static readonly Vector3 Up = Vector3.UnitY, Down = -Vector3.UnitY;
    public static readonly Vector3 Right = Vector3.UnitX, Left = -Vector3.UnitX;
}

public class VGroup : VMobject
{
    public VGroup(params ReadOnlySpan<VMobject> items)
    {
        foreach (var item in items) Add(item);
    }

    public new VMobject this[int index] => (VMobject)Submobjects[index];
}

public static class Layout
{
    private static Vector3 Signs(Vector3 v) => new(MathF.Sign(v.X), MathF.Sign(v.Y), MathF.Sign(v.Z));

    /// <summary>Places this object beside another, leaving a gap.</summary>
    public static T NextTo<T>(this T m, Mobject other, Vector3 direction, float buff = 0.25f)
        where T : Mobject
    {
        var side = Signs(direction);
        var (min, max) = m.Bounds();
        var (otherMin, otherMax) = other.Bounds();
        var from = (min + max) / 2 - side * (max - min) / 2;
        var to = (otherMin + otherMax) / 2 + side * (otherMax - otherMin) / 2 + direction * buff;
        return m.Shift(to - from);
    }

    /// <summary>Moves to an edge or (with Up + Left, say) a corner of the frame.</summary>
    public static T ToEdge<T>(this T m, Vector3 direction, float buff = 0.5f) where T : Mobject
    {
        var side = Signs(direction);
        var (min, max) = m.Bounds();
        var edge = (min + max) / 2 + side * (max - min) / 2;
        var goal = side * new Vector3(4f * 16 / 9 - buff, 4 - buff, 0);
        return m.Shift((goal - edge) * side * side);
    }

    /// <summary>Lines up the parts in a row or column, keeping the group's centre.</summary>
    public static T Arrange<T>(this T group, Vector3 direction, float buff = 0.25f) where T : Mobject
    {
        var centre = group.Center;
        for (var i = 1; i < group.Submobjects.Count; i++)
            group.Submobjects[i].NextTo(group.Submobjects[i - 1], direction, buff);
        return group.MoveTo(centre);
    }
}

public class Arrow : VGroup
{
    public Arrow(Vector3 start, Vector3 end, float tip = 0.25f)
    {
        var along = Vector3.Normalize(end - start);
        var across = new Vector3(-along.Y, along.X, 0) * tip / 2;
        var neck = end - along * tip;
        var head = new Polygon(end, neck + across, neck - across) { FillOpacity = 1, StrokeWidth = 0 };
        Add(new Line(start, neck), head);
    }
}

/// <summary>A curly brace along one side of an object.</summary>
public class Brace : VMobject
{
    public Vector3 Direction { get; }

    public Brace(Mobject target, Vector3 direction, float buff = 0.15f)
    {
        Direction = direction;
        var (min, max) = target.Bounds();
        var size = max - min;
        var width = MathF.Abs(direction.Y) > 0 ? size.X : size.Y;
        var h = MathF.Min(0.15f, width / 4);
        var x = width / 2;

        // Drawn as an underbrace at the origin, then turned and moved into place.
        StartNewPath(new(-x, 0, 0));
        AddQuadTo(new(-x, -h, 0), new(-x + h, -h, 0));
        AddLineTo(new(-h, -h, 0));
        AddQuadTo(new(0, -h, 0), new(0, -2 * h, 0));
        AddQuadTo(new(0, -h, 0), new(h, -h, 0));
        AddLineTo(new(x - h, -h, 0));
        AddQuadTo(new(x, -h, 0), new(x, 0, 0));

        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ,
            MathF.Atan2(direction.Y, direction.X) + MathF.PI / 2);
        var anchor = (min + max) / 2 + direction * (size / 2 * Vector3.Abs(direction)).Length()
                     + direction * buff;
        ApplyFunction(p => anchor + Vector3.Transform(p, turn));
    }
}

/// <summary>A view of parts that belong to another object, such as some symbols of a formula.</summary>
public class SubsetGroup : VGroup
{
    public SubsetGroup(params ReadOnlySpan<VMobject> items) : base(items) { }
}
