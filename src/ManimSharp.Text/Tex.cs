using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using ManimSharp.Core;

namespace ManimSharp.Text;

/// <summary>A LaTeX maths expression, one submobject per glyph or rule.</summary>
public class Tex : VMobject
{
    private const float UnitsPerPoint = 0.06f;
    private readonly bool _textMode;

    /// <summary>The LaTeX this was made from.</summary>
    public string Source { get; }

    public Tex(string math) : this(math, false) { }

    /// <summary>Colours substrings, for example new Tex("a^2", new() { ["a"] = Rgba.Blue }).</summary>
    public Tex(string math, Dictionary<string, Rgba> colors) : this(math, false)
    {
        foreach (var (substring, color) in colors) SetColorByTex(substring, color);
    }

    protected Tex(string source, bool textMode)
    {
        (Source, _textMode) = (source, textMode);
        foreach (var glyph in SvgImporter.Import(Compile(source, textMode))) Add(glyph);
        var centre = Center;
        ApplyFunction(p => (p - centre) * UnitsPerPoint);
    }

    /// <summary>The symbols of each place where the substring occurs.</summary>
    public IReadOnlyList<SubsetGroup> Parts(string substring)
    {
        var (marked, count) = TexMarker.Mark(Source, substring);
        if (count == 0) return [];

        // Compile again with each occurrence in its own colour, and read off which glyph is which.
        var glyphs = SvgImporter.Import(Compile(marked, _textMode), useStyles: true);
        if (glyphs.Count != Submobjects.Count)
            throw new InvalidOperationException($"Could not pick out '{substring}' in '{Source}'.");

        var found = Enumerable.Range(0, count).Select(_ => new List<VMobject>()).ToArray();
        for (var i = 0; i < glyphs.Count; i++)
        {
            var index = TexMarker.Index(glyphs[i].FillColor);
            if (index >= 0 && index < count) found[index].Add((VMobject)Submobjects[i]);
        }
        return [.. found.Where(f => f.Count > 0).Select(f => new SubsetGroup([.. f]))];
    }

    /// <summary>One occurrence of a substring, counting from 0.</summary>
    public SubsetGroup Part(string substring, int occurrence = 0)
    {
        var parts = Parts(substring);
        return occurrence < parts.Count
            ? parts[occurrence]
            : throw new ArgumentException($"'{substring}' occurs {parts.Count} time(s) in '{Source}'.");
    }

    public Tex SetColorByTex(string substring, Rgba color)
    {
        foreach (var part in Parts(substring)) part.SetColor(color);
        return this;
    }

    private static string Compile(string body, bool textMode)
    {
        var line = textMode ? body : $"$\\displaystyle {body}$";
        var source = $$"""
            \documentclass{article}
            \usepackage{amsmath,amssymb,color}
            \pagestyle{empty}
            \begin{document}
            {{line}}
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
