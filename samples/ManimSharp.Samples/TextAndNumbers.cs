using System.Numerics;
using ManimSharp.Core;
using ManimSharp.Text;

namespace ManimSharp.Samples;

public class TextAndNumbers : Scene
{
    public override void Construct()
    {
        var title = new Title("Completing the square");
        Play(new Write(title));

        var first = new Tex("x^2 + 6x + 5 = 0", new() { ["x"] = Rgba.Blue, ["5"] = Rgba.Yellow });
        Play(new Write(first));
        var second = new Tex("x^2 + 6x = -5", new() { ["x"] = Rgba.Blue, ["5"] = Rgba.Yellow });
        Play(new TransformMatchingStrings(first, second, same: ["x^2", "6x", "5"]) { RunTime = 2 });
        Play(new Indicate(second.Part("-5")));
        Play(new FadeOut(second));

        var list = new BulletedList("Halve the coefficient of $x$", "Square it", "Add it to both sides");
        Play(new LaggedStartMap(line => new FadeIn(line, Dir.Right), list, 0.4f) { RunTime = 2 });
        Play(new FadeOut(list));

        var count = new DecimalNumber(100, 1).Scale(2);
        Play(new FadeIn(count));
        Play(new ChangeDecimalToValue(count, 2500) { RunTime = 2 });
        var braced = new BraceLabel(count, @"\text{total}");
        Play(new ShowCreation(braced));
        Play(new FadeOut(count), new FadeOut(braced));

        var words = new MarkupText("Text can be <b>bold</b> or <span color=\"#FFFF00\">coloured</span>").ToEdge(Dir.Down);
        var code = new Code("for i in range(10):  # squares\n    print(i ** 2)");
        Play(new Write(words), new Write(code));
        code.SetColorByText("print", Rgba.Pink);
        Wait();
    }
}
