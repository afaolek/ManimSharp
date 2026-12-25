using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace ManimSharp.Core;

/// <summary>
/// Fingerprints each Play and Wait from everything that affects its picture,
/// so that unchanged parts of a video need not be rendered again.
/// </summary>
public sealed class FrameHasher(string settings) : IFrameSink
{
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private readonly Dictionary<int, string> _segments = [];
    private CameraFrame _camera = new();
    private int _index = -1, _frames;

    public void UseCamera(CameraFrame camera) => _camera = camera;

    public void BeginSegment(int index)
    {
        Close();
        _index = index;
        Text(settings);
    }

    public void Emit(IReadOnlyList<Mobject> mobjects)
    {
        _frames++;
        Number(mobjects.Count);
        Add(_camera);
        foreach (var m in mobjects) Add(m);
    }

    /// <summary>Segment number to fingerprint, for segments that produced frames.</summary>
    public IReadOnlyDictionary<int, string> Finish()
    {
        Close();
        return _segments;
    }

    private void Close()
    {
        var digest = _hash.GetHashAndReset();
        if (_frames > 0) _segments[_index] = Convert.ToHexString(digest)[..24];
        _frames = 0;
    }

    private void Text(string s) => _hash.AppendData(System.Text.Encoding.UTF8.GetBytes(s));
    private void Number(float value) => _hash.AppendData(BitConverter.GetBytes(value));

    private void Add(Mobject m)
    {
        Text(m.GetType().Name);
        Number(m.Points.Count);
        _hash.AppendData(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(m.Points)));
        Number(m.FixedInFrame ? 1 : 0);
        Number(m.FacesCamera ? 1 : 0);

        Number(m.Opacity);
        Number(m.ZIndex);

        if (m is VMobject v)
        {
            foreach (var colors in (IReadOnlyList<Rgba>[])[v.StrokeColors, v.FillColors])
            {
                Number(colors.Count);
                foreach (var c2 in colors) { Number(c2.R); Number(c2.G); Number(c2.B); Number(c2.A); }
            }
            Number(v.StrokeWidths.Count);
            foreach (var w in v.StrokeWidths) Number(w);
            Number(v.FillOpacity);
            Number(v.GradientDirection.X);
            Number(v.GradientDirection.Y);
            Number(v.StrokeBehind ? 1 : 0);
        }
        if (m is CameraFrame c) { Number(c.Theta); Number(c.Phi); Number(c.Gamma); }

        if (m is DotCloud dots) { Number(dots.Radius); Number(dots.Glow); Number(dots.From); Number(dots.To); }
        if (m is Surface s)
        {
            var mat = s.Material;
            Number(mat.Ambient); Number(mat.Diffuse); Number(mat.Shine); Number(mat.Sharpness);
            if (s.Texture is not null) _hash.AppendData(s.Texture.Digest);
            foreach (var c3 in s.VertexColors ?? []) { Number(c3.R); Number(c3.G); Number(c3.B); Number(c3.A); }
        }
        if (m is CameraFrame lamp) { Number(lamp.LightDirection.X); Number(lamp.LightDirection.Y); Number(lamp.LightDirection.Z); }

        if (m is ShaderMobject shader)
        {
            Text(shader.Source);
            foreach (var (name, values) in shader.Uniforms.OrderBy(u => u.Key, StringComparer.Ordinal))
            {
                Text(name);
                foreach (var value in values) Number(value);
            }
        }

        if (m is MeshSurface mesh)
        {
            _hash.AppendData(mesh.Digest);
            Number(mesh.Shown.From); Number(mesh.Shown.To);
        }

        if (m is ImageMobject image) _hash.AppendData(image.Digest);

        Number(m.Submobjects.Count);
        foreach (var child in m.Submobjects) Add(child);
    }
}
