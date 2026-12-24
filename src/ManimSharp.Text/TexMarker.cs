using System.Text.RegularExpressions;
using ManimSharp.Core;

namespace ManimSharp.Text;

/// <summary>Finds a substring in LaTeX and surrounds each occurrence with colour commands.</summary>
internal static class TexMarker
{
    private const string Reset = @"\color[RGB]{0,0,0}";
    private static readonly string[] TakesArgument =
        ["^", "_", @"\sqrt", @"\frac", @"\vec", @"\hat", @"\bar", @"\overline", @"\text", @"\mathbf", @"\mathbb"];

    private static List<Match> Tokens(string s) =>
        [.. Regex.Matches(s, @"\\[a-zA-Z]+|\\.|\S").Cast<Match>()];

    public static (string Marked, int Count) Mark(string source, string substring)
    {
        var all = Tokens(source);
        var wanted = Tokens(substring).Select(t => t.Value).ToArray();
        var result = new System.Text.StringBuilder();
        var (copied, count) = (0, 0);

        for (var i = 0; wanted.Length > 0 && i + wanted.Length <= all.Count && count < 250;)
        {
            // Whole tokens only, so "a" is not found inside \frac.
            if (!wanted.Select((w, k) => all[i + k].Value == w).All(same => same)) { i++; continue; }

            var start = all[i].Index;
            var last = all[i + wanted.Length - 1];
            var end = last.Index + last.Length;
            var braces = i > 0 && TakesArgument.Contains(all[i - 1].Value);
            var inner = $@"\color[RGB]{{{++count},0,255}}{source[start..end]}{Reset}";

            result.Append(source, copied, start - copied).Append(braces ? $"{{{inner}}}" : $" {inner} ");
            copied = end;
            i += wanted.Length;
        }
        result.Append(source[copied..]);
        return (result.ToString(), count);
    }

    /// <summary>Which occurrence a colour stands for, or -1.</summary>
    public static int Index(Rgba c) =>
        c.B > 0.99f && c.G < 0.01f && c.R < 0.99f ? (int)MathF.Round(c.R * 255) - 1 : -1;
}
