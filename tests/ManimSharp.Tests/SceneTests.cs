using System.Numerics;
using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class SceneTests
{
    private sealed class Counter : IFrameSink
    {
        public int Frames;
        public void Emit(IReadOnlyList<Mobject> mobjects) => Frames++;
    }

    private sealed class Demo : Scene
    {
        public readonly Square Square = new();

        public override void Construct()
        {
            Play(new ShowCreation(Square));
            Play(Square.Animate(s => s.Shift(Vector3.UnitX)));
            Wait(0.5f);
        }
    }

    [Fact]
    public void Scene_emits_the_right_frames_and_ends_in_the_final_state()
    {
        var scene = new Demo();
        var sink = new Counter();
        scene.Run(sink, fps: 10);

        Assert.Equal(25, sink.Frames);
        Assert.Equal(1, scene.Mobjects.Count);
        Assert.Equal(Vector3.UnitX, scene.Square.Center);
    }

    private sealed class Leaving : Scene
    {
        public override void Construct() => Play(new FadeOut(new Circle()));
    }

    [Fact]
    public void FadeOut_removes_its_target()
    {
        var scene = new Leaving();
        scene.Run(new Counter(), fps: 10);
        Assert.Equal(0, scene.Mobjects.Count);
    }
}
