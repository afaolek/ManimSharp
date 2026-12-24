using System.Numerics;
using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class CameraTests
{
    private static void Near(Vector3 expected, Vector3 actual) =>
        Assert.InRange(Vector3.Distance(expected, actual), 0, 1e-4f);

    [Fact]
    public void Default_camera_leaves_flat_points_alone() =>
        Near(new(3, 2, 0), new CameraFrame().Project(new(3, 2, 0)));

    [Fact]
    public void Zooming_and_panning_magnify_about_the_new_centre()
    {
        var frame = new CameraFrame().Scale(0.5f).Shift(Vector3.UnitX);
        Near(new(2, 0, 0), frame.Project(new(2, 0, 0)));
    }

    [Fact]
    public void Tilting_by_90_degrees_puts_z_up_the_screen()
    {
        var p = new CameraFrame { Phi = 90 }.Project(Vector3.UnitZ);
        Near(new(0, 1, 0), p);
    }
}
