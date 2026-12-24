using System.Numerics;
using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class GridTests
{
    private static void Near(Vector3 expected, Vector3 actual) =>
        Assert.InRange(Vector3.Distance(expected, actual), 0, 1e-3f);

    private static VMobject[,] Four() =>
        new VMobject[,] { { new Square(1), new Square(1) }, { new Square(1), new Square(1) } };

    [Fact]
    public void Matrix_places_entries_in_rows_and_columns()
    {
        var m = new Matrix(Four(), gapX: 1, gapY: 1);
        Near(new(-1, 1, 0), m.Entry(0, 0).Center);
        Near(new(1, -1, 0), m.Entry(1, 1).Center);
    }

    private sealed class Silent : IFrameSink
    {
        public void Emit(IReadOnlyList<Mobject> mobjects) { }
    }

    private sealed class Shear : Scene
    {
        public readonly Line Line = new(Vector3.Zero, Vector3.UnitY);
        public override void Construct() => Play(new ApplyMatrix(Line, 1, 1, 0, 1));
    }

    [Fact]
    public void ApplyMatrix_shears_the_unit_vector()
    {
        var scene = new Shear();
        scene.Run(new Silent(), fps: 10);
        Near(new(1, 1, 0), scene.Line.Points[^1]);
    }
}
