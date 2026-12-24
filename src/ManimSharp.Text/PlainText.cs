using System.Numerics;
using ManimSharp.Core;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace ManimSharp.Text;

/// <summary>Ordinary text (ManimGL's Text), one submobject per glyph.</summary>
public class PlainText : VMobject
{
    private const float Em = 100;          // size at which outlines are read
    private const float UnitsPerEm = 0.6f; // matches Tex at size 1

    public PlainText(string text, float size = 1, string font = "Inter")
    {
        using var typeface = SKTypeface.FromFamilyName(font);
        using var skFont = new SKFont(typeface, Em);
        using var shaper = new SKShaper(typeface);

        var lines = text.ReplaceLineEndings("\n").Split('\n');
        for (var row = 0; row < lines.Length; row++)
        {
            var shaped = shaper.Shape(lines[row], skFont);
            for (var i = 0; i < shaped.Codepoints.Length; i++)
            {
                using var outline = skFont.GetGlyphPath((ushort)shaped.Codepoints[i]);
                if (outline is null || outline.IsEmpty) continue; // spaces

                var glyph = SvgImporter.ParsePath(outline.ToSvgPathData());
                var origin = shaped.Points[i];
                var down = origin.Y + row * 1.3f * Em;
                glyph.ApplyFunction(p => new Vector3(p.X + origin.X, -(p.Y + down), 0));
                glyph.StrokeWidth = 0;
                glyph.FillOpacity = 1;
                Add(glyph);
            }
        }

        var centre = Center;
        ApplyFunction(p => (p - centre) * (UnitsPerEm * size / Em));
    }
}
