using System.Globalization;
using System.Numerics;

namespace ManimSharp.Core;

public static class SvgPathExtensions
{
    /// <summary>The path in SVG "d" notation, seen from the front, with each piece closed.</summary>
    public static string ToSvgPathData(this VMobject shape, float scale = 1)
    {
        var text = new System.Text.StringBuilder();
        string P(Vector3 p) => string.Create(CultureInfo.InvariantCulture, $"{p.X * scale:0.#####} {p.Y * scale:0.#####}");
        foreach (var part in shape.Family().OfType<VMobject>())
            foreach (var path in part.Subpaths())
            {
                if (path.Count < 3) continue;
                text.Append('M').Append(P(path[0]));
                for (var i = 0; i + 2 < path.Count; i += 2)
                    text.Append('Q').Append(P(path[i + 1])).Append(' ').Append(P(path[i + 2]));
                text.Append('Z');
            }
        return text.ToString();
    }
}
