using System.Numerics;

namespace ManimSharp.Core;

/// <summary>Many round dots drawn together; thousands are no trouble.</summary>
public class DotCloud : VMobject
{
    /// <summary>Radius of each dot, in scene units.</summary>
    public float Radius { get; set; }

    /// <summary>0 for a solid dot; above 0 the dot fades towards its edge.</summary>
    public float Glow { get; set; }

    /// <summary>The fraction of the dots shown, used by ShowCreation.</summary>
    public float From { get; private set; }
    public float To { get; private set; } = 1;

    public DotCloud(IEnumerable<Vector3> points, float radius = 0.05f, Rgba? color = null)
    {
        Points.AddRange(points);
        (Radius, StrokeWidth, FillOpacity) = (radius, 0, 1);
        this.SetColor(color ?? Rgba.White);
    }

    public override void BecomePartial(VMobject source, float from, float to) => (From, To) = (from, to);

    public override void Interpolate(Mobject from, Mobject to, float alpha)
    {
        base.Interpolate(from, to, alpha);
        if (from is not DotCloud a || to is not DotCloud b) return;
        (Radius, Glow) = (float.Lerp(a.Radius, b.Radius, alpha), float.Lerp(a.Glow, b.Glow, alpha));
    }
}

/// <summary>One round dot that stays round from every direction.</summary>
public class TrueDot(Vector3 at = default, float radius = 0.08f, Rgba? color = null) : DotCloud([at], radius, color);

public class GlowDots : DotCloud
{
    public GlowDots(IEnumerable<Vector3> points, float radius = 0.2f, Rgba? color = null)
        : base(points, radius, color ?? Rgba.Yellow) => Glow = 2;
}

public class GlowDot(Vector3 at = default, float radius = 0.2f, Rgba? color = null) : GlowDots([at], radius, color);
