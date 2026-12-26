using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ManimSharp.Cli;

/// <summary>Compiles a single .cs file of scenes, so that no project is needed.</summary>
public static class ScriptLoader
{
    public static Assembly? Load(string path, params Assembly[] libraries)
    {
        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"No such file: {path}");
            return null;
        }
        var source = File.ReadAllText(path);

        // The usual using lines are supplied, so a file may leave them out.
        var usings = string.Concat(new[]
            {
                "System", "System.IO", "System.Linq", "System.Collections.Generic",
                "System.Numerics", "ManimSharp.Core", "ManimSharp.Text",
            }.Select(n => $"global using {n};\n"));
        if (!source.Contains("using Range")) usings += "global using Range = ManimSharp.Core.Range;\n";

        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Concat(libraries.Select(a => a.Location))
            .DistinctBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(f => MetadataReference.CreateFromFile(f));

        var compilation = CSharpCompilation.Create(
            Path.GetFileNameWithoutExtension(path),
            [CSharpSyntaxTree.ParseText(usings), CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath(path))],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                                         nullableContextOptions: NullableContextOptions.Enable));

        using var bytes = new MemoryStream();
        var result = compilation.Emit(bytes);
        if (result.Success) return Assembly.Load(bytes.ToArray());

        foreach (var error in result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))
            Console.Error.WriteLine(error);
        return null;
    }

    public static int Create(string name)
    {
        name = Path.GetFileNameWithoutExtension(name);
        if (!SyntaxFacts.IsValidIdentifier(name))
        {
            Console.Error.WriteLine("Use letters, digits and underscores only, not starting with a digit.");
            return 1;
        }
        var file = name + ".cs";
        if (File.Exists(file))
        {
            Console.Error.WriteLine($"{file} already exists.");
            return 1;
        }
        File.WriteAllText(file, $$"""
            using System.Numerics;
            using ManimSharp.Core;
            using ManimSharp.Text;
            using Range = ManimSharp.Core.Range;

            public class {{name}} : Scene
            {
                public override void Construct()
                {
                    var circle = new Circle(1.5f);
                    Play(new ShowCreation(circle));
                    Wait();
                }
            }

            """);
        Console.WriteLine($"Created {file}. Run it with: manimsharp {file}");
        return 0;
    }
}
