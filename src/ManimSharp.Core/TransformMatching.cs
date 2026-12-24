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

        foreach (var from in Symbols(source))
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
        copy.FillOpacity = 0;
        copy.StrokeColor = copy.StrokeColor with { A = 0 };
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
