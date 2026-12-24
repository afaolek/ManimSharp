using System.Numerics;
using ManimSharp.Core;
using ManimSharp.Text;
using Range = ManimSharp.Core.Range;

namespace ManimSharp.Samples;

public class GraphTools : Scene
{
    public override void Construct()
    {
        static float F(float x) => x * x / 4;
        var axes = new Axes(new Range(-1, 5), new Range(-1, 7), 10, 6.5f);
        var graph = axes.Plot(F);
        Play(new ShowCreation(axes), new FadeIn(axes.AxisTitles()));
        Play(new ShowCreation(graph), new Write(axes.GraphLabel(F, @"y = \frac{x^2}{4}")));

        var bars = axes.RiemannRectangles(F, 0, 4, 1);
        Play(new ShowCreation(bars));
        Play(new ReplacementTransform(bars, axes.RiemannRectangles(F, 0, 4, 0.25f)));
        Play(new FadeIn(axes.Area(F, 0, 4)));

        var x = new ValueTracker(1);
        var tangent = Updating.AlwaysRedraw(() => axes.TangentLine(F, x.Value));
        Play(new ShowCreation(tangent));
        Play(new ChangeValue(x, 4) { RunTime = 3 });
        Wait();
        Clear();

        var plane = new ComplexPlane();
        Play(new ShowCreation(plane), new FadeIn(plane.CoordinateLabels()));
        var curve = plane.PlotImplicit((a, b) => a * a / 9 + b * b / 4 - 1).SetColor(Rgba.Yellow);
        Play(new ShowCreation(curve));
        Play(new ApplyComplexFunction(curve, z => z * z / 3) { RunTime = 2 });
        Clear();

        var chart = new BarChart([3, 7, 5, 2], max: 10);
        Play(new ShowCreation(chart), new FadeIn(chart.BarLabels("JSS1", "JSS2", "SS1", "SS2")));
        Play(chart.Animate(c => c.SetValues(6, 4, 9, 8), runTime: 2));
        Wait();
    }

    private void Clear() => Play(new FadeOut(new Group([.. Mobjects])));
}
