using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ManimSharp.Core;

namespace ManimSharp.Text;

/// <summary>Reads the subset of SVG that dvisvgm writes: paths, uses, rects and groups.</summary>
public static partial class SvgImporter
{
    [GeneratedRegex(@"[A-DF-Za-df-z]|[-+]?(?:\d*\.\d+|\d+\.?)(?:[eE][-+]?\d+)?")]
    private static partial Regex Tokens();

    [GeneratedRegex(@"(matrix|translate|scale)\s*\(([^)]*)\)")]
    private static partial Regex Transforms();

    /// <summary>One VMobject per drawn element, in document order, with y pointing up.</summary>
    public static List<VMobject> Import(string svg)
    {
        var root = XDocument.Parse(svg).Root!;
        var definitions = root.Descendants()
            .Where(e => e.Attribute("id") is not null)
            .ToDictionary(e => e.Attribute("id")!.Value);
        var result = new List<VMobject>();
        Visit(root, Matrix3x2.Identity);
        return result;

        void Visit(XElement e, Matrix3x2 parent)
        {
            var matrix = ParseTransform((string?)e.Attribute("transform")) * parent;
            switch (e.Name.LocalName)
            {
                case "defs":
                    return;
                case "path":
                    Emit(ParsePath((string)e.Attribute("d")!), matrix);
                    break;
                case "rect": // fraction bars and root signs
                    float x = Number(e, "x"), y = Number(e, "y");
                    float w = Number(e, "width"), h = Number(e, "height");
                    var rect = new VMobject();
                    rect.SetAsCorners(new(x, y, 0), new(x + w, y, 0), new(x + w, y + h, 0),
                                      new(x, y + h, 0), new(x, y, 0));
                    Emit(rect, matrix);
                    break;
                case "use":
                    var id = e.Attributes().First(a => a.Name.LocalName == "href").Value.TrimStart('#');
                    Visit(definitions[id],
                          Matrix3x2.CreateTranslation(Number(e, "x"), Number(e, "y")) * matrix);
                    break;
                default:
                    foreach (var child in e.Elements()) Visit(child, matrix);
                    break;
            }
        }

        void Emit(VMobject shape, Matrix3x2 matrix)
        {
            shape.ApplyFunction(p =>
            {
                var q = Vector2.Transform(new Vector2(p.X, p.Y), matrix);
                return new Vector3(q.X, -q.Y, 0);
            });
            shape.StrokeWidth = 0;
            shape.FillOpacity = 1;
            result.Add(shape);
        }
    }

    private static float Parse(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    private static float Number(XElement e, string name) =>
        e.Attribute(name) is { } a ? Parse(a.Value) : 0;

    private static Matrix3x2 ParseTransform(string? text)
    {
        var total = Matrix3x2.Identity;
        foreach (Match m in Transforms().Matches(text ?? ""))
        {
            var v = m.Groups[2].Value.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries)
                     .Select(Parse).ToArray();
            var next = m.Groups[1].Value switch
            {
                "matrix" => new Matrix3x2(v[0], v[1], v[2], v[3], v[4], v[5]),
                "translate" => Matrix3x2.CreateTranslation(v[0], v.Length > 1 ? v[1] : 0),
                _ => Matrix3x2.CreateScale(v[0], v.Length > 1 ? v[1] : v[0])
            };
            total = next * total; // the rightmost transform applies first
        }
        return total;
    }

    public static VMobject ParsePath(string data)
    {
        var tokens = Tokens().Matches(data).Select(m => m.Value).ToArray();
        var path = new VMobject();
        Vector3 current = default, start = default, control = default;
        var command = ' ';
        var previous = ' ';
        var i = 0;

        float Next() => Parse(tokens[i++]);
        Vector3 Point(bool relative)
        {
            var p = new Vector3(Next(), Next(), 0);
            return relative ? current + p : p;
        }

        while (i < tokens.Length)
        {
            if (char.IsLetter(tokens[i][0])) command = tokens[i++][0];
            var rel = char.IsLower(command);
            var kind = char.ToUpperInvariant(command);

            switch (kind)
            {
                case 'M':
                    current = start = Point(rel);
                    path.StartNewPath(current);
                    command = rel ? 'l' : 'L'; // extra pairs are lines
                    break;
                case 'L':
                    path.AddLineTo(current = Point(rel));
                    break;
                case 'H':
                    var x = Next();
                    path.AddLineTo(current = current with { X = rel ? current.X + x : x });
                    break;
                case 'V':
                    var y = Next();
                    path.AddLineTo(current = current with { Y = rel ? current.Y + y : y });
                    break;
                case 'C' or 'S':
                    var c1 = kind == 'C' ? Point(rel)
                           : previous is 'C' or 'S' ? 2 * current - control : current;
                    control = Point(rel);
                    var end = Point(rel);
                    path.AddCubicTo(c1, control, end);
                    current = end;
                    break;
                case 'Q' or 'T':
                    control = kind == 'Q' ? Point(rel)
                            : previous is 'Q' or 'T' ? 2 * current - control : current;
                    var to = Point(rel);
                    path.AddQuadTo(control, to);
                    current = to;
                    break;
                case 'Z':
                    path.ClosePath();
                    current = start;
                    break;
                default:
                    throw new NotSupportedException($"SVG path command '{command}'.");
            }
            previous = kind;
        }
        return path;
    }
}
