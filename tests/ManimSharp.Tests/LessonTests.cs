using System.Numerics;
using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class LessonTests
{
    private static void Near(Vector3 expected, Vector3 actual) =>
        Assert.InRange(Vector3.Distance(expected, actual), 0, 1e-3f);

    [Fact]
    public void NextTo_leaves_the_requested_gap()
    {
        var a = new Square();
        var b = new Square().NextTo(a, Dir.Right, 0.5f);
        Near(new(2.5f, 0, 0), b.Center);
    }

    [Fact]
    public void ToEdge_moves_along_one_axis_only()
    {
        var s = new Square().Shift(Vector3.UnitX).ToEdge(Dir.Up);
        Near(new(1, 2.5f, 0), s.Center);
    }

    private sealed class Silent : IFrameSink
    {
        public void Emit(IReadOnlyList<Mobject> mobjects) { }
    }

    private sealed class Rearrange : Scene
    {
        public readonly VGroup Before = new(new Square(), new Circle().Shift(new(3, 0, 0)));
        public readonly VGroup After = new(new Square().Shift(new(3, 0, 0)));

        public override void Construct()
        {
            Add(Before);
            Play(new TransformMatchingTex(Before, After));
        }
    }

    [Fact]
    public void Matching_transform_leaves_only_the_destination()
    {
        var scene = new Rearrange();
        scene.Run(new Silent(), fps: 10);
        Assert.Equal(1, scene.Mobjects.Count);
        Assert.Equal<Mobject>(scene.After, scene.Mobjects[0]);
    }
}
