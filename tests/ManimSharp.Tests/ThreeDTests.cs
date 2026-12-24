using System.Numerics;
using ManimSharp.Core;
using Xunit;
using Range = ManimSharp.Core.Range;

namespace ManimSharp.Tests;

public class ThreeDTests
{
    private static void Near(Vector3 expected, Vector3 actual) =>
        Assert.InRange(Vector3.Distance(expected, actual), 0, 1e-3f);

    [Fact]
    public void Three_d_coordinates_map_onto_the_axes()
    {
        var axes = new ThreeDAxes(new Range(-3, 3), new Range(-3, 3), new Range(-2, 2));
        Near(new(1, 2, 1), axes.C2P(1, 2, 1));
    }

    [Fact]
    public void Rolling_the_camera_turns_the_picture()
    {
        Near(new(0, -1, 0), new CameraFrame { Gamma = 90 }.Project(Vector3.UnitX));
    }

    private sealed class Two(float shift) : Scene
    {
        public override void Construct()
        {
            var square = new Square();
            Play(new FadeIn(square));
            Play(square.Animate(s => s.Shift(new(shift, 0, 0))));
        }
    }

    private static IReadOnlyDictionary<int, string> Hashes(float shift)
    {
        var hasher = new FrameHasher("test");
        new Two(shift).Run(hasher, fps: 10);
        return hasher.Finish();
    }

    [Fact]
    public void Only_the_edited_segment_changes_its_fingerprint()
    {
        var before = Hashes(1);
        var after = Hashes(2);
        Assert.Equal(before[0], after[0]);
        Assert.Equal(false, before[1] == after[1]);
        Assert.Equal(before[1], Hashes(1)[1]);
    }
}
