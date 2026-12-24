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

public abstract class Animation(Mobject target)
{
    public Mobject Target { get; } = target;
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
public class ShowCreation(Mobject target) : Animation(target)
{
    private Mobject _full = null!;

    public override void Begin() => _full = Target.Copy();

    public override void Interpolate(float alpha)
    {
        foreach (var (part, full) in Parts(Target).Zip(Parts(_full)))
            part.BecomePartial(full, 0, alpha);
    }
}

public abstract class Fade(Mobject target) : Animation(target)
{
    private float _original = 1;

    public override void Begin() => _original = Target.Opacity;

    protected void SetOpacity(float factor) => Target.Opacity = _original * factor;
}

public class FadeIn(Mobject target) : Fade(target)
{
    public override void Interpolate(float alpha) => SetOpacity(alpha);
}

public class FadeOut(Mobject target) : Fade(target)
{
    public override bool Removes => true;
    public override void Interpolate(float alpha) => SetOpacity(1 - alpha);

    // Restore opacity so the object can be added again later.
    public override void Finish() => SetOpacity(1);
}

public class Transform(Mobject source, Mobject destination) : Animation(source)
{
    private Mobject _start = null!, _end = null!;

    public override void Begin()
    {
        _end = destination.Copy();
        Align(Target, _end);
        _start = Target.Copy();
    }

    public override void Interpolate(float alpha)
    {
        foreach (var ((part, start), end) in Target.Family().Zip(_start.Family()).Zip(_end.Family()))
            part.Interpolate(start, end, alpha);
    }

    private static void Align(Mobject a, Mobject b)
    {
        Pad(a, b);
        Pad(b, a);
        if (a is VMobject va && b is VMobject vb) VMobject.AlignPoints(va, vb);
        foreach (var (x, y) in a.Submobjects.Zip(b.Submobjects))
            Align(x, y);
    }

    private static void Pad(Mobject shorter, Mobject longer)
    {
        var centre = shorter.Center;
        for (var i = shorter.Submobjects.Count; i < longer.Submobjects.Count; i++)
        {
            var dot = longer.Submobjects[i].Clone();
            dot.Scale(0, centre);
            dot.Opacity = 0;
            shorter.Add(dot);
        }
    }
}

/// <summary>Morphs an object back to the copy made by SaveState.</summary>
public class Restore(Mobject target) : Transform(target,
    target.SavedState ?? throw new InvalidOperationException("Call SaveState first."));

/// <summary>Morphs an object into the copy made by GenerateTarget.</summary>
public class MoveToTarget(Mobject target) : Transform(target,
    target.Target ?? throw new InvalidOperationException("Call GenerateTarget first."));

public static class AnimateExtensions
{
    /// <summary>ManimGL's .animate: square.Animate(s => s.Shift(v).Scale(2))</summary>
    public static Transform Animate<T>(this T mobject, Action<T> change,
        float runTime = 1, Func<float, float>? rate = null) where T : Mobject
    {
        var destination = mobject.Copy();
        change(destination);
        return new Transform(mobject, destination) { RunTime = runTime, Rate = rate ?? Rates.Smooth };
    }
}
