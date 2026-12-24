using System.Numerics;
using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class GeometryTests
{
    private sealed class Script(Action<Scene> body) : Scene
    {
        public override void Construct() => body(this);
    }

    private sealed class Sink : IFrameSink
    {
        public void Emit(IReadOnlyList<Mobject> mobjects) { }
    }

    private static void Run(Action<Scene> body) => new Script(body).Run(new Sink(), 10);

    private static void Near(Vector3 expected, Vector3 actual) =>
        Assert.InRange(Vector3.Distance(expected, actual), 0, 0.02f);

    [Fact]
    public void ArcsBetweenPointsBulgeToTheRightWhenTurningAnticlockwise()
    {
        var arc = new ArcBetweenPoints(new(-1, 0, 0), new(1, 0, 0), MathF.PI);
        Near(new(-1, 0, 0), arc.Start);
        Near(new(1, 0, 0), arc.End);
        Near(new(0, -1, 0), arc.PointFromProportion(0.5f));
    }

    [Fact]
    public void ReplacementLeavesOnlyTheDestination() => Run(scene =>
    {
        Mobject square = new Square(), circle = new Circle();
        scene.Add(square);
        scene.Play(new ReplacementTransform(square, circle));
        Assert.Equal(1, scene.Mobjects.Count);
        Assert.Equal(true, scene.IsShown(circle));
    });

    [Fact]
    public void FadingOutPartOfAGroupKeepsItHidden() => Run(scene =>
    {
        var group = new Square().GetGrid(1, 3);
        scene.Add(group);
        scene.Play(new FadeOut(group[0], Dir.Up));
        Assert.Equal(0, group[0].Opacity);
        scene.Play(new FadeIn(group[0]));
        Assert.Equal(1, group[0].Opacity);
        scene.Play(new LaggedStartMap(m => new FadeOut(m), group) { RunTime = 1 });
        Assert.Equal(0, scene.Mobjects.Count);
    });

    [Fact]
    public void RotationAndSwapEndWhereExpected() => Run(scene =>
    {
        var line = new Line(Vector3.Zero, Vector3.UnitX);
        scene.Play(new Rotate(line, MathF.PI / 2, about: Vector3.Zero));
        Near(new(0, 1, 0), line.End);
        var a = new Dot(new(-2, 0, 0));
        var b = new Dot(new(2, 0, 0));
        scene.Play(new Swap(a, b));
        Near(new(2, 0, 0), a.Center);
        Near(new(-2, 0, 0), b.Center);
    });
}
