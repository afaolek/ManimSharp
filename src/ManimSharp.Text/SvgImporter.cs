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
    public static List<VMobject> Import(string svg, bool useStyles = false)
    {
        var root = XDocument.Parse(svg).Root!;
        var definitions = root.Descendants()
            .Where(e => e.Attribute("id") is not null)
            .ToDictionary(e => e.Attribute("id")!.Value);
        var result = new List<VMobject>();
        Visit(root, Matrix3x2.Identity, new Style("#fff", "none", "1"));
        return result;

        void Visit(XElement e, Matrix3x2 parent, Style inherited)
        {
            var style = useStyles ? inherited.With(e) : inherited;
            var matrix = ParseTransform((string?)e.Attribute("transform")) * parent;
            switch (e.Name.LocalName)
            {
                case "defs" or "clipPath" or "mask" or "symbol" or "style" or "title" or "metadata":
                    return;
                case "path":
                    Emit(ParsePath((string)e.Attribute("d")!), matrix, style);
                    break;
                case "rect": // fraction bars and root signs
                    float x = Number(e, "x"), y = Number(e, "y");
                    float w = Number(e, "width"), h = Number(e, "height");
                    var rect = new VMobject();
                    rect.SetAsCorners(new(x, y, 0), new(x + w, y, 0), new(x + w, y + h, 0),
                                      new(x, y + h, 0), new(x, y, 0));
                    Emit(rect, matrix, style);
                    break;
                case "circle" or "ellipse":
                    float cx = Number(e, "cx"), cy = Number(e, "cy");
                    var rx = Number(e, e.Name.LocalName == "circle" ? "r" : "rx");
                    var ry = Number(e, e.Name.LocalName == "circle" ? "r" : "ry");
                    var round = new Circle();
                    round.ApplyFunction(p => new(cx + rx * p.X, cy + ry * p.Y, 0));
                    Emit(round, matrix, style);
                    break;
                case "line":
                    Emit(new Line(new(Number(e, "x1"), Number(e, "y1"), 0),
                                  new(Number(e, "x2"), Number(e, "y2"), 0)), matrix, style);
                    break;
                case "polyline" or "polygon":
                    var numbers = Tokens().Matches((string)e.Attribute("points")!)
                                          .Select(m => Parse(m.Value)).ToArray();
                    var poly = new VMobject();
                    poly.SetAsCorners([.. Enumerable.Range(0, numbers.Length / 2)
                        .Select(k => new Vector3(numbers[2 * k], numbers[2 * k + 1], 0))]);
                    if (e.Name.LocalName == "polygon") poly.ClosePath();
                    Emit(poly, matrix, style);
                    break;
                case "use":
                    var id = e.Attributes().First(a => a.Name.LocalName == "href").Value.TrimStart('#');
                    Visit(definitions[id],
                          Matrix3x2.CreateTranslation(Number(e, "x"), Number(e, "y")) * matrix, style);
                    break;
                default:
                    foreach (var child in e.Elements()) Visit(child, matrix, style);
                    break;
            }
        }

        void Emit(VMobject shape, Matrix3x2 matrix, Style style)
        {
            shape.ApplyFunction(p =>
            {
                var q = Vector2.Transform(new Vector2(p.X, p.Y), matrix);
                return new Vector3(q.X, -q.Y, 0);
            });
            shape.StrokeWidth = 0;
            shape.FillOpacity = 1;
            if (useStyles)
            {
                if (Colour(style.Fill) is { } fill) shape.FillColor = fill;
                else shape.FillOpacity = 0;
                if (Colour(style.Stroke) is { } stroke)
                {
                    shape.StrokeColor = stroke;
                    // In SVG units for now; SvgMobject converts it.
                    shape.StrokeWidth = Parse(style.Width.Replace("px", ""))
                                        * MathF.Sqrt(MathF.Abs(matrix.GetDeterminant()));
                }
            }
            result.Add(shape);
        }
    }

    private sealed record Style(string Fill, string Stroke, string Width)
    {
        public Style With(XElement e)
        {
            var own = ((string?)e.Attribute("style") ?? "").Split(';')
                .Select(part => part.Split(':', 2))
                .Where(pair => pair.Length == 2)
                .ToDictionary(pair => pair[0].Trim(), pair => pair[1].Trim());
            string Get(string name, string fallback) =>
                own.GetValueOrDefault(name) ?? (string?)e.Attribute(name) ?? fallback;
            return new(Get("fill", Fill), Get("stroke", Stroke), Get("stroke-width", Width));
        }
    }

    /// <summary>Null for "none". Unrecognised colours come out white.</summary>
    private static Rgba? Colour(string text)
    {
        if (text == "none") return null;
        if (text.StartsWith('#'))
        {
            var hex = text[1..];
            if (hex.Length == 3) hex = string.Concat(hex.Select(c => $"{c}{c}"));
            return Rgba.FromHex(Convert.ToInt32(hex[..6], 16));
        }
        return Rgba.FromHex(text switch
        {
            "black" => 0x000000, "red" => 0xFF0000, "green" => 0x008000,
            "blue" => 0x0000FF, "yellow" => 0xFFFF00, _ => 0xFFFFFF
        });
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
        bool Flag() // flags may be written with no space after them
        {
            var t = tokens[i];
            if (t.Length > 1) tokens[i] = t[1..];
            else i++;
            return t[0] == '1';
        }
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
                case 'A':
                    float radiusX = Next(), radiusY = Next(), angle = Next();
                    bool large = Flag(), sweep = Flag();
                    var target = Point(rel);
                    AddArc(path, current, target, radiusX, radiusY, angle, large, sweep);
                    current = target;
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

    // Endpoint to centre conversion, as given in the SVG specification.
    private static void AddArc(VMobject path, Vector3 from, Vector3 to, float rx, float ry,
                               float degrees, bool large, bool sweep)
    {
        rx = MathF.Abs(rx);
        ry = MathF.Abs(ry);
        if (rx == 0 || ry == 0 || from == to) { path.AddLineTo(to); return; }

        var turn = Matrix3x2.CreateRotation(degrees * MathF.PI / 180);
        Matrix3x2.Invert(turn, out var back);
        var half = Vector2.Transform(new Vector2(from.X - to.X, from.Y - to.Y) / 2, back);

        var excess = half.X * half.X / (rx * rx) + half.Y * half.Y / (ry * ry);
        if (excess > 1) (rx, ry) = (rx * MathF.Sqrt(excess), ry * MathF.Sqrt(excess));

        var bottom = rx * rx * half.Y * half.Y + ry * ry * half.X * half.X;
        var factor = MathF.Sqrt(MathF.Max(0, rx * rx * ry * ry - bottom) / bottom);
        if (large == sweep) factor = -factor;
        var local = new Vector2(factor * rx * half.Y / ry, -factor * ry * half.X / rx);
        var centre = Vector2.Transform(local, turn) + new Vector2(from.X + to.X, from.Y + to.Y) / 2;

        float Angle(float x, float y) => MathF.Atan2((y - local.Y) / ry, (x - local.X) / rx);
        var start = Angle(half.X, half.Y);
        var delta = Angle(-half.X, -half.Y) - start;
        if (sweep && delta < 0) delta += MathF.Tau;
        if (!sweep && delta > 0) delta -= MathF.Tau;

        var pieces = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(delta) / (MathF.PI / 4)));
        var step = delta / pieces;
        Vector3 At(float a, float scale)
        {
            var p = Vector2.Transform(new Vector2(rx * MathF.Cos(a), ry * MathF.Sin(a)) * scale, turn);
            return new(p.X + centre.X, p.Y + centre.Y, 0);
        }
        for (var k = 0; k < pieces; k++)
        {
            var a = start + k * step;
            path.AddQuadTo(At(a + step / 2, 1 / MathF.Cos(step / 2)),
                           k == pieces - 1 ? to : At(a + step, 1));
        }
    }
}
