using System.Numerics;
using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class PlacementTests
{
    private static void Near(Vector3 expected, Vector3 actual) =>
        Assert.InRange(Vector3.Distance(expected, actual), 0, 1e-3f);

    [Fact]
    public void SizingKeepsOrStretchesProportions()
    {
        var square = new Square(2).SetWidth(4);
        Assert.InRange(square.Height, 3.99f, 4.01f);
        square.SetHeight(1, stretch: true);
        Assert.InRange(square.Width, 3.99f, 4.01f);
    }

    [Fact]
    public void EdgesAlignAndEndsMove()
    {
        var a = new Square(2);
        var b = new Square(1).Shift(new Vector3(5, 5, 0));
        b.AlignTo(a, Dir.Up);
        Near(new(5, 0.5f, 0), b.Center);

        var line = new Line(Vector3.Zero, Vector3.UnitX).PutStartAndEndOn(new(1, 1, 0), new(1, -3, 0));
        Near(new(1, 1, 0), line.Start);
        Near(new(1, -3, 0), line.End);
    }

    [Fact]
    public void GridsHaveRowsAndColumns()
    {
        var grid = new Square(1).GetGrid(2, 3, 0);
        Assert.Equal(6, grid.Submobjects.Count);
        Assert.InRange(grid.Width, 2.99f, 3.01f);
        Assert.InRange(grid.Height, 1.99f, 2.01f);
        Near(new(-1, 0.5f, 0), grid[0].Center);
    }

    [Fact]
    public void ExtraCurvesKeepTheShape()
    {
        var circle = new Circle(1);
        var curves = circle.CurveCount;
        circle.InsertCurves(5);
        Assert.Equal(curves + 5, circle.CurveCount);
        Assert.InRange(circle.PointFromProportion(0.5f).Length(), 0.99f, 1.01f);
    }
}
