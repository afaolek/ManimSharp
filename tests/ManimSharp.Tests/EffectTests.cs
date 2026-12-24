using System.Numerics;
using ManimSharp.Core;
using ManimSharp.Text;
using Xunit;

namespace ManimSharp.Tests;

public class EffectTests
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

    [Fact]
    public void EmphasisLeavesNothingBehind() => Run(scene =>
    {
        var square = new Square();
        scene.Add(square);
        scene.Play(new FlashAround(square));
        scene.Play(new Flash(Vector3.Zero));
        scene.Play(new Broadcast(Vector3.Zero));
        scene.Play(new WiggleOutThenIn(square));
        scene.Play(new ApplyWave(square));
        Assert.Equal(1, scene.Mobjects.Count);
        Assert.InRange(square.Width, 1.99f, 2.01f);
    });

    [Fact]
    public void PhaseFlowFollowsTheField() => Run(scene =>
    {
        var dot = new Dot(new(1, 0, 0));
        scene.Play(new PhaseFlow(dot, p => new(-p.Y, p.X, 0), MathF.PI / 2));
        Assert.InRange(Vector3.Distance(dot.Center, new(0, 1, 0)), 0, 0.02f);
    });

    [Fact]
    public void TracesRememberAndForget() => Run(scene =>
    {
        var dot = new Dot();
        var path = new TracedPath(() => dot.Center);
        var tail = new TracingTail(dot, seconds: 0.5f);
        scene.Add(dot, path, tail);
        scene.Play(dot.Animate(d => d.Shift(new Vector3(4, 0, 0)), runTime: 2, rate: Rates.Linear));
        Assert.InRange(path.Width, 3.7f, 4.01f);
        Assert.InRange(tail.Width, 0.8f, 1.2f);
    });

    [Fact]
    public void PathDataReadsBackTheSameShape()
    {
        var circle = new Circle(2);
        var back = SvgImporter.ParsePath(circle.ToSvgPathData(100));
        Assert.InRange(back.Width, 399, 401);
        Assert.InRange(back.Height, 399, 401);
    }
}
