namespace ManimSharp.Core;

/// <summary>An invisible number that animations can change and updaters can read.</summary>
public class ValueTracker : VMobject
{
    public float Value { get; set; }

    /// <summary>The value part of the way from one number to another.</summary>
    public virtual float Between(float from, float to, float alpha) => float.Lerp(from, to, alpha);
    public ValueTracker(float value = 0) => Value = value;
}

public class ChangeValue(ValueTracker tracker, float to) : Animation(tracker)
{
    private float _from;
    public override void Begin() => _from = tracker.Value;
    public override void Interpolate(float alpha) => tracker.Value = tracker.Between(_from, to, alpha);
}

public static class Updating
{
    public static T AddUpdater<T>(this T mobject, Action<T> update) where T : Mobject
    {
        mobject.Updaters.Add((m, _) => update((T)m));
        return mobject;
    }

    /// <summary>An updater that also receives the seconds since the last frame.</summary>
    public static T AddUpdater<T>(this T mobject, Action<T, float> update) where T : Mobject
    {
        mobject.Updaters.Add((m, seconds) => update((T)m, seconds));
        return mobject;
    }

    /// <summary>Takes on the shape, style and parts of another object.</summary>
    /// <summary>Takes on the shape, style and children of another object.</summary>
    public static void Become(this Mobject target, Mobject source)
    {
        var copy = source.Copy();
        target.Points.Clear();
        target.Points.AddRange(copy.Points);
        target.Submobjects.Clear();
        target.Submobjects.AddRange(copy.Submobjects);
        if (target is not VMobject a || copy is not VMobject b) return;
        (a.StrokeColors, a.StrokeWidths, a.FillColors) = (b.StrokeColors, b.StrokeWidths, b.FillColors);
        (a.FillOpacity, a.GradientDirection, a.StrokeBehind) = (b.FillOpacity, b.GradientDirection, b.StrokeBehind);
    }

    public static VMobject AlwaysRedraw(Func<VMobject> make)
    {
        var result = new VMobject();
        result.Become(make());
        return result.AddUpdater(m => m.Become(make()));
    }
}
