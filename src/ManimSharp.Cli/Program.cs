using System.Reflection;
using ManimSharp.Core;
using ManimSharp.Interactive;
using ManimSharp.Rendering;
using ManimSharp.Samples;
using ManimSharp.Text;

const string Help = """
    manimsharp <Scene> [--write] [--low] [--from N] [--assembly file.dll]
    manimsharp --list [--assembly file.dll]
    manimsharp --live
    """;

string? Value(string option)
{
    var i = Array.IndexOf(args, option);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

if (args.Contains("--live"))
{
    PreviewWindow.Show(new InteractiveScene([typeof(Tex).Assembly]));
    return 0;
}

var assembly = Value("--assembly") is { } file
    ? Assembly.LoadFrom(Path.GetFullPath(file))
    : typeof(SquareToCircle).Assembly;
var scenes = assembly.GetExportedTypes()
    .Where(t => t.IsSubclassOf(typeof(Scene)) && !t.IsAbstract
                && t.GetConstructor(Type.EmptyTypes) is not null)
    .ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);

LiveSession.Install(typeof(Tex).Assembly, assembly); // for scenes that call Embed()

if (args.Contains("--list"))
{
    foreach (var name in scenes.Keys.Order()) Console.WriteLine(name);
    return 0;
}

if (args.Length == 0 || !scenes.TryGetValue(args[0], out var type))
{
    Console.WriteLine(Help);
    return 1;
}

var startAt = int.TryParse(Value("--from"), out var n) ? n : 0;
Scene Make()
{
    var scene = (Scene)Activator.CreateInstance(type)!;
    scene.StartAt = startAt;
    return scene;
}

if (args.Contains("--write"))
{
    var path = Path.GetFullPath($"{type.Name}.mp4");
    var low = args.Contains("--low");
    VideoWriter.Write(Make, path, low ? 854 : 1920, low ? 480 : 1080);
    Console.WriteLine($"Saved {path}");
}
else PreviewWindow.Show(Make());

return 0;
