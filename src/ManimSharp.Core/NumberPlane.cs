using System.Numerics;

namespace ManimSharp.Core;

/// <summary>A coordinate grid, one scene unit per step, ready to be transformed.</summary>
public class NumberPlane : VGroup
{
    public NumberPlane(int halfWidth = 7, int halfHeight = 4)
    {
        // Many short pieces per line, so that non-linear maps can bend them.
        VMobject GridLine(Vector3 from, Vector3 to, bool axis)
        {
            var pieces = (int)Vector3.Distance(from, to) * 8;
            var line = new VMobject
            {
                StrokeColor = axis ? Rgba.White : Rgba.FromHex(0x29ABCA),
                StrokeWidth = axis ? 3 : 1
            };
            line.SetAsCorners([.. Enumerable.Range(0, pieces + 1)
                .Select(i => Vector3.Lerp(from, to, (float)i / pieces))]);
            return line;
        }

        for (var x = -halfWidth; x <= halfWidth; x++)
            Add(GridLine(new(x, -halfHeight, 0), new(x, halfHeight, 0), x == 0));
        for (var y = -halfHeight; y <= halfHeight; y++)
            Add(GridLine(new(-halfWidth, y, 0), new(halfWidth, y, 0), y == 0));
    }
}

/// <summary>Moves every point of the target to f(point).</summary>
public class ApplyPointwise(VMobject target, Func<Vector3, Vector3> f) : Animation(target)
{
    private (VMobject Part, Vector3[] From, Vector3[] To)[] _parts = [];

    public override void Begin() =>
        _parts = [.. Parts(Target).Select(p =>
            (p, p.Points.ToArray(), p.Points.Select(f).ToArray()))];

    public override void Interpolate(float alpha)
    {
        foreach (var (part, from, to) in _parts)
            for (var i = 0; i < from.Length; i++)
                part.Points[i] = Vector3.Lerp(from[i], to[i], alpha);
    }
}

/// <summary>The linear map (x, y) to (ax + by, cx + dy).</summary>
public class ApplyMatrix(VMobject target, float a, float b, float c, float d)
    : ApplyPointwise(target, p => new(a * p.X + b * p.Y, c * p.X + d * p.Y, p.Z));
