using System.Numerics;
using ManimSharp.Core;
using ManimSharp.Interactive;
using ManimSharp.Rendering;
using ManimSharp.Text;

if (args.Contains("--live"))
{
    PreviewWindow.Show(new InteractiveScene([typeof(Tex).Assembly]));
    return;
}

// --from 2 jumps to the third Play call.
var from = Array.IndexOf(args, "--from");
var startAt = from >= 0 && from + 1 < args.Length ? int.Parse(args[from + 1]) : 0;
Scene Make() => new MatrixDemo { StartAt = startAt };

if (args.Contains("--write"))
{
    var path = Path.GetFullPath($"{nameof(MatrixDemo)}.mp4");
    VideoWriter.Write(Make, path);
    Console.WriteLine($"Saved {path}");
}
else
{
    PreviewWindow.Show(Make());
}

class MatrixDemo : Scene
{
    public override void Construct()
    {
        var table = TexGrids.Table(new[,] { { "x", "1", "2", "3" }, { "x^2", "1", "4", "9" } });
        Play(new ShowCreation(table.Lines));
        Play(new Write(table));
        Wait();
        Play(new FadeOut(table));

        var plane = new NumberPlane();
        var arrow = new Arrow(Vector3.Zero, new Vector3(1, 2, 0)).SetColor(Rgba.Pink);
        var matrix = TexGrids.Matrix(new[,] { { "1", "1" }, { "0", "1" } }).ToEdge(Dir.Up + Dir.Left);

        Play(new ShowCreation(plane), new ShowCreation(arrow), new Write(matrix));
        Wait();

        // A shear: the point (1, 2) goes to (3, 2).
        Play(new ApplyMatrix(plane, 1, 1, 0, 1) { RunTime = 3 },
             new Transform(arrow, new Arrow(Vector3.Zero, new Vector3(3, 2, 0)).SetColor(Rgba.Pink))
             { RunTime = 3 });
        Wait(2);
    }
}
