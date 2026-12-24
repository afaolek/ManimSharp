using System.Numerics;

namespace ManimSharp.Core;

/// <summary>Briefly enlarges and highlights something.</summary>
public class Indicate : Animation
{
    private readonly float _scale;
    private readonly Rgba _color;
    private Mobject _start = null!, _end = null!;

    public Indicate(Mobject target, float scale = 1.2f, Rgba? color = null) : base(target)
    {
        (_scale, _color) = (scale, color ?? Rgba.FromHex(0xFFFF00));
        Rate = Rates.ThereAndBack;
    }

    public override void Begin()
    {
        _start = Target.Copy();
        _end = Target.Copy().SetColor(_color).Scale(_scale);
    }

    public override void Interpolate(float alpha)
    {
        foreach (var ((part, start), end) in Target.Family().Zip(_start.Family()).Zip(_end.Family()))
            part.Interpolate(start, end, alpha);
    }
}

public class GrowFromCenter(Mobject target) : Animation(target)
{
    private Mobject _full = null!;

    /// <summary>The point the object grows out of.</summary>
    protected virtual Vector3 Origin(Mobject full) => full.Center;

    public override void Begin() => _full = Target.Copy();

    public override void Interpolate(float alpha)
    {
        var origin = Origin(_full);
        foreach (var (part, full) in Target.Family().Zip(_full.Family()))
            for (var i = 0; i < part.Points.Count; i++)
                part.Points[i] = Vector3.Lerp(origin, full.Points[i], alpha);
    }
}

public class GrowFromPoint(Mobject target, Vector3 point) : GrowFromCenter(target)
{
    protected override Vector3 Origin(Mobject full) => point;
}

public class GrowFromEdge(Mobject target, Vector3 edge) : GrowFromCenter(target)
{
    protected override Vector3 Origin(Mobject full) => full.GetCorner(edge);
}

public class GrowArrow(Mobject arrow) : GrowFromCenter(arrow)
{
    protected override Vector3 Origin(Mobject full) => full.Start;
}

/// <summary>A box around something, for drawing attention to it.</summary>
public class SurroundingRectangle : VMobject
{
    public SurroundingRectangle(Mobject target, float buff = 0.15f)
    {
        var (min, max) = target.Bounds();
        min -= new Vector3(buff, buff, 0);
        max += new Vector3(buff, buff, 0);
        SetAsCorners(min, new(max.X, min.Y, 0), max, new(min.X, max.Y, 0), min);
        StrokeColor = Rgba.FromHex(0xFFFF00);
    }
}
