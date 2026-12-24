using System.Text.RegularExpressions;
using System.Xml.Linq;
using ManimSharp.Core;

namespace ManimSharp.Text;

public readonly record struct TextRun(string Text, bool Bold = false, bool Italic = false, Rgba? Color = null);

/// <summary>Reads the small markup language of MarkupText and colours source code.</summary>
public static class Markup
{
    /// <summary>Supports &lt;b&gt;, &lt;i&gt; and &lt;span color="#RRGGBB"&gt;.</summary>
    public static List<TextRun> Parse(string markup)
    {
        var runs = new List<TextRun>();
        void Walk(XElement element, TextRun style)
        {
            foreach (var node in element.Nodes())
                if (node is XText text) runs.Add(style with { Text = text.Value });
                else if (node is XElement child)
                    Walk(child, child.Name.LocalName switch
                    {
                        "b" => style with { Bold = true },
                        "i" => style with { Italic = true },
                        "span" => style with
                        {
                            Color = child.Attribute("color") is { } c
                                ? Rgba.FromHex(Convert.ToInt32(c.Value.TrimStart('#'), 16))
                                : style.Color
                        },
                        var other => throw new ArgumentException($"Unknown tag <{other}>.")
                    });
        }
        Walk(XElement.Parse($"<m>{markup}</m>", LoadOptions.PreserveWhitespace), new TextRun(""));
        return runs;
    }

    private static readonly Regex Code = new(
        @"(?<comment>//[^\n]*|\#[^\n]*)|(?<string>""(\\.|[^""\\\n])*""|'(\\.|[^'\\\n])*')|(?<number>\b\d+(\.\d+)?\b)|" +
        @"(?<keyword>\b(and|bool|break|case|class|const|continue|def|double|elif|else|False|float|for|foreach|from|if|import|in|int|" +
        @"lambda|namespace|new|None|not|null|or|private|public|return|static|string|switch|True|using|var|void|while|yield)\b)");

    /// <summary>Splits C# or Python into coloured runs.</summary>
    public static List<TextRun> Highlight(string code)
    {
        var runs = new List<TextRun>();
        var at = 0;
        foreach (Match m in Code.Matches(code))
        {
            if (m.Index > at) runs.Add(new(code[at..m.Index]));
            var color = m.Groups["comment"].Success ? Rgba.FromHex(0x888888)
                      : m.Groups["string"].Success ? Rgba.Green
                      : m.Groups["number"].Success ? Rgba.Yellow : Rgba.Blue;
            runs.Add(new(m.Value, Color: color));
            at = m.Index + m.Length;
        }
        if (at < code.Length) runs.Add(new(code[at..]));
        return runs;
    }
}
