using System.Numerics;
using ManimSharp.Core;
using Xunit;
using Range = ManimSharp.Core.Range;

namespace ManimSharp.Tests;

public class SurfaceTests
{
    private static Surface Plane() => Surface.Graph((x, y) => 0, new Range(0, 1), new Range(0, 1), 4);

    [Fact]
    public void Flat_surface_has_a_vertical_normal() =>
        Assert.InRange(Vector3.Distance(Vector3.UnitZ, Plane().Normal(12)), 0, 1e-4f);

    [Fact]
    public void Partial_surface_stops_halfway_and_keeps_its_vertices()
    {
        var part = Plane();
        part.BecomePartial(Plane(), 0, 0.5f);
        Assert.Equal(25, part.Points.Count);
        Assert.InRange(part.Bounds().Max.X, 0.499f, 0.501f);
    }

    [Fact]
    public void Surfaces_of_equal_resolution_can_be_aligned()
    {
        var a = Plane();
        VMobject.AlignPoints(a, Plane());
        Assert.Equal(25, a.Points.Count);
    }
}
