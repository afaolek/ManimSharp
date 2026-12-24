namespace ManimSharp.Core;

/// <summary>Traces each part's outline, then fills it, one part after another.</summary>
public class Write : Animation
{
    private readonly float _lag;
    private (VMobject Part, VMobject Full)[] _parts = [];

    public Write(Mobject target) : this(target, 0.2f) { }

    protected Write(Mobject target, float lag) : base(target)
    {
        _lag = lag;
        RunTime = 2;
        Rate = Rates.Linear;
    }

    public override void Begin() =>
        _parts = [.. Parts(Target).Where(p => p.Points.Count > 0).Select(p => (p, p.Copy()))];

    public override void Interpolate(float alpha)
    {
        var window = 1 / (1 + Math.Max(_parts.Length - 1, 0) * _lag);
        for (var i = 0; i < _parts.Length; i++)
        {
            var (part, full) = _parts[i];
            var t = Math.Clamp((alpha - i * _lag * window) / window, 0, 1);
            if (t > 0.999f) t = 1;

            var drawing = t < 0.5f;
            var fill = drawing ? 0 : 2 * t - 1;

            part.BecomePartial(full, 0, drawing ? 2 * t : 1);
            part.FillOpacity = full.FillOpacity * fill;
            part.StrokeColors = t < 1 ? full.FillColors : full.StrokeColors;
            if (t == 0) part.StrokeWidth = 0;
            else part.StrokeWidths = t < 1 ? [.. full.StrokeWidths.Select(w => float.Lerp(1, w, fill))] : full.StrokeWidths;
        }
    }
}

