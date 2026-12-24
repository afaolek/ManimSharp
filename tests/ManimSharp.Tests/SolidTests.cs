using System.Numerics;
using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class SolidTests
{
    [Fact]
    public void SolidsHaveTheExpectedShape()
    {
        Assert.InRange(new Sphere(2).Points[100].Length(), 1.99f, 2.01f);
        Assert.Equal(6, new Cube().Submobjects.Count);
        Assert.InRange(new Cube(2).Depth, 1.99f, 2.01f);
        var solid = new Dodecahedron(2);
        Assert.Equal(12, solid.Submobjects.Count);
        Assert.InRange(solid.Family().SelectMany(m => m.Points).Max(p => p.Length()), 1.99f, 2.01f);
    }

    [Fact]
    public void DotCloudsMorphByPadding()
    {
        var a = new DotCloud([Vector3.Zero]);
        var b = new DotCloud([Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ]);
        VMobject.AlignPoints(a, b);
        Assert.Equal(3, a.Points.Count);
        a.Interpolate(a.Copy(), b, 1);
        Assert.Equal(Vector3.UnitZ, a.Points[2]);
    }

    [Fact]
    public void MaterialsControlTheLight()
    {
        var (diffuse, shine) = Material.Flat.Light(Vector3.UnitZ, Vector3.UnitZ);
        Assert.Equal(1, diffuse);
        Assert.Equal(0, shine);
    }
}
