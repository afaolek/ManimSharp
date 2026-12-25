using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace ManimSharp.Core;

/// <summary>A surface made of any triangles, such as one piece of an imported model.</summary>
public class MeshSurface : Surface
{
    private readonly (int A, int B, int C)[] _triangles;
    private readonly Vector2[] _uvs;

    public string Name { get; init; } = "";
    public byte[] Digest { get; }

    /// <summary>The fraction of the triangles being drawn, used by Create.</summary>
    public (float From, float To) Shown { get; private set; } = (0, 1);

    public MeshSurface(IEnumerable<Vector3> points, IEnumerable<(int, int, int)> triangles,
                       IEnumerable<Vector2>? uvs = null)
    {
        Points.AddRange(points);
        _triangles = [.. triangles];
        _uvs = uvs?.ToArray() ?? new Vector2[Points.Count];
        if (_uvs.Length != Points.Count) throw new ArgumentException("Expected one uv for each point.", nameof(uvs));
        Digest = SHA256.HashData([.. MemoryMarshal.AsBytes(_triangles.SelectMany(t => new[] { t.A, t.B, t.C })
            .ToArray().AsSpan()), .. MemoryMarshal.AsBytes(_uvs.AsSpan())]);
    }

    public int TriangleCount => _triangles.Length;

    public override IEnumerable<(int A, int B, int C)> Triangles()
    {
        var from = (int)MathF.Round(Shown.From * _triangles.Length);
        var to = (int)MathF.Round(Shown.To * _triangles.Length);
        return _triangles.Skip(from).Take(to - from);
    }

    public override Vector2 Uv(int index) => _uvs[index];

    public override IReadOnlyList<Vector3> Normals()
    {
        var sums = new Vector3[Points.Count];
        foreach (var (a, b, c) in _triangles)
        {
            var face = Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]); // longer for bigger triangles
            sums[a] += face;
            sums[b] += face;
            sums[c] += face;
        }
        return [.. sums.Select(n => n.LengthSquared() > 1e-20f ? Vector3.Normalize(n) : Vector3.UnitZ)];
    }

    public override void BecomePartial(VMobject source, float from, float to) =>
        Shown = (Math.Clamp(from, 0, 1), Math.Clamp(to, 0, 1));
}

/// <summary>A 3D model from a .obj or .stl file: one MeshSurface for each material.</summary>
public class Model : VGroup
{
    private sealed class Piece
    {
        public readonly List<Vector3> Points = [];
        public readonly List<Vector2> Uvs = [];
        public readonly List<(int, int, int)> Triangles = [];
        private readonly Dictionary<(Vector3, Vector2), List<(int Index, Vector3 Normal)>> _found = [];

        public void Add((Vector3 At, Vector2 Uv) a, (Vector3 At, Vector2 Uv) b, (Vector3 At, Vector2 Uv) c)
        {
            var normal = Vector3.Cross(b.At - a.At, c.At - a.At);
            if (normal.LengthSquared() < 1e-20f) return;
            normal = Vector3.Normalize(normal);
            Triangles.Add((Vertex(a, normal), Vertex(b, normal), Vertex(c, normal)));
        }

        // Faces share a point, and so shade smoothly, only if they meet at less than 40 degrees.
        private int Vertex((Vector3 At, Vector2 Uv) corner, Vector3 normal)
        {
            if (!_found.TryGetValue(corner, out var list)) _found[corner] = list = [];
            foreach (var (index, other) in list)
                if (Vector3.Dot(normal, other) > 0.766f) return index;
            Points.Add(corner.At);
            Uvs.Add(corner.Uv);
            list.Add((Points.Count - 1, normal));
            return Points.Count - 1;
        }
    }

    private sealed record Look(Rgba Color, string? Picture);

    public MeshSurface? Part(string name) => Submobjects.OfType<MeshSurface>().FirstOrDefault(p => p.Name == name);

    /// <param name="size">The largest of width, height and depth, after scaling. The model is centred.</param>
    /// <param name="image">Loads texture pictures, for example p => Images.Load(p).</param>
    public static Model Load(string path, float size = 4, Func<string, ImageMobject>? image = null)
    {
        var looks = new Dictionary<string, Look>();
        var pieces = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".obj" => ReadObj(path, looks),
            ".stl" => ReadStl(path),
            var other => throw new NotSupportedException($"Cannot import '{other}' files; use .obj or .stl."),
        };

        var all = pieces.Values.SelectMany(p => p.Points).ToList();
        if (all.Count == 0) throw new InvalidDataException($"No triangles found in '{path}'.");
        var (min, max) = (all.Aggregate(Vector3.Min), all.Aggregate(Vector3.Max));
        var extent = max - min;
        var scale = size / MathF.Max(extent.X, MathF.Max(extent.Y, extent.Z));
        var centre = (min + max) / 2;

        var model = new Model();
        foreach (var (name, piece) in pieces)
        {
            if (piece.Triangles.Count == 0) continue;
            var mesh = new MeshSurface(piece.Points.Select(p => (p - centre) * scale), piece.Triangles, piece.Uvs)
            { Name = name };
            var look = looks.GetValueOrDefault(name) ?? new(Rgba.FromHex(0xBBBBBB), null);
            mesh.FillColor = look.Color;
            mesh.FillOpacity = look.Color.A;
            if (look.Picture is { } picture && image is not null && File.Exists(picture)) mesh.Texture = image(picture);
            model.Add(mesh);
        }
        return model;
    }

    private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    private static IEnumerable<string[]> Lines(string path) => File.ReadLines(path)
        .Select(l => l.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        .Where(w => w.Length > 1 && !w[0].StartsWith('#'));

    private static Dictionary<string, Piece> ReadObj(string path, Dictionary<string, Look> looks)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        List<Vector3> positions = [];
        List<Vector2> uvs = [];
        var pieces = new Dictionary<string, Piece>();
        var current = "";

        foreach (var w in Lines(path))
            switch (w[0])
            {
                case "v":
                    positions.Add(new(Number(w[1]), Number(w[2]), Number(w[3])));
                    break;
                case "vt": // pictures are stored top row first, so turn v over
                    uvs.Add(new(Number(w[1]), w.Length > 2 ? 1 - Number(w[2]) : 0));
                    break;
                case "mtllib":
                    ReadMtl(Path.Combine(folder, string.Join(' ', w[1..])), looks);
                    break;
                case "usemtl":
                    current = w[1];
                    break;
                case "f":
                    var corners = w[1..].Select(text =>
                    {
                        var parts = text.Split('/');
                        // Indices start at 1; negative ones count back from the end.
                        int At(string s, int count) => int.Parse(s) is var i && i > 0 ? i - 1 : count + i;
                        var uv = parts.Length > 1 && parts[1] != "" ? uvs[At(parts[1], uvs.Count)] : default;
                        return (positions[At(parts[0], positions.Count)], uv);
                    }).ToList();
                    if (!pieces.TryGetValue(current, out var piece)) pieces[current] = piece = new();
                    for (var i = 1; i + 1 < corners.Count; i++) piece.Add(corners[0], corners[i], corners[i + 1]);
                    break;
            }
        return pieces;
    }

    private static void ReadMtl(string path, Dictionary<string, Look> looks)
    {
        if (!File.Exists(path)) return;
        var name = "";
        foreach (var w in Lines(path))
        {
            if (w[0] == "newmtl") { looks[name = w[1]] = new(Rgba.White, null); continue; }
            if (!looks.TryGetValue(name, out var look)) continue;
            if (w[0] == "Kd")
                looks[name] = look with { Color = new(Number(w[1]), Number(w[2]), Number(w[3]), look.Color.A) };
            else if (w[0] is "d" or "Tr")
                looks[name] = look with { Color = look.Color with { A = w[0] == "d" ? Number(w[1]) : 1 - Number(w[1]) } };
            else if (w[0] == "map_Kd")
                looks[name] = look with { Picture = Path.Combine(Path.GetDirectoryName(path)!, w[^1]) };
        }
    }

    private static Dictionary<string, Piece> ReadStl(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var piece = new Piece();
        var count = bytes.Length >= 84 ? BitConverter.ToUInt32(bytes, 80) : 0;

        if (bytes.Length == 84 + 50L * count) // binary
        {
            Vector3 At(int o) => new(BitConverter.ToSingle(bytes, o), BitConverter.ToSingle(bytes, o + 4),
                                     BitConverter.ToSingle(bytes, o + 8));
            for (var i = 0; i < count; i++)
            {
                var o = 84 + 50 * i + 12; // skip the stored normal
                piece.Add((At(o), default), (At(o + 12), default), (At(o + 24), default));
            }
        }
        else
        {
            var corners = Lines(path).Where(w => w[0] == "vertex")
                .Select(w => (new Vector3(Number(w[1]), Number(w[2]), Number(w[3])), default(Vector2))).ToList();
            for (var i = 0; i + 2 < corners.Count; i += 3) piece.Add(corners[i], corners[i + 1], corners[i + 2]);
        }
        return new() { [""] = piece };
    }
}
