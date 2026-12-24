using System.Numerics;
using ManimSharp.Core;
using ManimSharp.Interactive;
using ManimSharp.Rendering;
using ManimSharp.Text;
using Range = ManimSharp.Core.Range;

if (args.Contains("--live"))
{
    PreviewWindow.Show(new InteractiveScene([typeof(Tex).Assembly]));
    return;
}

var scene = new PolishDemo();

// --from 2 jumps to the third Play call.
var from = Array.IndexOf(args, "--from");
if (from >= 0 && from + 1 < args.Length) scene.StartAt = int.Parse(args[from + 1]);

if (args.Contains("--write"))
{
    var path = Path.GetFullPath($"{scene.GetType().Name}.mp4");
    VideoWriter.Write(scene, path);
    Console.WriteLine($"Saved {path}");
}
else
{
    PreviewWindow.Show(scene);
}

class PolishDemo : Scene
{
    public override void Construct()
    {
        var title = new PlainText("Square numbers").ToEdge(Dir.Up);
        var dots = new VGroup();
        for (var row = 0; row < 4; row++)
            for (var col = 0; col < 4; col++)
                dots.Add(new Dot(new Vector3(col * 0.6f - 0.9f, row * 0.6f - 0.9f, 0), 0.15f));

        var result = new Tex("4^2 = 16").NextTo(dots, Dir.Down, 0.8f);
        var box = new SurroundingRectangle(result);

        Play(new Write(title));
        Play(new LaggedStart([.. dots.Submobjects.Cast<VMobject>().Select(d => new GrowFromCenter(d))]));
        Play(new Write(result));
        Play(new Succession(new Indicate(dots), new ShowCreation(box), new Indicate(result)));
        Wait(2);
    }
}
