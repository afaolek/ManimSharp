namespace ManimSharp.Core;

public static class Rates
{
    public static float Linear(float t) => t;

    /// <summary>Out to the end and back again.</summary>
    public static float ThereAndBack(float t) => Smooth(t < 0.5f ? 2 * t : 2 - 2 * t);

    /// <summary>Starts slowly, ends at full speed.</summary>
    public static float RushInto(float t) => 2 * Smooth(t / 2);

    /// <summary>Starts at full speed, ends slowly.</summary>
    public static float RushFrom(float t) => 2 * Smooth(t / 2 + 0.5f) - 1;

    public static float EaseInOutSine(float t) => (1 - MathF.Cos(MathF.PI * t)) / 2;

    /// <summary>Goes a little past the target, then settles.</summary>
    public static float Overshoot(float t)
    {
        const float s = 1.7f;
        var u = t - 1;
        return 1 + (s + 1) * u * u * u + s * u * u;
    }

    public static float Smooth(float t)
    {
        var s = 1 - t;
        return t * t * t * (10 * s * s + 5 * s * t + t * t);
    }
}

public abstract class Animation(VMobject target)
{
    public VMobject Target { get; } = target;
    public float RunTime { get; init; } = 1;
    public Func<float, float> Rate { get; init; } = Rates.Smooth;

    /// <summary>True if the target leaves the scene when the animation ends.</summary>
    public virtual bool Removes => false;

    public virtual void Begin() { }

    /// <summary>Called after Begin, for animations that add or remove other objects.</summary>
    public virtual void Setup(Scene scene) { }
    public virtual void CleanUp(Scene scene) { }
    public abstract void Interpolate(float alpha);
    public virtual void Finish() => Interpolate(Rate(1));

    protected static IEnumerable<VMobject> Parts(Mobject m) => m.Family().OfType<VMobject>();
}

/// <summary>Draws the outline (and fill) progressively.</summary>
public class ShowCreation(VMobject target) : Animation(target)
{
    private VMobject _full = null!;

    public override void Begin() => _full = Target.Copy();

    public override void Interpolate(float alpha)
    {
        foreach (var (part, full) in Parts(Target).Zip(Parts(_full)))
            part.BecomePartial(full, 0, alpha);
    }
}

public abstract class Fade(VMobject target) : Animation(target)
{
    private (VMobject Part, float Stroke, float Fill)[] _original = [];

    public override void Begin() =>
        _original = [.. Parts(Target).Select(p => (p, p.StrokeColor.A, p.FillOpacity))];

    protected void SetOpacity(float factor)
    {
        foreach (var (part, stroke, fill) in _original)
        {
            part.StrokeColor = part.StrokeColor with { A = stroke * factor };
            part.FillOpacity = fill * factor;
        }
    }
}

public class FadeIn(VMobject target) : Fade(target)
{
    public override void Interpolate(float alpha) => SetOpacity(alpha);
}

public class FadeOut(VMobject target) : Fade(target)
{
    public override bool Removes => true;
    public override void Interpolate(float alpha) => SetOpacity(1 - alpha);

    // Restore opacity so the object can be added again later.
    public override void Finish() => SetOpacity(1);
}

/// <summary>Morphs the source into the shape and style of the destination.</summary>
public class Transform(VMobject source, VMobject destination) : Animation(source)
{
    private VMobject _start = null!, _end = null!;

    public override void Begin()
    {
        _end = destination.Copy();
        Align(Target, _end);
        _start = Target.Copy();
    }

    public override void Interpolate(float alpha)
    {
        foreach (var ((part, start), end) in Parts(Target).Zip(Parts(_start)).Zip(Parts(_end)))
            part.Interpolate(start, end, alpha);
    }

    private static void Align(VMobject a, VMobject b)
    {
        Pad(a, b);
        Pad(b, a);
        VMobject.AlignPoints(a, b);
        foreach (var (x, y) in a.Submobjects.OfType<VMobject>().Zip(b.Submobjects.OfType<VMobject>()))
            Align(x, y);
    }

    /// <summary>Missing parts start as invisible dots at the centre.</summary>
    private static void Pad(VMobject shorter, VMobject longer)
    {
        var centre = shorter.Center;
        for (var i = shorter.Submobjects.Count; i < longer.Submobjects.Count; i++)
        {
            var dot = (VMobject)longer.Submobjects[i].Clone();
            dot.Scale(0, centre);
            foreach (var p in Parts(dot))
            {
                p.StrokeColor = p.StrokeColor with { A = 0 };
                p.FillOpacity = 0;
            }
            shorter.Add(dot);
        }
    }
}

public static class AnimateExtensions
{
    /// <summary>ManimGL's .animate: square.Animate(s => s.Shift(v).Scale(2))</summary>
    public static Transform Animate<T>(this T mobject, Action<T> change) where T : VMobject
    {
        var destination = mobject.Copy();
        change(destination);
        return new Transform(mobject, destination);
    }
}
