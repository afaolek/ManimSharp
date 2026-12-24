using ManimSharp.Core;

namespace ManimSharp.Text;

/// <summary>A drawing loaded from an SVG file, one submobject per shape.</summary>
public class SvgMobject : VGroup
{
    public SvgMobject(string path, float height = 3)
    {
        foreach (var shape in SvgImporter.Import(File.ReadAllText(path), useStyles: true)) Add(shape);

        var (min, max) = Bounds();
        var centre = (min + max) / 2;
        var scale = height / MathF.Max(max.Y - min.Y, 1e-6f);
        ApplyFunction(p => (p - centre) * scale);
        foreach (var part in Family().OfType<VMobject>().Skip(1))
            part.StrokeWidth *= scale * 100; // scene units to stroke units
    }
}
