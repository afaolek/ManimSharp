using System.Numerics;
using ManimSharp.Core;

namespace ManimSharp.Samples;

public class Foundations : Scene
{
    public override void Construct()
    {
        var wave = new VMobject { StrokeColors = [Rgba.Blue, Rgba.Green, Rgba.Yellow, Rgba.Red] };
        wave.SetAsCorners([.. Enumerable.Range(0, 101).Select(i =>
            new Vector3(i / 10f - 5, MathF.Sin(i / 8f) + 2, 0))]);
        wave.StrokeWidths = [1, 14, 1];

        var square = new Square { FillOpacity = 1, FillColors = [Rgba.Pink, Rgba.Blue] };
        square.Shift(new Vector3(-3, -1, 0));
        var circle = new Circle { FillOpacity = 1 }.SetFill(Rgba.Green).SetBackstroke(Rgba.Black, 16);
        circle.Shift(new Vector3(-2.2f, -1, 0)).SetZIndex(1);
        var group = new Group(square, circle);

        Play(new ShowCreation(wave) { RunTime = 2 });
        Play(new FadeIn(group));
        group.SaveState();
        group.GenerateTarget().Shift(new Vector3(5, 0, 0)).SetOpacity(0.4f);
        Play(new MoveToTarget(group));
        Play(new Restore(group));
        Wait();
    }
}
