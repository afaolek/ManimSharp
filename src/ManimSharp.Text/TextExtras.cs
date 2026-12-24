using ManimSharp.Core;

namespace ManimSharp.Text;

/// <summary>LaTeX in text mode, so words need no \text{...}. Maths goes between dollar signs.</summary>
public class TexText(string text) : Tex(text, true);

/// <summary>Moves the parts you name to their new places; the other symbols match by shape.</summary>
public class TransformMatchingStrings(Tex source, Tex destination, string[]? same = null,
    (string From, string To)[]? map = null) : TransformMatchingTex(source, destination)
{
    protected override IEnumerable<(VMobject From, VMobject To)> Forced(VMobject from, VMobject to)
    {
        foreach (var (a, b) in (map ?? []).Concat((same ?? []).Select(s => (s, s))))
            foreach (var (x, y) in source.Parts(a).Zip(destination.Parts(b)))
                foreach (var (g, h) in x.Submobjects.Cast<VMobject>().Zip(y.Submobjects.Cast<VMobject>()))
                    yield return (g, h);
    }
}

public class BulletedList : VGroup
{
    public BulletedList(params string[] items)
    {
        foreach (var item in items) Add(new TexText(@"$\bullet$\quad " + item));
        this.Arrange(Dir.Down, 0.4f);
        foreach (var line in Submobjects.Skip(1)) line.AlignTo(Submobjects[0], Dir.Left);
    }
}

/// <summary>A heading at the top of the frame with a line under it.</summary>
public class Title : VGroup
{
    public Title(string text)
    {
        var words = new TexText(text).Scale(1.3f).ToEdge(Dir.Up, 0.3f);
        var line = new Line(new(-5.5f, words.Bottom.Y - 0.15f, 0), new(5.5f, words.Bottom.Y - 0.15f, 0)) { StrokeWidth = 2 };
        Add(words, line);
    }
}

/// <summary>A brace beside an object, with a formula next to it.</summary>
public class BraceLabel : VGroup
{
    public Brace Brace { get; }
    public Tex Label { get; }

    public BraceLabel(Mobject target, string label, System.Numerics.Vector3? direction = null)
    {
        var side = direction ?? Dir.Down;
        Brace = new Brace(target, side);
        Label = new Tex(label).NextTo(Brace, side, 0.15f);
        Add(Brace, Label);
    }
}
