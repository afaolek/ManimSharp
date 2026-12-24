using System.Numerics;

namespace ManimSharp.Core;

/// <summary>
/// Turns one expression into another: symbols found in both glide across,
/// the rest fade out or in. Intended for Tex, where each part is one symbol.
/// </summary>
public class TransformMatchingTex(VMobject source, VMobject destination) : Animation(new VGroup())
{
    private readonly List<(VMobject Part, VMobject From, VMobject To)> _moving = [];

    public override void Begin()
    {
        _moving.Clear();
        Target.Submobjects.Clear();
        var unused = Symbols(destination).ToList();
        var done = new HashSet<VMobject>();
        foreach (var (from, to) in Forced(source, destination))
        {
            if (done.Contains(from) || !unused.Remove(to)) continue;
            done.Add(from);
            VMobject a = from.Copy(), b = to.Copy();
            VMobject.AlignPoints(a, b);
            Track(a, b);
        }

        foreach (var from in Symbols(source).Where(s => !done.Contains(s)))
        {
            var to = unused.Where(u => SameShape(from, u))
                           .MinBy(u => Vector3.Distance(from.Center, u.Center));
            if (to is null) Track(from, Invisible(from));
            else
            {
                unused.Remove(to);
                Track(from, to);
            }
        }
        foreach (var to in unused) Track(Invisible(to), to);
    }

    /// <summary>Pairs of symbols that must be matched, whatever their shapes.</summary>
    protected virtual IEnumerable<(VMobject From, VMobject To)> Forced(VMobject source, VMobject destination) => [];

    private static IEnumerable<VMobject> Symbols(VMobject m) =>
        m.Family().OfType<VMobject>().Where(p => p.Points.Count > 0);

    private static bool SameShape(VMobject a, VMobject b)
    {
        if (a.Points.Count != b.Points.Count) return false;
        var offset = b.Center - a.Center;
        return a.Points.Zip(b.Points).All(p => Vector3.Distance(p.First + offset, p.Second) < 0.01f);
    }

    private static VMobject Invisible(VMobject m)
    {
        var copy = m.Copy();
        copy.Opacity = 0;
        return copy;
    }

    private void Track(VMobject from, VMobject to)
    {
        var part = from.Copy();
        Target.Add(part);
        _moving.Add((part, from.Copy(), to.Copy()));
    }

    public override void Interpolate(float alpha)
    {
        foreach (var (part, from, to) in _moving)
            part.Interpolate(from, to, alpha);
    }

    public override void Setup(Scene scene) => scene.Remove(source);

    public override void CleanUp(Scene scene)
    {
        scene.Remove(Target);
        scene.Add(destination);
    }
}

/// <summary>Moves shapes that appear in both objects and fades the others.</summary>
public class TransformMatchingShapes(VMobject source, VMobject destination)
    : TransformMatchingTex(source, destination);
