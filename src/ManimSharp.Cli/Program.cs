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

var scene = new LessonDemo();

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

class LessonDemo : Scene
{
    public override void Construct()
    {
        var title = new PlainText("Solving a linear equation").ToEdge(Dir.Up);
        var first = new Tex("2x + 3 = 11");

        Play(new Write(title));
        Play(new Write(first));

        var brace = new Brace(first, Dir.Down);
        var note = new PlainText("Take away 3 from both sides", 0.7f).NextTo(brace, Dir.Down);
        Play(new ShowCreation(brace), new FadeIn(note));
        Wait(2);
        Play(new FadeOut(brace), new FadeOut(note));

        var current = first;
        foreach (var step in new[] { "2x = 11 - 3", "2x = 8", "x = 4" })
        {
            var next = new Tex(step);
            Play(new TransformMatchingTex(current, next));
            Wait();
            current = next;
        }

        var tail = current.Center + new Vector3(3, -1.5f, 0);
        var arrow = new Arrow(tail, current.Center + new Vector3(0.8f, -0.3f, 0)).SetColor(Rgba.Blue);
        var answer = new PlainText("Answer", 0.8f).NextTo(arrow, Dir.Right).Shift(new Vector3(0, -0.5f, 0));
        Play(new ShowCreation(arrow), new Write(answer));
        Wait(2);
    }
}
