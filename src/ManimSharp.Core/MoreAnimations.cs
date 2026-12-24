using System.Numerics;

namespace ManimSharp.Core;

// ---------- Transforms ----------

/// <summary>Like Transform, but the destination is what remains on screen afterwards.</summary>
public class ReplacementTransform(Mobject source, Mobject destination) : Transform(source, destination)
{
    private readonly Mobject _destination = destination;

    public override void CleanUp(Scene scene)
    {
        scene.Remove(Target);
        scene.Add(_destination);
    }
}

/// <summary>A copy of the source moves out and becomes the destination.</summary>
public class TransformFromCopy(Mobject source, Mobject destination)
    : ReplacementTransform(source.Copy(), destination);

/// <summary>Morphs an object into the result of a change.</summary>
public class ApplyFunction(Mobject target, Action<Mobject> change) : Transform(target, Changed(target, change))
{
    private static Mobject Changed(Mobject target, Action<Mobject> change)
    {
        var copy = target.Copy();
        change(copy);
        return copy;
    }
}

/// <summary>Cross-fades one object into another while moving and resizing it.</summary>
public class FadeTransform(Mobject source, Mobject destination) : Animation(new Group())
{
    private readonly List<(Mobject Part, Mobject From, Mobject To, float Start, float End)> _moving = [];

    protected virtual IReadOnlyList<Mobject> Pieces(Mobject m) => [m];

    public override void Begin()
    {
        _moving.Clear();
        Target.Submobjects.Clear();
        var (from, to) = (Pieces(source), Pieces(destination));
        for (var i = 0; i < Math.Max(from.Count, to.Count); i++)
        {
            var a = from[Math.Min(i, from.Count - 1)];
            var b = to[Math.Min(i, to.Count - 1)];
            Track(a, a.Copy(), a.Copy().Replace(b, stretch: true), a.Opacity, 0);
            Track(b, b.Copy().Replace(a, stretch: true), b.Copy(), 0, b.Opacity);
        }
    }

    private void Track(Mobject original, Mobject from, Mobject to, float start, float end)
    {
        var part = original.Copy();
        Target.Add(part);
        _moving.Add((part, from, to, start, end));
    }

    public override void Interpolate(float alpha)
    {
        foreach (var (part, from, to, start, end) in _moving)
        {
            foreach (var ((p, f), t) in part.Family().Zip(from.Family()).Zip(to.Family()))
                p.Interpolate(f, t, alpha);
            part.Opacity = float.Lerp(start, end, alpha);
        }
    }

    public override void Setup(Scene scene) => scene.Remove(source);

    public override void CleanUp(Scene scene)
    {
        scene.Remove(Target);
        scene.Add(destination);
    }
}

/// <summary>FadeTransform applied to the children one for one.</summary>
public class FadeTransformPieces(Mobject source, Mobject destination) : FadeTransform(source, destination)
{
    protected override IReadOnlyList<Mobject> Pieces(Mobject m) => m.Submobjects.Count > 0 ? m.Submobjects : [m];
}

// ---------- Creation ----------

public class Uncreate(Mobject target) : ShowCreation(target)
{
    public override bool Removes => true;
    public override void Interpolate(float alpha) => base.Interpolate(1 - alpha);
    public override void CleanUp(Scene scene)
    {
        if (!scene.IsShown(Target)) base.Interpolate(1);
    }
}

/// <summary>Write, with every part drawn at the same time.</summary>
public class DrawBorderThenFill(Mobject target) : Write(target, 0);

/// <summary>Shows the children one more at a time.</summary>
public class ShowIncreasingSubsets(Mobject group) : Animation(group)
{
    private float[] _original = [];

    public override void Begin() => _original = [.. Target.Submobjects.Select(s => s.Opacity)];

    protected virtual bool Visible(int index, int shown) => index < shown;

    public override void Interpolate(float alpha)
    {
        var shown = (int)MathF.Round(alpha * _original.Length);
        for (var i = 0; i < _original.Length; i++)
            Target.Submobjects[i].Opacity = Visible(i, shown) ? _original[i] : 0;
    }
}

/// <summary>Shows only one child at a time, in order.</summary>
public class ShowSubmobjectsOneByOne(Mobject group) : ShowIncreasingSubsets(group)
{
    protected override bool Visible(int index, int shown) => index == shown - 1;
}

/// <summary>One animation per child, each starting a little after the last.</summary>
public class LaggedStartMap(Func<Mobject, Animation> make, Mobject group, float lag = 0.05f)
    : AnimationGroup(lag, [.. group.Submobjects.Select(make)])
{
    private readonly bool _removes = group.Submobjects.Count > 0 && make(group.Submobjects[0]).Removes;

    public override void CleanUp(Scene scene)
    {
        base.CleanUp(scene);
        if (_removes) scene.Remove(group);
    }
}

// ---------- Movement ----------

public class Rotate : Animation
{
    private readonly float _angle;
    private readonly Vector3 _axis;
    private readonly Vector3? _about;
    private (Mobject Part, Vector3[] Points)[] _start = [];
    private Vector3 _centre;

    public Rotate(Mobject target, float angle = MathF.PI, Vector3? axis = null, Vector3? about = null) : base(target) =>
        (_angle, _axis, _about) = (angle, Vector3.Normalize(axis ?? Vector3.UnitZ), about);

    public override void Begin()
    {
        _centre = _about ?? Target.Center;
        _start = [.. Target.Family().Select(m => (m, m.Points.ToArray()))];
    }

    public override void Interpolate(float alpha)
    {
        var turn = Quaternion.CreateFromAxisAngle(_axis, _angle * alpha);
        foreach (var (part, points) in _start)
            for (var i = 0; i < points.Length; i++)
                part.Points[i] = _centre + Vector3.Transform(points[i] - _centre, turn);
    }
}

/// <summary>A steady turn: one full circle in five seconds unless told otherwise.</summary>
public class Rotating : Rotate
{
    public Rotating(Mobject target, float angle = MathF.Tau, Vector3? axis = null, Vector3? about = null)
        : base(target, angle, axis, about)
    {
        RunTime = 5;
        Rate = Rates.Linear;
    }
}

public class MoveAlongPath(Mobject target, VMobject path) : Animation(target)
{
    public override void Interpolate(float alpha) => Target.MoveTo(path.PointFromProportion(alpha));
}

/// <summary>Two objects exchange places along curved paths.</summary>
public class Swap(Mobject first, Mobject second) : AnimationGroup(0,
    new MoveAlongPath(first, new ArcBetweenPoints(first.Center, second.Center)),
    new MoveAlongPath(second, new ArcBetweenPoints(second.Center, first.Center)));

/// <summary>Runs your code on every frame of the animation.</summary>
public class UpdateFromFunc(Mobject target, Action<Mobject> update) : Animation(target)
{
    public override void Interpolate(float alpha) => update(Target);
}

/// <summary>Like UpdateFromFunc, and also tells your code the progress from 0 to 1.</summary>
public class UpdateFromAlphaFunc(Mobject target, Action<Mobject, float> update) : Animation(target)
{
    public override void Interpolate(float alpha) => update(Target, alpha);
}

/// <summary>Keeps an object at the same offset from another. List it after that object's animation.</summary>
public class MaintainPositionRelativeTo(Mobject target, Mobject other) : Animation(target)
{
    private Vector3 _offset;
    public override void Begin() => _offset = Target.Center - other.Center;
    public override void Interpolate(float alpha) => Target.MoveTo(other.Center + _offset);
}
