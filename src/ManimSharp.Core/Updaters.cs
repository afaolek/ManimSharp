namespace ManimSharp.Core;

/// <summary>An invisible number that animations can change and updaters can read.</summary>
public class ValueTracker : VMobject
{
    public float Value { get; set; }
    public ValueTracker(float value = 0) => Value = value;
}

public class ChangeValue(ValueTracker tracker, float to) : Animation(tracker)
{
    private float _from;
    public override void Begin() => _from = tracker.Value;
    public override void Interpolate(float alpha) => tracker.Value = float.Lerp(_from, to, alpha);
}

public static class Updating
{
    public static T AddUpdater<T>(this T mobject, Action<T> update) where T : Mobject
    {
        mobject.Updaters.Add((m, _) => update((T)m));
        return mobject;
    }

    /// <summary>Takes on the shape, style and parts of another object.</summary>
    public static void Become(this VMobject target, VMobject source)
    {
        target.Points.Clear();
        target.Points.AddRange(source.Points);
        target.Submobjects.Clear();
        target.Submobjects.AddRange(source.Submobjects);
        target.StrokeColor = source.StrokeColor;
        target.StrokeWidth = source.StrokeWidth;
        target.FillColor = source.FillColor;
        target.FillOpacity = source.FillOpacity;
    }

    /// <summary>ManimGL's always_redraw: rebuilds the object every frame.</summary>
    public static VMobject AlwaysRedraw(Func<VMobject> make)
    {
        var result = new VMobject();
        result.Become(make());
        return result.AddUpdater(m => m.Become(make()));
    }
}
