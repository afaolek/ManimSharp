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

var scene = new SurfaceDemo();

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

class SurfaceDemo : Scene
{
    public override void Construct()
    {
        var range = new Range(-3, 3, 0.5f);
        Func<float, float, float> saddle = (x, y) => (x * x - y * y) / 4;
        Func<float, float, float> bowl = (x, y) => (x * x + y * y) / 6;

        var title = new Tex(@"z = \tfrac{1}{4}(x^2 - y^2)").Shift(new Vector3(-4, 3, 0)).FixInFrame();
        var surface = Surface.Graph(saddle, range, range);
        var mesh = Surface.Wireframe(saddle, range, range);

        Frame.Theta = 30;
        Frame.Phi = 65;
        Frame.StartRotating(20);

        Play(new Write(title), new ShowCreation(surface) { RunTime = 2 });
        Play(new ShowCreation(mesh));
        Wait(4);
        Play(new FadeOut(mesh), new FadeOut(title));
        Play(new Transform(surface, Surface.Graph(bowl, range, range)) { RunTime = 3 });
        Wait(4);
    }
}
