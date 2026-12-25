using System.Collections.Concurrent;
using System.Numerics;
using System.Reflection;
using ManimSharp.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;

namespace ManimSharp.Interactive;

/// <summary>What can be called by name at the prompt.</summary>
public sealed class LiveGlobals(Scene scene, IReadOnlyDictionary<string, object?> variables)
{
    public Scene Scene => scene;
    public CameraFrame Frame => scene.Frame;
    public IReadOnlyList<Mobject> Mobjects => scene.Mobjects;
    public Mobject? Selected => scene.Selected;
    public IReadOnlyDictionary<string, object?> Passed => variables;

    public void Play(params Animation[] animations) => scene.Play(animations);
    public void Add(params Mobject[] mobjects) => scene.Add(mobjects);
    public void Remove(params Mobject[] mobjects) => scene.Remove(mobjects);
    public void Wait(float seconds = 1) => scene.Wait(seconds);
    public void AddSound(string path) => scene.AddSound(path);
    public void Clear() => scene.Remove([.. scene.Mobjects]);
}

/// <summary>A C# prompt working on a running scene, with checkpoints.</summary>
public static class LiveSession
{
    private const string Help = """
        :run file.csx     run a file; running it again first goes back to where it started
        :watch file.csx   run it again every time you save it
        :unwatch          stop watching
        :save name        remember the scene and your variables
        :restore name     go back
        :list             what is on screen
        exit              leave (a scene that called Embed then carries on)
        """;

    private static readonly ConcurrentDictionary<TextReader, ConcurrentQueue<string?>> Readers = new();

    /// <summary>Makes Scene.Embed open this prompt.</summary>
    public static void Install(params Assembly[] assemblies) =>
        Scene.Embedder = (scene, variables) => Run(scene, assemblies, variables);

    // One thread per input, so that the window keeps drawing while you type.
    private static ConcurrentQueue<string?> Lines(TextReader reader) => Readers.GetOrAdd(reader, r =>
    {
        var queue = new ConcurrentQueue<string?>();
        new Thread(() =>
        {
            string? line;
            do queue.Enqueue(line = r.ReadLine());
            while (line is not null);
        }) { IsBackground = true }.Start();
        return queue;
    });

    public static void Run(Scene scene, IEnumerable<Assembly> extraAssemblies, object? variables = null,
                           TextReader? input = null)
    {
        var lines = Lines(input ?? Console.In);
        var passed = variables?.GetType().GetProperties()
            .ToDictionary(p => p.Name, p => p.GetValue(variables)) ?? [];

        var assemblies = extraAssemblies.Distinct().ToArray();
        List<string> imports = ["System", "System.IO", "System.Linq", "System.Collections.Generic",
                                "System.Numerics", "ManimSharp.Core"];
        imports.AddRange(assemblies.SelectMany(a => a.GetExportedTypes())
                                   .Select(t => t.Namespace).OfType<string>().Distinct());
        var options = ScriptOptions.Default
            .AddReferences([typeof(Scene).Assembly, typeof(Vector3).Assembly, .. assemblies])
            .AddImports(imports);

        // Declare each passed object as a variable of its own type.
        var preamble = "using Range = ManimSharp.Core.Range;\n" + string.Concat(passed.Where(v => v.Value is not null)
            .Select(v => $"var {v.Key} = ({TypeName(v.Value!.GetType())})Passed[\"{v.Key}\"];\n"));

        Console.WriteLine("Starting C#...");
        var state = CSharpScript.RunAsync(preamble, options, new LiveGlobals(scene, passed), typeof(LiveGlobals))
                                .GetAwaiter().GetResult();
        var saved = new Dictionary<string, (SceneSnapshot Scene, ScriptState<object> Script)>();
        (string Path, DateTime Stamp)? watched = null;

        (SceneSnapshot, ScriptState<object>) Snapshot() =>
            (SceneSnapshot.Take(scene, state.Variables.Select(v => v.Value).OfType<Mobject>()), state);

        void Execute(string code)
        {
            try
            {
                state = state.ContinueWithAsync(code, options).GetAwaiter().GetResult();
                if (state.ReturnValue is { } value and not Mobject) Console.WriteLine(value);
            }
            catch (CompilationErrorException e)
            {
                Console.WriteLine(string.Join(Environment.NewLine, e.Diagnostics));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                Console.WriteLine($"{e.GetType().Name}: {e.Message}");
            }
        }

        void Restore(string key)
        {
            var (snapshot, script) = saved[key];
            snapshot.Restore(scene);
            state = script;
        }

        void RunFile(string path)
        {
            if (!File.Exists(path)) { Console.WriteLine($"No such file: {path}"); return; }
            var key = "file:" + Path.GetFullPath(path);
            if (saved.ContainsKey(key)) Restore(key);
            else saved[key] = Snapshot();
            try { Execute(File.ReadAllText(path)); }
            catch (IOException) { Console.WriteLine("The file was busy; save it again."); }
        }

        void Command(string line)
        {
            var parts = line.Split(' ', 2, StringSplitOptions.TrimEntries);
            var argument = parts.Length > 1 ? parts[1].Trim('"') : "";
            switch (parts[0])
            {
                case ":run" when argument != "":
                    RunFile(argument);
                    break;
                case ":watch" when File.Exists(argument):
                    watched = (argument, File.GetLastWriteTimeUtc(argument));
                    RunFile(argument);
                    break;
                case ":unwatch":
                    watched = null;
                    break;
                case ":save" when argument != "":
                    saved[argument] = Snapshot();
                    break;
                case ":restore" when saved.ContainsKey(argument):
                    Restore(argument);
                    break;
                case ":list":
                    foreach (var m in scene.Mobjects)
                        Console.WriteLine($"  {m.GetType().Name} at ({m.Center.X:0.##}, {m.Center.Y:0.##})");
                    break;
                default:
                    Console.WriteLine(Help);
                    break;
            }
        }

        Console.WriteLine("Ready. Type C#, :help, or 'exit'.");
        Console.Write("> ");
        var code = "";
        while (true)
        {
            if (!lines.TryDequeue(out var line))
            {
                if (watched is { } w && File.Exists(w.Path) && File.GetLastWriteTimeUtc(w.Path) is var now && now != w.Stamp)
                {
                    watched = (w.Path, now);
                    Thread.Sleep(100); // let the editor finish writing
                    RunFile(w.Path);
                    Console.Write("> ");
                }
                scene.Tick();
                continue;
            }
            if (line is null || (code == "" && line.Trim() == "exit")) break;

            if (code == "" && line.StartsWith(':'))
            {
                Command(line.Trim());
                Console.Write("> ");
                continue;
            }

            code += line + "\n";
            var tree = CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(kind: SourceCodeKind.Script));
            if (!SyntaxFactory.IsCompleteSubmission(tree))
            {
                Console.Write(". "); // waiting for the rest
                continue;
            }
            Execute(code);
            code = "";
            Console.Write("> ");
        }
        Console.WriteLine("Session ended.");
    }

    // The nearest type that a script is able to name.
    private static string TypeName(Type type)
    {
        while (!(type.IsVisible && !type.IsGenericType && !type.IsArray) && type.BaseType is { } parent) type = parent;
        return "global::" + type.FullName!.Replace('+', '.');
    }
}
