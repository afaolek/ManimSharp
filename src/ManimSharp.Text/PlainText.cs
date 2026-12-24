using System.Numerics;
using ManimSharp.Core;
using SkiaSharp;
using SkiaSharp.HarfBuzz;
using Buffer = HarfBuzzSharp.Buffer;

namespace ManimSharp.Text;

/// <summary>Ordinary text (ManimGL's Text), one submobject per glyph.</summary>
public class PlainText : VMobject
{
    private const float Em = 100;          // size at which outlines are read
    private const float UnitsPerEm = 0.6f; // matches Tex at size 1
    private int[] _characters = [];        // which character each glyph came from

    /// <summary>The characters shown, without any markup.</summary>
    public string Content { get; private set; } = "";

    public PlainText(string text, float size = 1, string font = "Segoe UI", bool bold = false, bool italic = false)
        : this([new TextRun(text.ReplaceLineEndings("\n"), bold, italic)], size, font) { }

    protected PlainText(IReadOnlyList<TextRun> runs, float size, string font)
    {
        var characters = new List<int>();
        var position = 0;
        float x = 0, y = 0;

        foreach (var run in runs)
        {
            var style = run.Bold ? (run.Italic ? SKFontStyle.BoldItalic : SKFontStyle.Bold)
                                 : (run.Italic ? SKFontStyle.Italic : SKFontStyle.Normal);
            using var typeface = SKTypeface.FromFamilyName(font, style);
            using var skFont = new SKFont(typeface, Em);
            using var shaper = new SKShaper(typeface);

            var lines = run.Text.Split('\n');
            for (var row = 0; row < lines.Length; row++)
            {
                if (row > 0) { x = 0; y += 1.3f * Em; position++; }
                if (lines[row].Length == 0) continue;

                using var buffer = new Buffer();
                buffer.AddUtf16(lines[row]); // clusters are then character numbers
                buffer.GuessSegmentProperties();
                var shaped = shaper.Shape(buffer, skFont);

                for (var i = 0; i < shaped.Codepoints.Length; i++)
                {
                    using var outline = skFont.GetGlyphPath((ushort)shaped.Codepoints[i]);
                    if (outline is null || outline.IsEmpty) continue; // spaces

                    var glyph = SvgImporter.ParsePath(outline.ToSvgPathData());
                    var (left, down) = (x + shaped.Points[i].X, y + shaped.Points[i].Y);
                    glyph.ApplyFunction(p => new Vector3(p.X + left, -(p.Y + down), 0));
                    glyph.StrokeWidth = 0;
                    glyph.FillOpacity = 1;
                    if (run.Color is { } color) glyph.SetColor(color);
                    Add(glyph);
                    characters.Add(position + (int)shaped.Clusters[i]);
                }
                x += skFont.MeasureText(lines[row]);
                position += lines[row].Length;
            }
        }

        Content = string.Concat(runs.Select(r => r.Text));
        _characters = [.. characters];
        var centre = Center;
        ApplyFunction(p => (p - centre) * (UnitsPerEm * size / Em));
    }

    /// <summary>The glyphs of each place where the substring occurs.</summary>
    public IReadOnlyList<SubsetGroup> Parts(string substring)
    {
        var result = new List<SubsetGroup>();
        for (var at = Content.IndexOf(substring, StringComparison.Ordinal);
             at >= 0 && substring.Length > 0;
             at = Content.IndexOf(substring, at + substring.Length, StringComparison.Ordinal))
        {
            var glyphs = Enumerable.Range(0, _characters.Length)
                .Where(i => _characters[i] >= at && _characters[i] < at + substring.Length)
                .Select(i => (VMobject)Submobjects[i]).ToArray();
            if (glyphs.Length > 0) result.Add(new SubsetGroup(glyphs));
        }
        return result;
    }

    public SubsetGroup Part(string substring, int occurrence = 0)
    {
        var parts = Parts(substring);
        return occurrence < parts.Count
            ? parts[occurrence]
            : throw new ArgumentException($"'{substring}' occurs {parts.Count} time(s).");
    }

    public PlainText SetColorByText(string substring, Rgba color)
    {
        foreach (var part in Parts(substring)) part.SetColor(color);
        return this;
    }
}

/// <summary>Text with &lt;b&gt;, &lt;i&gt; and &lt;span color="#RRGGBB"&gt; tags.</summary>
public class MarkupText(string markup, float size = 1, string font = "Segoe UI")
    : PlainText(Markup.Parse(markup.ReplaceLineEndings("\n")), size, font);

/// <summary>Source code in a fixed-width font, with simple colouring.</summary>
public class Code(string code, float size = 0.7f, string font = "Consolas")
    : PlainText(Markup.Highlight(code.ReplaceLineEndings("\n")), size, font);
