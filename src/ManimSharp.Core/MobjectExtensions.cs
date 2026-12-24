using System.Numerics;

namespace ManimSharp.Core;

/// <summary>Generic so that chaining keeps the concrete type.</summary>
public static class MobjectExtensions
{
    public static T Shift<T>(this T m, Vector3 offset) where T : Mobject
    {
        m.ApplyFunction(p => p + offset);
        return m;
    }

    public static T MoveTo<T>(this T m, Vector3 target) where T : Mobject =>
        m.Shift(target - m.Center);

    public static T Scale<T>(this T m, float factor, Vector3? about = null) where T : Mobject
    {
        var c = about ?? m.Center;
        m.ApplyFunction(p => c + (p - c) * factor);
        return m;
    }

    public static T Rotate<T>(this T m, float radians, Vector3? axis = null, Vector3? about = null)
        where T : Mobject
    {
        var c = about ?? m.Center;
        var q = Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis ?? Vector3.UnitZ), radians);
        m.ApplyFunction(p => c + Vector3.Transform(p - c, q));
        return m;
    }

    public static T Copy<T>(this T m) where T : Mobject => (T)m.Clone();

    /// <summary>Remembers how the object is now, for Restore.</summary>
    public static T SaveState<T>(this T m) where T : Mobject
    {
        m.SavedState = null;
        m.SavedState = m.Copy();
        return m;
    }

    /// <summary>Returns the object to its saved state at once.</summary>
    public static T Restore<T>(this T m) where T : Mobject
    {
        var saved = m.SavedState ?? throw new InvalidOperationException("Call SaveState first.");
        m.Become(saved);
        m.Opacity = saved.Opacity;
        return m;
    }

    /// <summary>Returns a copy to edit; MoveToTarget then animates towards it.</summary>
    public static T GenerateTarget<T>(this T m) where T : Mobject
    {
        m.Target = null;
        var target = m.Copy();
        m.Target = target;
        return target;
    }
}
