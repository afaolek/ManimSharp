using ManimSharp.Core;
using ManimSharp.Text;
using Range = ManimSharp.Core.Range;

namespace ManimSharp.Samples;

public class SquareToCircle : Scene
{
    public override void Construct()
    {
        var square = new Square();
        var circle = new Circle().Rotate(MathF.PI / 4).SetColor(Rgba.Pink);
        Play(new ShowCreation(square));
        Play(new Transform(square, circle));
        Play(new FadeOut(square));
    }
}

public class LinearEquation : Scene
{
    public override void Construct()
    {
        var title = new PlainText("Solving a linear equation").ToEdge(Dir.Up);
        var current = new Tex("2x + 3 = 11");
        Play(new Write(title));
        Play(new Write(current));
        foreach (var step in new[] { "2x = 11 - 3", "2x = 8", "x = 4" })
        {
            Wait();
            var next = new Tex(step);
            Play(new TransformMatchingTex(current, next));
            current = next;
        }
        Play(new ShowCreation(new SurroundingRectangle(current)));
        Wait(2);
    }
}

public class TangentToParabola : Scene
{
    public override void Construct()
    {
        var axes = new Axes(new Range(-3, 3), new Range(-1, 5));
        var x = new ValueTracker(-1.7f);
        var tangent = Updating.AlwaysRedraw(() =>
        {
            float a = x.Value, m = 2 * a, h = 0.6f;
            return new Line(axes.C2P(a - h, a * a - m * h), axes.C2P(a + h, a * a + m * h))
                .SetColor(Rgba.Pink);
        });

        Play(new ShowCreation(axes), new Write(axes.NumberLabels()));
        Play(new ShowCreation(axes.Plot(v => v * v)));
        Play(new FadeIn(tangent));
        Play(new ChangeValue(x, 1.7f) { RunTime = 4 });
        Wait();
    }
}

public class Shear : Scene
{
    public override void Construct()
    {
        var plane = new NumberPlane();
        Play(new ShowCreation(plane));
        Play(new ApplyMatrix(plane, 1, 1, 0, 1) { RunTime = 3 });
        Wait();
    }
}

public class Saddle : Scene
{
    public override void Construct()
    {
        var axes = new ThreeDAxes(new Range(-3, 3), new Range(-3, 3), new Range(-2, 2));
        Frame.Theta = 30;
        Frame.Phi = 70;
        Play(new ShowCreation(axes), new FadeIn(axes.Labels()));
        Play(new ShowCreation(axes.Graph((x, y) => (x * x - y * y) / 5)) { RunTime = 2 });
        Frame.StartRotating(20);
        Wait(6);
    }
}
