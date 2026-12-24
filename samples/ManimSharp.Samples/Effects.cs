using System.Numerics;
using ManimSharp.Core;
using ManimSharp.Text;

namespace ManimSharp.Samples;

public class Effects : Scene
{
    public override void Construct()
    {
        var eq = new Tex(@"e^{i\pi} + 1 = 0").Scale(2);
        Play(new Write(eq));
        Play(new FlashAround(eq) { RunTime = 2 });
        Play(new FlashUnder(eq));
        Play(new WiggleOutThenIn(eq));
        Play(new ApplyWave(eq));
        Play(new CircleIndicate(eq));
        Play(new FocusOn(eq.Right));
        Play(new Flash(eq.Right));
        Play(new FadeOut(eq));

        var dot = new Dot(new(3, 0, 0), 0.15f).SetColor(Rgba.Yellow);
        var tail = new TracingTail(dot, Rgba.Yellow, 12);
        Add(tail);
        Play(new Rotate(dot, MathF.Tau, about: Vector3.Zero) { RunTime = 3, Rate = Rates.Linear });
        Remove(tail);
        Play(new Broadcast(Vector3.Zero));
        Play(new FadeOut(dot));

        var a = new Circle(1.5f).Shift(new Vector3(-1, 0, 0));
        var b = new Square(2.5f).Shift(new Vector3(1, 0, 0));
        Play(new ShowCreation(a), new ShowCreation(b));
        var parts = new VGroup(new Union(a, b), new Intersection(a, b), new Difference(a, b), new Exclusion(a, b));
        parts.Scale(0.45f).Arrange(Dir.Right, 0.4f).ToEdge(Dir.Down);
        Play(new LaggedStartMap(p => new FadeIn(p, Dir.Up), parts, 0.5f) { RunTime = 3 });

        var boundary = new AnimatedBoundary(a);
        Add(boundary);
        Wait(4);
    }
}
