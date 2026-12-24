using System.Numerics;

namespace ManimSharp.Core;

// ---------- Passing flashes ----------

/// <summary>A short stretch of the path travels from its start to its end.</summary>
public class ShowPassingFlash(Mobject target, float timeWidth = 0.1f) : Animation(target)
{
    private (VMobject Part, VMobject Full)[] _parts = [];
    private float _opacity;

    public override bool Removes => true;

    public override void Begin()
    {
        _opacity = Target.Opacity;
        _parts = [.. Parts(Target).Where(p => p.Points.Count > 0).Select(p => (p, p.Copy()))];
    }

    public override void Interpolate(float alpha)
    {
        var upper = alpha * (1 + timeWidth);
        var (from, to) = (Math.Clamp(upper - timeWidth, 0, 1), Math.Clamp(upper, 0, 1));
        Target.Opacity = to > from ? _opacity : 0;
        foreach (var (part, full) in _parts) part.BecomePartial(full, from, to);
    }

    public override void CleanUp(Scene scene)
    {
        if (scene.IsShown(Target)) return;
        Target.Opacity = _opacity;
        foreach (var (part, full) in _parts) part.BecomePartial(full, 0, 1);
    }
}

/// <summary>A passing flash that tapers to nothing at both ends.</summary>
public class VShowPassingFlash(Mobject target, float timeWidth = 0.3f) : Animation(target)
{
    private (VMobject Part, float[] Widths)[] _parts = [];

    public override bool Removes => true;

    public override void Begin() => _parts = [.. Parts(Target).Select(p => (p, p.StrokeWidths.ToArray()))];

    public override void Interpolate(float alpha)
    {
        var centre = float.Lerp(-timeWidth / 2, 1 + timeWidth / 2, alpha);
        var sigma = timeWidth / 4;
        foreach (var (part, widths) in _parts)
            part.StrokeWidths = [.. Enumerable.Range(0, Gradient.MaxStops).Select(i =>
            {
                var u = (float)i / (Gradient.MaxStops - 1);
                var z = (u - centre) / sigma;
                return MathF.Abs(z) > 2 ? 0 : Gradient.At(widths, u) * MathF.Exp(-z * z / 2);
            })];
    }

    public override void CleanUp(Scene scene)
    {
        if (!scene.IsShown(Target))
            foreach (var (part, widths) in _parts) part.StrokeWidths = widths;
    }
}

/// <summary>Draws the path, then rubs it out from the same end.</summary>
public class ShowCreationThenDestruction(Mobject target) : ShowPassingFlash(target, 1);

public class ShowCreationThenFadeOut(Mobject target) : Succession(new ShowCreation(target), new FadeOut(target));

public class FlashAround(Mobject around, Rgba? color = null, float buff = 0.15f) : VShowPassingFlash(
    new SurroundingRectangle(around, buff).SetStroke(color ?? Rgba.Yellow, 8), 0.5f);

public class FlashUnder(Mobject under, Rgba? color = null) : VShowPassingFlash(
    new Underline(under).SetStroke(color ?? Rgba.Yellow, 8), 0.8f);

public class ShowCreationThenFadeAround(Mobject around, Rgba? color = null)
    : ShowCreationThenFadeOut(new SurroundingRectangle(around).SetStroke(color ?? Rgba.Yellow));

public class ShowCreationThenDestructionAround(Mobject around, Rgba? color = null)
    : ShowCreationThenDestruction(new SurroundingRectangle(around).SetStroke(color ?? Rgba.Yellow));

/// <summary>Short lines burst outwards from a point.</summary>
public class Flash(Vector3 point, Rgba? color = null, float length = 0.3f, int lines = 12, float radius = 0.2f)
    : AnimationGroup(0, Burst(point, color ?? Rgba.Yellow, length, lines, radius))
{
    private static Animation[] Burst(Vector3 point, Rgba color, float length, int lines, float radius) =>
        [.. Enumerable.Range(0, lines).Select(i =>
        {
            var along = new Vector3(MathF.Cos(i * MathF.Tau / lines), MathF.Sin(i * MathF.Tau / lines), 0);
            var line = new Line(point + along * radius, point + along * (radius + length)) { StrokeColor = color };
            return new ShowCreationThenDestruction(line);
        })];
}

// ---------- Drawing the eye ----------

/// <summary>A faint spotlight closes in on a point.</summary>
public class FocusOn(Vector3 point, Rgba? color = null, float opacity = 0.3f)
    : Animation(new Circle(1) { StrokeWidth = 0, FillColor = color ?? Rgba.FromHex(0x888888), FillOpacity = opacity })
{
    private readonly VMobject _unit = new Circle(1);

    public override bool Removes => true;

    public override void Interpolate(float alpha)
    {
        var radius = float.Lerp(10, 0.05f, alpha);
        for (var i = 0; i < _unit.Points.Count; i++) Target.Points[i] = point + _unit.Points[i] * radius;
    }
}

/// <summary>An ellipse appears around an object and goes away again.</summary>
public class CircleIndicate : Animation
{
    public CircleIndicate(Mobject around, Rgba? color = null) : base(Ring(around, color ?? Rgba.Yellow)) =>
        Rate = Rates.ThereAndBack;

    private static VMobject Ring(Mobject around, Rgba color) =>
        new Circle().SetWidth(around.Width * 1.4f + 0.2f, true).SetHeight(around.Height * 1.4f + 0.2f, true)
            .MoveTo(around.Center).SetStroke(color);

    public override bool Removes => true;
    public override void Interpolate(float alpha) => Target.Opacity = alpha;

    public override void CleanUp(Scene scene) => Target.Opacity = 1;
}

/// <summary>Base for animations that move every point by a rule, starting from where it was.</summary>
public abstract class PointAnimation(Mobject target) : Animation(target)
{
    private (Mobject Part, Vector3[] Points)[] _start = [];
    protected Vector3 Min { get; private set; }
    protected Vector3 Max { get; private set; }

    public override void Begin()
    {
        (Min, Max) = Target.Bounds();
        _start = [.. Target.Family().Select(m => (m, m.Points.ToArray()))];
    }

    protected abstract Vector3 Move(Vector3 point, float alpha);

    public override void Interpolate(float alpha)
    {
        foreach (var (part, points) in _start)
            for (var i = 0; i < points.Length; i++)
                part.Points[i] = Move(points[i], alpha);
    }
}

public class WiggleOutThenIn(Mobject target, float scale = 1.15f, float angle = 0.06f, int wiggles = 6)
    : PointAnimation(target)
{
    protected override Vector3 Move(Vector3 point, float alpha)
    {
        var centre = (Min + Max) / 2;
        var swell = Rates.ThereAndBack(alpha);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle * swell * MathF.Sin(wiggles * MathF.PI * alpha));
        return centre + Vector3.Transform(point - centre, turn) * float.Lerp(1, scale, swell);
    }
}

/// <summary>A wave runs across the object from left to right.</summary>
public class ApplyWave(Mobject target, Vector3? direction = null, float amplitude = 0.25f) : PointAnimation(target)
{
    protected override Vector3 Move(Vector3 point, float alpha)
    {
        var across = (point.X - Min.X) / MathF.Max(Max.X - Min.X, 1e-6f);
        var local = Math.Clamp(alpha * 2 - across, 0, 1);
        return point + (direction ?? Vector3.UnitY) * amplitude * MathF.Sin(MathF.PI * local);
    }
}

// ---------- Continuous motion ----------

/// <summary>Each point goes where h(point, t) says, for t from 0 to 1.</summary>
public class Homotopy : PointAnimation
{
    private readonly Func<Vector3, float, Vector3> _h;

    public Homotopy(Mobject target, Func<Vector3, float, Vector3> h) : base(target)
    {
        _h = h;
        (RunTime, Rate) = (3, Rates.Linear);
    }

    protected override Vector3 Move(Vector3 point, float alpha) => _h(point, alpha);
}

public class ComplexHomotopy(Mobject target, Func<Complex, float, Complex> h) : Homotopy(target, (p, t) =>
{
    var z = h(new Complex(p.X, p.Y), t);
    return new((float)z.Real, (float)z.Imaginary, p.Z);
});

/// <summary>Points drift along a velocity field for a length of virtual time.</summary>
public class PhaseFlow : Animation
{
    private readonly Func<Vector3, Vector3> _velocity;
    private readonly float _duration;
    private (Mobject Part, Vector3[] Start)[] _parts = [];
    private float _done;

    public PhaseFlow(Mobject target, Func<Vector3, Vector3> velocity, float virtualTime = 1) : base(target)
    {
        (_velocity, _duration) = (velocity, virtualTime);
        (RunTime, Rate) = (3, Rates.Linear);
    }

    public override void Begin()
    {
        _done = 0;
        _parts = [.. Target.Family().Select(m => (m, m.Points.ToArray()))];
    }

    public override void Interpolate(float alpha)
    {
        if (alpha < _done)
        {
            foreach (var (part, start) in _parts)
                for (var i = 0; i < start.Length; i++) part.Points[i] = start[i];
            _done = 0;
        }
        var time = (alpha - _done) * _duration;
        var steps = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(time) / 0.02f));
        var h = time / steps;
        foreach (var (part, _) in _parts)
            for (var i = 0; i < part.Points.Count; i++)
                for (var s = 0; s < steps; s++)
                {
                    var p = part.Points[i];
                    part.Points[i] = p + h * _velocity(p + h / 2 * _velocity(p)); // midpoint method
                }
        _done = alpha;
    }
}

// ---------- Ripples ----------

internal sealed class Ripple : Animation
{
    private readonly Vector3 _centre;
    private readonly float _radius;
    private readonly VMobject _unit = new Circle(1);

    public Ripple(Vector3 centre, float radius, Rgba color) : base(new Circle(0.001f) { StrokeColor = color })
    {
        (_centre, _radius, RunTime) = (centre, radius, 1.5f);
        Target.Shift(centre);
    }

    public override bool Removes => true;

    public override void Interpolate(float alpha)
    {
        for (var i = 0; i < _unit.Points.Count; i++) Target.Points[i] = _centre + _unit.Points[i] * (_radius * alpha);
        Target.Opacity = 1 - alpha;
    }
}

/// <summary>Circles spread out from a point, one after another.</summary>
public class Broadcast(Vector3 point, float radius = 4, int circles = 5, Rgba? color = null) : AnimationGroup(0.2f,
    [.. Enumerable.Range(0, circles).Select(_ => (Animation)new Ripple(point, radius, color ?? Rgba.White))]);
