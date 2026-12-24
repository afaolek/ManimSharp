using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class CompositionTests
{
    private sealed class Counter : IFrameSink
    {
        public int Frames;
        public void Emit(IReadOnlyList<Mobject> mobjects) => Frames++;
    }

    private sealed class Staggered : Scene
    {
        public readonly Square First = new();
        public readonly Circle Second = new();

        public override void Construct()
        {
            Play(new Succession(new FadeIn(First), new FadeOut(First), new FadeIn(Second)));
            Play(new Indicate(Second));
        }
    }

    [Fact]
    public void Succession_runs_in_order_and_cleans_up()
    {
        var scene = new Staggered();
        var sink = new Counter();
        scene.Run(sink, fps: 10);

        Assert.Equal(40, sink.Frames);
        Assert.Equal(1, scene.Mobjects.Count);
        Assert.Equal<Mobject>(scene.Second, scene.Mobjects[0]);
    }

    [Fact]
    public void StartAt_skips_earlier_frames_but_keeps_the_state()
    {
        var scene = new Staggered { StartAt = 1 };
        var sink = new Counter();
        scene.Run(sink, fps: 10);

        Assert.Equal(10, sink.Frames);
        Assert.Equal(1, scene.Mobjects.Count);
    }
}
