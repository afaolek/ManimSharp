using System.Numerics;
using ManimSharp.Core;
using Xunit;
using Range = ManimSharp.Core.Range;

namespace ManimSharp.Tests;

public class GraphingTests
{
    private static void Near(float expected, float actual) => Assert.InRange(actual - expected, -0.02f, 0.02f);

    [Fact]
    public void LinesAndPlanesConvertBothWaysAfterMoving()
    {
        var line = new NumberLine(new Range(0, 10), 5).Shift(new Vector3(1, 2, 0));
        Near(7, line.P2N(line.N2P(7)));
        var plane = new ComplexPlane().Scale(0.5f).Shift(new Vector3(1, 1, 0));
        var z = plane.P2N(plane.N2P(new Complex(3, -2)));
        Near(3, (float)z.Real);
        Near(-2, (float)z.Imaginary);
    }

    [Fact]
    public void ImplicitCircleIsOneClosedLoop()
    {
        var circle = new ImplicitCurve((x, y) => x * x + y * y - 4, new Range(-3, 3), new Range(-3, 3), 80);
        Assert.Equal(1, circle.Subpaths().Count);
        Near(2, circle.PointFromProportion(0.3f).Length());
        Near(0, Vector3.Distance(circle.Start, circle.End));
    }

    [Fact]
    public void GraphHelpersMeasureWhatTheyShould()
    {
        var axes = new Axes(new Range(0, 4), new Range(0, 16));
        Assert.Equal(4, axes.RiemannRectangles(x => x * x, 0, 2, 0.5f).Submobjects.Count);
        Near(4, Graphing.Slope(x => x * x, 2));
        var area = axes.Area(x => x * x, 1, 3);
        Near(axes.C2P(3, 9).Y, area.Top.Y);
        Near(axes.C2P(1, 0).X, area.Left.X);
    }

    [Fact]
    public void TrackersAndBarsChange()
    {
        Near(10, new ExponentialValueTracker().Between(1, 100, 0.5f));
        var chart = new BarChart([1, 2], max: 4, height: 4);
        chart.SetValues(4, 1);
        Near(4, chart.Bars[0].Height);
        Near(1, chart.Bars[1].Height);
    }
}
