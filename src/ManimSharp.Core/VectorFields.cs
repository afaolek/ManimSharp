using System.Numerics;

namespace ManimSharp.Core;

/// <summary>A grid of arrows showing a field. Longer and warmer arrows mean a stronger field.</summary>
public class VectorField : VGroup
{
    private readonly ICoordinateSystem? _axes;
    private readonly List<(float X, float Y)> _places = [];
    private readonly float _longest, _strong;
    private readonly Rgba[] _colors;

    /// <param name="field">Takes a point (z = 0) and gives the vector there.</param>
    /// <param name="x">Its Step is the spacing of the arrows.</param>
    /// <param name="strong">The size of vector that counts as strong.</param>
    public VectorField(Func<Vector3, Vector3> field, Range x, Range y, ICoordinateSystem? axes = null,
                       float? longest = null, float strong = 2, Rgba[]? colors = null, float width = 3)
    {
        _axes = axes;
        _longest = longest ?? 0.85f * MathF.Min(x.Step, y.Step);
        _strong = strong;
        _colors = colors ?? [Rgba.Blue, Rgba.Green, Rgba.Yellow, Rgba.Red];
        foreach (var a in x.Ticks())
            foreach (var b in y.Ticks())
            {
                _places.Add((a, b));
                Add(new VMobject { StrokeWidths = [width, width, width, width * 3, 0] });
            }
        Refresh(field);
    }

    /// <summary>Redraws the arrows for a new field.</summary>
    public void Refresh(Func<Vector3, Vector3> field)
    {
        for (var i = 0; i < _places.Count; i++)
        {
            var (x, y) = _places[i];
            var vector = field(new(x, y, 0));
            var size = vector.Length();
            var start = _axes?.C2P(x, y) ?? new Vector3(x, y, 0);
            var direction = _axes is null ? vector : _axes.C2P(x + vector.X, y + vector.Y) - start;

            var arrow = (VMobject)Submobjects[i];
            arrow.Points.Clear();
            if (!(size > 1e-6f) || !float.IsFinite(size)) continue;

            var length = _longest * MathF.Tanh(1.5f * size / _strong);
            var along = Vector3.Normalize(direction);
            var end = start + along * length;
            var neck = end - along * MathF.Min(length * 0.4f, 0.2f);
            arrow.StartNewPath(start).AddLineTo((start + neck) / 2).AddLineTo(neck)
                 .AddLineTo(neck + along * 0.001f).AddLineTo(end);
            arrow.StrokeColor = Gradient.At(_colors, size / _strong);
        }
    }
}

/// <summary>A field that changes with time. Add it to the scene and it keeps up to date.</summary>
public class TimeVaryingVectorField : VectorField
{
    private float _time;

    public TimeVaryingVectorField(Func<Vector3, float, Vector3> field, Range x, Range y,
                                  ICoordinateSystem? axes = null, float strong = 2)
        : base(p => field(p, 0), x, y, axes, strong: strong) =>
        Updaters.Add((m, dt) =>
        {
            var self = (TimeVaryingVectorField)m;
            self._time += dt;
            self.Refresh(p => field(p, self._time));
        });
}

/// <summary>The paths particles would follow through a field.</summary>
public class StreamLines : VGroup
{
    public StreamLines(Func<Vector3, Vector3> field, Range x, Range y, float duration = 1.5f,
                       float strong = 2, Rgba[]? colors = null, float width = 2, int seed = 0)
    {
        var palette = colors ?? [Rgba.Blue, Rgba.Green, Rgba.Yellow, Rgba.Red];
        var random = new Random(seed);
        const float dt = 0.05f;

        foreach (var a in x.Ticks())
            foreach (var b in y.Ticks())
            {
                var p = new Vector3(a + (random.NextSingle() - 0.5f) * x.Step / 2,
                                    b + (random.NextSingle() - 0.5f) * y.Step / 2, 0);
                var points = new List<Vector3> { p };
                var total = 0f;
                for (var t = 0f; t < duration; t += dt)
                {
                    var k1 = field(p);
                    var k2 = field(p + dt / 2 * k1);
                    var k3 = field(p + dt / 2 * k2);
                    var k4 = field(p + dt * k3);
                    var next = p + dt / 6 * (k1 + 2 * k2 + 2 * k3 + k4);
                    if (!float.IsFinite(next.X) || !float.IsFinite(next.Y) || next.X < x.Min - 1 ||
                        next.X > x.Max + 1 || next.Y < y.Min - 1 || next.Y > y.Max + 1) break;
                    total += k1.Length();
                    points.Add(p = next);
                }
                if (points.Count < 2) continue;
                var line = new VMobject { StrokeWidth = width };
                line.SetAsCorners([.. points]);
                line.StrokeColor = Gradient.At(palette, total / (points.Count - 1) / strong);
                Add(line);
            }
    }
}

/// <summary>Short streaks flowing along stream lines, for as long as they are on screen.</summary>
public class AnimatedStreamLines : VGroup
{
    private float _time;

    public AnimatedStreamLines(StreamLines lines, float speed = 0.5f, float timeWidth = 0.4f, int seed = 0)
    {
        var full = lines.Submobjects.Cast<VMobject>().Select(l => l.Copy()).ToArray();
        var random = new Random(seed);
        var offsets = full.Select(_ => random.NextSingle()).ToArray();
        foreach (var line in full) Add(line.Copy());

        void Show(AnimatedStreamLines self)
        {
            for (var i = 0; i < full.Length; i++)
            {
                var upper = (self._time * speed + offsets[i]) % 1 * (1 + timeWidth);
                var (from, to) = (Math.Clamp(upper - timeWidth, 0, 1), Math.Clamp(upper, 0, 1));
                var part = self[i];
                part.Opacity = to > from ? 1 : 0;
                part.BecomePartial(full[i], from, to);
            }
        }
        Show(this);
        Updaters.Add((m, dt) =>
        {
            var self = (AnimatedStreamLines)m;
            self._time += dt;
            Show(self);
        });
    }
}
