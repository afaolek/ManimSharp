using System.Numerics;

namespace ManimSharp.Core;

/// <summary>Records where a point has been. Add it to the scene, then move the point.</summary>
public class TracedPath : VMobject
{
    private List<(Vector3 Point, float Time)> _history = [];
    private float _time;

    /// <param name="point">Asked every frame, for example () => dot.Center.</param>
    /// <param name="seconds">How long a piece of the path lasts; forever by default.</param>
    public TracedPath(Func<Vector3> point, Rgba? color = null, float width = 4, float? seconds = null)
    {
        (StrokeColor, StrokeWidth) = (color ?? Rgba.White, width);
        Updaters.Add((m, dt) =>
        {
            var path = (TracedPath)m;
            path._time += dt;
            path._history.Add((point(), path._time));
            if (seconds is { } keep) path._history.RemoveAll(h => path._time - h.Time > keep + 1e-4f);
            path.SetAsCorners([.. path._history.Select(h => h.Point)]);
        });
    }

    public override Mobject Clone()
    {
        var copy = (TracedPath)base.Clone();
        copy._history = [.. _history];
        return copy;
    }
}

/// <summary>A tail that follows a moving point and thins out behind it.</summary>
public class TracingTail : TracedPath
{
    public TracingTail(Func<Vector3> point, Rgba? color = null, float width = 8, float seconds = 1)
        : base(point, color, width, seconds) => StrokeWidths = [0, width];

    public TracingTail(Mobject follow, Rgba? color = null, float width = 8, float seconds = 1)
        : this(() => follow.Center, color, width, seconds) { }
}

/// <summary>The outline of a shape, redrawn again and again in changing colours.</summary>
public class AnimatedBoundary : VGroup
{
    private float _time;

    public AnimatedBoundary(VMobject shape, Rgba[]? colors = null, float width = 6, float cyclesPerSecond = 0.5f)
    {
        var palette = colors ?? [Rgba.Blue, Rgba.Green, Rgba.Yellow, Rgba.Pink];
        var full = shape.Copy();
        full.FillOpacity = 0;
        var fading = full.Copy();
        var growing = full.Copy();
        fading.StrokeWidth = growing.StrokeWidth = 0;
        Add(fading, growing);

        Updaters.Add((m, dt) =>
        {
            var self = (AnimatedBoundary)m;
            self._time += dt * cyclesPerSecond;
            var cycle = (int)self._time;
            var part = self._time - cycle;
            var (old, now) = (self[0], self[1]);
            now.BecomePartial(full, 0, Rates.Smooth(part));
            (now.StrokeColor, now.StrokeWidth) = (palette[cycle % palette.Length], width);
            old.StrokeColor = palette[(cycle + palette.Length - 1) % palette.Length];
            old.StrokeWidth = cycle == 0 ? 0 : (1 - part) * width;
        });
    }
}
