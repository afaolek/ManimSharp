using System.Numerics;
using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class FoundationTests
{
    private sealed class Script(Action<Script> body) : Scene
    {
        public override void Construct() => body(this);
    }

    private sealed class Sink : IFrameSink
    {
        public void Emit(IReadOnlyList<Mobject> mobjects) { }
    }

    private static void Run(Action<Scene> body) => new Script(body).Run(new Sink(), 10);

    [Fact]
    public void GradientsBlendBetweenStops()
    {
        Assert.Equal(0.5f, Gradient.At([0f, 1f, 0f], 0.25f));
        var a = new Line(Vector3.Zero, Vector3.UnitX) { StrokeColors = [Rgba.Black, Rgba.White] };
        var b = new Line(Vector3.Zero, Vector3.UnitX) { StrokeColor = Rgba.White };
        a.Interpolate(a.Copy(), b, 0.5f);
        Assert.Equal(2, a.StrokeColors.Count);
        Assert.InRange(a.StrokeColors[0].R, 0.49f, 0.51f);
    }

    [Fact]
    public void GroupsFadeAndMoveAsAnyMobject() => Run(scene =>
    {
        var group = new Group(new Square(), new Group(new Circle()));
        scene.Play(new FadeIn(group));
        Assert.Equal(1, group.Opacity);
        scene.Play(group.Animate(g => g.Shift(new Vector3(2, 0, 0))));
        Assert.InRange(group.Center.X, 1.99f, 2.01f);
        scene.Play(new FadeOut(group));
        Assert.Equal(0, scene.Mobjects.Count);
    });

    [Fact]
    public void SavedStateAndTargetCanBeAnimated() => Run(scene =>
    {
        var square = new Square();
        square.SaveState();
        square.GenerateTarget().Shift(new Vector3(3, 0, 0)).SetColor(Rgba.Red);
        scene.Play(new MoveToTarget(square));
        Assert.InRange(square.Center.X, 2.99f, 3.01f);
        Assert.Equal(Rgba.Red, square.StrokeColor);
        scene.Play(new Restore(square));
        Assert.InRange(square.Center.X, -0.01f, 0.01f);
        Assert.Equal(Rgba.White, square.StrokeColor);
    });

    [Fact]
    public void SizesAndCornersDescribeTheBox()
    {
        var square = new Square(2);
        Assert.Equal(2, square.Width);
        Assert.Equal(new Vector3(1, 1, 0), square.GetCorner(Dir.Up + Dir.Right));
        Assert.Equal(new Vector3(-1, 0, 0), square.Left);
        Assert.Equal(8, new CameraFrame().Height);
    }
}
