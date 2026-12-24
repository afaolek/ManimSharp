using System.Numerics;
using ManimSharp.Core;

namespace ManimSharp.Samples;

public class ObjectMethods : Scene
{
    public override void Construct()
    {
        var grid = new Square(0.6f) { FillOpacity = 1 }.GetGrid(4, 6, 0.2f);
        grid.SetColorByGradient(Rgba.Blue, Rgba.Green, Rgba.Yellow);
        Play(new LaggedStart([.. grid.Submobjects.Select(s => new FadeIn(s) { RunTime = 0.4f })]));

        Play(grid.Animate(g => g.SetWidth(10, stretch: true)));
        Play(grid.Animate(g => g.Shuffle(seed: 3).ArrangeInGrid(3, 8, 0.2f), runTime: 2));
        Play(grid.Animate(g => g.SetHeight(1.5f).ToCorner(Dir.Up + Dir.Left)));

        var arrow = new Line(Vector3.Zero, Dir.Right) { StrokeWidth = 8 };
        Play(new ShowCreation(arrow));
        Play(arrow.Animate(a => a.PutStartAndEndOn(grid.GetCorner(Dir.Down + Dir.Right), new(4, -2, 0))));
        Wait();
    }
}
