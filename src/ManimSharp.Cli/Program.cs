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
Scene Make() => new MediaDemo { StartAt = startAt };

if (args.Contains("--write"))
{
    var path = Path.GetFullPath($"{nameof(MediaDemo)}.mp4");
    VideoWriter.Write(Make, path);
    Console.WriteLine($"Saved {path}");
}
else
{
    PreviewWindow.Show(Make());
}

class MediaDemo : Scene
{
    public override void Construct()
    {
        const string house = """
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100">
              <polygon points="10,45 50,10 90,45" fill="#e06c5c"/>
              <rect x="20" y="45" width="60" height="45" fill="#58c4dd"/>
              <circle cx="50" cy="62" r="9" fill="none" stroke="#ffffff" stroke-width="3"/>
              <path d="M40 90 V80 A10 10 0 0 1 60 80 V90" fill="#444444"/>
            </svg>
            """;
        File.WriteAllText("house.svg", house);
        var drawing = new SvgMobject("house.svg");

        // Both files are optional: the scene runs without them.
        if (File.Exists("click.wav")) AddSound("click.wav");
        Play(new Write(drawing));
        Wait();

        if (File.Exists("photo.png"))
        {
            var photo = Images.Load("photo.png", height: 3).NextTo(drawing, Dir.Right, 0.5f);
            if (File.Exists("click.wav")) AddSound("click.wav");
            Play(new FadeIn(photo));
        }
        Wait(2);
    }
}
