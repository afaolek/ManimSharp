using System.Numerics;

namespace ManimSharp.Core;

/// <summary>Briefly enlarges and highlights something.</summary>
public class Indicate : Animation
{
    private readonly float _scale;
    private readonly Rgba _color;
    private VMobject _start = null!, _end = null!;

    public Indicate(VMobject target, float scale = 1.2f, Rgba? color = null) : base(target)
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
        foreach (var ((part, start), end) in Parts(Target).Zip(Parts(_start)).Zip(Parts(_end)))
            part.Interpolate(start, end, alpha);
    }
}

public class GrowFromCenter(VMobject target) : Animation(target)
{
    private VMobject _full = null!;

    public override void Begin() => _full = Target.Copy();

    public override void Interpolate(float alpha)
    {
        var centre = _full.Center;
        foreach (var (part, full) in Parts(Target).Zip(Parts(_full)))
            for (var i = 0; i < part.Points.Count; i++)
                part.Points[i] = Vector3.Lerp(centre, full.Points[i], alpha);
    }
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
