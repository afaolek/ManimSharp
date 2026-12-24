using System.Numerics;
using ManimSharp.Core;

namespace ManimSharp.Tests;

public class ViewControlTests
{
    [Fact]
    public void Panning_moves_the_picture_with_the_mouse_even_when_tilted()
    {
        var camera = new CameraFrame { Theta = 40, Phi = 60 };
        var control = new ViewControl();
        control.Pan(100, 0, 800, camera); // 100 of 800 pixels = 1 of 8 units
        var moved = control.Apply(camera).Project(Vector3.Zero);
        Assert.InRange(Vector3.Distance(new(1, 0, 0), moved), 0, 1e-3f);
        Assert.Equal(Vector3.Zero, camera.Center);
    }

    [Fact]
    public void Reset_restores_the_scene_camera()
    {
        var control = new ViewControl();
        control.Zoom(3);
        control.Orbit(10, -20);
        control.Reset();
        Assert.InRange(control.Apply(new CameraFrame()).Height, 7.999f, 8.001f);
    }
}
