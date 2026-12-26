using System.CommandLine;
using System.Reflection;
using ManimSharp.Cli;
using ManimSharp.Core;
using ManimSharp.Interactive;
using ManimSharp.Rendering;
using ManimSharp.Samples;
using ManimSharp.Text;

var target = new Argument<string?>("target")
{
    Arity = ArgumentArity.ZeroOrOne,
    Description = "A scene name, or a .cs file containing scenes.",
};
var sceneName = new Argument<string?>("scene")
{
    Arity = ArgumentArity.ZeroOrOne,
    Description = "Which scene to run, when the file holds several.",
};
var write = new Option<bool>("--write", "-w") { Description = "Write an MP4 instead of opening the preview." };
var low = new Option<bool>("--low", "-l") { Description = "With --write: a quick 854x480 draft." };
var output = new Option<string?>("--output", "-o") { Description = "With --write: the video file to create." };
var from = new Option<int>("--from") { Description = "Skip to this Play call, counting from 0." };
var library = new Option<string?>("--assembly", "-a") { Description = "Take scenes from your own compiled library (.dll)." };
var list = new Option<bool>("--list") { Description = "List the available scenes." };
var live = new Option<bool>("--live") { Description = "Type C# at a prompt beside an empty scene." };
var create = new Option<string?>("--new") { Description = "Create a starter file, for example --new Lesson." };

var root = new RootCommand("ManimSharp: mathematical animations in C#.")
    { target, sceneName, write, low, output, from, library, list, live, create };

root.SetAction(parse =>
{
    if (parse.GetValue(create) is { } newName) return ScriptLoader.Create(newName);

    if (parse.GetValue(live))
    {
        PreviewWindow.Show(new InteractiveScene([typeof(Tex).Assembly]));
        return 0;
    }

    var first = parse.GetValue(target);
    var wanted = first;
    Assembly? assembly;

    if (first?.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) == true)
    {
        assembly = ScriptLoader.Load(first, typeof(Scene).Assembly, typeof(Tex).Assembly);
        if (assembly is null) return 1;
        wanted = parse.GetValue(sceneName);
    }
    else assembly = parse.GetValue(library) is { } dll
        ? Assembly.LoadFrom(Path.GetFullPath(dll))
        : typeof(SquareToCircle).Assembly;

    var scenes = assembly.GetExportedTypes()
        .Where(t => t.IsSubclassOf(typeof(Scene)) && !t.IsAbstract
                    && t.GetConstructor(Type.EmptyTypes) is not null)
        .ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);

    if (parse.GetValue(list))
    {
        foreach (var name in scenes.Keys.Order()) Console.WriteLine(name);
        return 0;
    }

    // A file with a single scene needs no name.
    if (wanted is null && first is not null && scenes.Count == 1) wanted = scenes.Keys.Single();

    if (wanted is null || !scenes.TryGetValue(wanted, out var type))
    {
        Console.Error.WriteLine(wanted is null && first is null
            ? "Give a scene name or a .cs file. See manimsharp --help."
            : $"Choose a scene: {string.Join(", ", scenes.Keys.Order())}");
        return 1;
    }

    LiveSession.Install(typeof(Tex).Assembly, assembly); // for scenes that call Embed()

    var startAt = parse.GetValue(from);
    Scene Make()
    {
        var scene = (Scene)Activator.CreateInstance(type)!;
        scene.StartAt = startAt;
        return scene;
    }

    if (parse.GetValue(write))
    {
        var path = Path.GetFullPath(parse.GetValue(output) ?? $"{type.Name}.mp4");
        var draft = parse.GetValue(low);
        VideoWriter.Write(Make, path, draft ? 854 : 1920, draft ? 480 : 1080);
        Console.WriteLine($"Saved {path}");
    }
    else PreviewWindow.Show(Make());

    return 0;
});

return root.Parse(args).Invoke();
