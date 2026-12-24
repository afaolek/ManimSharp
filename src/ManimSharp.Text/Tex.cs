using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using ManimSharp.Core;

namespace ManimSharp.Text;

/// <summary>A LaTeX maths expression, one submobject per glyph or rule.</summary>
public class Tex : VMobject
{
    private const float UnitsPerPoint = 0.06f;

    public Tex(string math)
    {
        foreach (var glyph in SvgImporter.Import(Compile(math))) Add(glyph);
        var centre = Center;
        ApplyFunction(p => (p - centre) * UnitsPerPoint);
    }

    private static string Compile(string math)
    {
        var source = $$"""
            \documentclass{article}
            \usepackage{amsmath,amssymb}
            \pagestyle{empty}
            \begin{document}
            $\displaystyle {{math}}$
            \end{document}
            """;

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)))[..16];
        var folder = Path.Combine(Path.GetTempPath(), "ManimSharp", "tex", hash);
        var svg = Path.Combine(folder, "eq.svg");

        if (!File.Exists(svg))
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "eq.tex"), source);
            Run(folder, "latex", "-interaction=nonstopmode", "-halt-on-error", "eq.tex");
            Run(folder, "dvisvgm", "--no-fonts", "-o", "eq.svg", "eq.dvi");
        }
        return File.ReadAllText(svg);
    }

    private static void Run(string folder, string program, params string[] args)
    {
        var info = new ProcessStartInfo(program, args)
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        using var process = Process.Start(info)!;
        var errors = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{program} failed:\n{output}\n{errors.Result}");
    }
}
