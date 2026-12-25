using System.Numerics;
using ManimSharp.Core;
using Xunit;
using Range = ManimSharp.Core.Range;

namespace ManimSharp.Tests;

public class FieldTests
{
    [Fact]
    public void FieldsDrawOneArrowPerPlace()
    {
        var field = new VectorField(p => new(-p.Y, p.X, 0), new Range(-1, 1), new Range(-1, 1));
        Assert.Equal(9, field.Submobjects.Count);
        Assert.Equal(0, field[4].Points.Count); // no arrow where the field is zero
    }

    [Fact]
    public void StreamLinesFollowTheField()
    {
        var lines = new StreamLines(_ => Vector3.UnitX, new Range(0, 2), new Range(0, 0), duration: 1);
        Assert.Equal(3, lines.Submobjects.Count);
        Assert.InRange(lines[0].Width, 0.94f, 1.06f);
    }

    [Fact]
    public void FractalViewsInterpolate()
    {
        var a = new MandelbrotFractal();
        var b = new MandelbrotFractal();
        b.View(new(0, 0), 1);
        a.Interpolate(a.Copy(), b, 1);
        Assert.InRange(a.Span, 0.99f, 1.01f);
    }
}
