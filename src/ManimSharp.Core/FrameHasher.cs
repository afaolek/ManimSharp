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

        if (m is VMobject v)
            foreach (var n in (float[])[v.StrokeColor.R, v.StrokeColor.G, v.StrokeColor.B, v.StrokeColor.A,
                                        v.FillColor.R, v.FillColor.G, v.FillColor.B, v.FillColor.A,
                                        v.StrokeWidth, v.FillOpacity])
                Number(n);
        if (m is CameraFrame c) { Number(c.Theta); Number(c.Phi); Number(c.Gamma); }

        if (m is ImageMobject image) _hash.AppendData(image.Digest);

        Number(m.Submobjects.Count);
        foreach (var child in m.Submobjects) Add(child);
    }
}
