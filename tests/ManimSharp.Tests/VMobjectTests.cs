using System.Numerics;
using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class VMobjectTests
{
    [Fact]
    public void Square_has_four_curves() => Assert.Equal(4, new Square().CurveCount);

    [Fact]
    public void Circle_points_stay_near_the_radius()
    {
        var circle = new Circle(2);
        for (var i = 0; i <= 100; i++)
            Assert.InRange(circle.PointFromProportion(i / 100f).Length(), 1.99f, 2.01f);
    }

    [Fact]
    public void New_path_creates_a_second_subpath()
    {
        var v = new Line(Vector3.Zero, Vector3.UnitX);
        v.StartNewPath(new(0, 1, 0)).AddLineTo(new(1, 1, 0));
        Assert.Equal(2, v.Subpaths().Count);
    }

    [Fact]
    public void Partial_keeps_point_count_and_stops_halfway()
    {
        var source = new Square();
        var partial = source.Copy();
        partial.BecomePartial(source, 0, 0.5f);
        Assert.Equal(source.Points.Count, partial.Points.Count);
        Assert.Equal(new Vector3(-1, -1, 0), partial.Points[^1]);
    }

    [Fact]
    public void Align_matches_counts_and_subpaths()
    {
        VMobject a = new Square();
        VMobject b = new Circle();
        b.StartNewPath(new(3, 0, 0)).AddLineTo(new(4, 0, 0));
        VMobject.AlignPoints(a, b);
        Assert.Equal(a.Points.Count, b.Points.Count);
        Assert.Equal(2, b.Subpaths().Count);

        var mid = a.Copy();
        mid.Interpolate(a, b, 0.5f);
        Assert.Equal(a.Points.Count, mid.Points.Count);
    }

    [Fact]
    public void Copy_is_independent()
    {
        var a = new Square();
        a.Copy().Shift(Vector3.UnitX);
        Assert.Equal(Vector3.Zero, a.Center);
    }
}
