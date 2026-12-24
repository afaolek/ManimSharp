using System.Numerics;
using ManimSharp.Core;
using Xunit;
using Range = ManimSharp.Core.Range;

namespace ManimSharp.Tests;

public class AxesTests
{
    [Fact]
    public void Coordinates_follow_the_axes_when_moved()
    {
        var axes = new Axes(new Range(-3, 3), new Range(-1, 5), width: 6, height: 6);
        Assert.InRange(Vector3.Distance(new(1, -1, 0), axes.C2P(1, 1)), 0, 1e-4f);
        axes.Shift(Vector3.UnitX);
        Assert.InRange(Vector3.Distance(new(2, -1, 0), axes.C2P(1, 1)), 0, 1e-4f);
    }

    [Fact]
    public void Plot_breaks_at_an_asymptote()
    {
        var axes = new Axes(new Range(-3, 3), new Range(-3, 3));
        Assert.Equal(2, axes.Plot(x => 1 / x).Subpaths().Count);
    }

    private sealed class Silent : IFrameSink
    {
        public void Emit(IReadOnlyList<Mobject> mobjects) { }
    }

    private sealed class Tracking : Scene
    {
        public readonly ValueTracker Value = new(0);
        public VMobject Dot = null!;

        public override void Construct()
        {
            Dot = Updating.AlwaysRedraw(() => new Dot(new(Value.Value, 0, 0)));
            Add(Dot);
            Play(new ChangeValue(Value, 2));
        }
    }

    [Fact]
    public void Redrawn_objects_follow_a_tracker()
    {
        var scene = new Tracking();
        scene.Run(new Silent(), fps: 10);
        Assert.InRange(scene.Dot.Center.X, 1.99f, 2.01f);
    }
}
