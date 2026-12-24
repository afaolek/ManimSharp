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

// --from 2 jumps to the third Play call.
var from = Array.IndexOf(args, "--from");
var startAt = from >= 0 && from + 1 < args.Length ? int.Parse(args[from + 1]) : 0;
Scene Make() => new ThreeDDemo { StartAt = startAt };

if (args.Contains("--write"))
{
    var path = Path.GetFullPath($"{nameof(ThreeDDemo)}.mp4");
    VideoWriter.Write(Make, path);
    Console.WriteLine($"Saved {path}");
}
else
{
    PreviewWindow.Show(Make());
}

class ThreeDDemo : Scene
{
    public override void Construct()
    {
        var axes = new ThreeDAxes(new Range(-3, 3), new Range(-3, 3), new Range(-2, 2));
        var labels = axes.Labels();
        var surface = axes.Graph((x, y) => MathF.Sin(x) * MathF.Cos(y));
        var title = new Tex(@"z = \sin x \cos y").Shift(new Vector3(-4, 3, 0)).FixInFrame();

        Frame.Theta = 30;
        Frame.Phi = 70;

        Play(new ShowCreation(axes), new FadeIn(labels), new Write(title));
        Play(new ShowCreation(surface) { RunTime = 2 });
        Play(new Reorient(Frame, 120, 60) { RunTime = 3 });
        Play(new Reorient(Frame, 120, 60, gamma: 15));
        Play(new Reorient(Frame, 30, 70, gamma: 0) { RunTime = 2 });
        Wait();
    }
}
