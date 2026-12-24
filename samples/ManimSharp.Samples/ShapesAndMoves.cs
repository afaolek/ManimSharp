using System.Numerics;
using ManimSharp.Core;

namespace ManimSharp.Samples;

public class ShapesAndMoves : Scene
{
    public override void Construct()
    {
        var shapes = new VGroup(new Rectangle(1.6f, 1), new RoundedRectangle(1.6f, 1, 0.3f), new Triangle(0.7f),
            new RegularPolygon(6, 0.7f), new Ellipse(1.6f, 1), new Sector(0.8f), new Annulus(0.4f, 0.7f));
        shapes.Arrange(Dir.Right, 0.3f).SetColor(Rgba.Blue);
        Play(new LaggedStartMap(s => new DrawBorderThenFill(s), shapes, 0.2f) { RunTime = 3 });
        Play(new Swap(shapes[0], shapes[6]));
        Play(new Rotate(shapes[2]), new GrowFromEdge(new Underline(shapes), Dir.Left));

        var arrow = new CurvedArrow(shapes[1].Top + Dir.Up * 0.2f, shapes[5].Top + Dir.Up * 0.2f, -MathF.PI / 2);
        Play(new ShowCreation(arrow));
        var vector = new VectorArrow(new(3, -2, 0));
        Play(new GrowArrow(vector));
        Play(new ShowCreation(new DashedLine(new(-5, -2.5f, 0), new(5, -2.5f, 0))));

        var dot = new Dot(radius: 0.15f).SetColor(Rgba.Yellow);
        Play(new MoveAlongPath(dot, new CubicBezier(new(-5, -2, 0), new(-2, 1, 0), new(2, -5, 0), new(5, -2, 0))) { RunTime = 2 });
        Play(new TransformFromCopy(shapes[3], new Cross(shapes[3])));
        Play(new FadeTransform(vector, new Triangle().Shift(new(3, -1, 0))));
        Play(new LaggedStartMap(s => new FadeOut(s, Dir.Up), shapes) { RunTime = 2 });
        Play(new Uncreate(arrow));
        Wait();
    }
}
