namespace ManimSharp.Core;

/// <summary>Traces each part's outline, then fills it, one part after another.</summary>
public class Write : Animation
{
    private const float Lag = 0.2f;
    private (VMobject Part, VMobject Full)[] _parts = [];

    public Write(VMobject target) : base(target)
    {
        RunTime = 2;
        Rate = Rates.Linear;
    }

    public override void Begin() =>
        _parts = [.. Parts(Target).Where(p => p.Points.Count > 0).Select(p => (p, p.Copy()))];

    public override void Interpolate(float alpha)
    {
        var window = 1 / (1 + Math.Max(_parts.Length - 1, 0) * Lag);
        for (var i = 0; i < _parts.Length; i++)
        {
            var (part, full) = _parts[i];
            var t = Math.Clamp((alpha - i * Lag * window) / window, 0, 1);
            if (t > 0.999f) t = 1;

            var drawing = t < 0.5f;
            var fill = drawing ? 0 : 2 * t - 1;

            part.BecomePartial(full, 0, drawing ? 2 * t : 1);
            part.FillOpacity = full.FillOpacity * fill;
            part.StrokeColor = t < 1 ? full.FillColor : full.StrokeColor;
            part.StrokeWidth = t == 0 ? 0 : t < 1 ? float.Lerp(1, full.StrokeWidth, fill) : full.StrokeWidth;
        }
    }
}

public static class ColorExtensions
{
    /// <summary>Colours the object and all its parts.</summary>
    public static T SetColor<T>(this T mobject, Rgba color) where T : VMobject
    {
        foreach (var part in mobject.Family().OfType<VMobject>())
            part.StrokeColor = part.FillColor = color;
        return mobject;
    }
}
