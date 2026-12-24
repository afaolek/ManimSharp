using System.Collections.Concurrent;
using System.Numerics;
using System.Reflection;
using ManimSharp.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;

namespace ManimSharp.Interactive;

/// <summary>
/// A live C# session against a running scene, like ManimGL's self.embed().
/// The scene's members (Play, Add, Wait, Frame) can be called directly.
/// </summary>
public sealed class InteractiveScene(IEnumerable<Assembly> extraAssemblies, TextReader? input = null) : Scene
{
    private const string Preamble = "using Range = ManimSharp.Core.Range;";

    public void Clear() => Remove([.. Mobjects]);

    public override void Construct()
    {
        var reader = input ?? Console.In;
        var lines = new ConcurrentQueue<string?>();

        // Read on another thread so that the window keeps drawing while you type.
        new Thread(() =>
        {
            string? line;
            do lines.Enqueue(line = reader.ReadLine());
            while (line is not null);
        }) { IsBackground = true }.Start();

        List<string> imports = ["System", "System.Linq", "System.Collections.Generic",
                                "System.Numerics", "ManimSharp.Core"];
        var assemblies = extraAssemblies.ToArray();
        imports.AddRange(assemblies.SelectMany(a => a.GetExportedTypes())
                                   .Select(t => t.Namespace!).Distinct());

        var options = ScriptOptions.Default
            .AddReferences([typeof(Scene).Assembly, typeof(Vector3).Assembly, .. assemblies])
            .AddImports(imports);

        Console.WriteLine("Starting C#...");
        var state = CSharpScript.RunAsync(Preamble, options, this, typeof(InteractiveScene))
                                .GetAwaiter().GetResult();
        Console.WriteLine("Ready. Type C#, or 'exit' to stop.");
        Console.Write("> ");

        var code = "";
        while (true)
        {
            if (!lines.TryDequeue(out var line))
            {
                Tick();
                continue;
            }
            if (line is null || (code == "" && line.Trim() == "exit")) break;

            code += line + "\n";
            var tree = CSharpSyntaxTree.ParseText(code,
                new CSharpParseOptions(kind: SourceCodeKind.Script));
            if (!SyntaxFactory.IsCompleteSubmission(tree))
            {
                Console.Write(". "); // waiting for the rest
                continue;
            }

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
            code = "";
            Console.Write("> ");
        }
        Console.WriteLine("Session ended. Close the window to quit.");
    }
}
