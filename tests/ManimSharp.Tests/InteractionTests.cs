using System.Numerics;
using ManimSharp.Core;
using Xunit;

namespace ManimSharp.Tests;

public class InteractionTests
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
    public void RestoringKeepsTheSameObjects() => Run(scene =>
    {
        var square = new Square();
        scene.Add(square);
        var saved = SceneSnapshot.Take(scene);
        square.Shift(new Vector3(3, 0, 0)).SetColor(Rgba.Red);
        scene.Add(new Circle());
        saved.Restore(scene);
        Assert.Equal(1, scene.Mobjects.Count);
        Assert.InRange(square.Center.X, -0.01f, 0.01f);
        Assert.Equal(Rgba.White, square.StrokeColor);
    });

    [Fact]
    public void SlidersFollowTheMouse()
    {
        var slider = new Slider(0, 10, length: 4, step: 1);
        slider.Press(new(1, 0, 0));
        Assert.Equal(8, slider.Value);
        slider.Drag(new(-9, 0, 0));
        Assert.Equal(0, slider.Value);
    }

    [Fact]
    public void ClicksFindObjectsAndPoints()
    {
        var camera = new CameraFrame();
        var small = new Square(1);
        Assert.Equal(true, ReferenceEquals(small, Picker.Pick([new Square(5), small], camera, Vector2.Zero)));
        camera.Phi = 60;
        var point = new Vector3(2, 1, 0);
        var seen = camera.Project(point);
        Assert.InRange(Vector3.Distance(point, Picker.OnPlane(camera, new(seen.X, seen.Y))), 0, 0.01f);
    }
}
