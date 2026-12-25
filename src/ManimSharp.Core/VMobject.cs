using System.Numerics;

namespace ManimSharp.Core;

/// <summary>
/// A path of quadratic Bezier curves, laid out as in ManimGL:
/// anchor, handle, anchor, handle, anchor, ... (2n + 1 points for n curves).
/// A handle sitting on its start anchor, with a different end anchor, marks
/// a jump between subpaths. That segment is never drawn.
/// </summary>
public class VMobject : Mobject
{
    private const float Tolerance = 1e-6f;

    private Rgba[] _stroke = [Rgba.White], _fill = [Rgba.White];
    private float[] _widths = [4];

    /// <summary>A single outline colour. Setting it removes any gradient.</summary>
    public Rgba StrokeColor { get => _stroke[0]; set => _stroke = [value]; }

    /// <summary>Colours spread evenly along the path, from its start to its end.</summary>
    public IReadOnlyList<Rgba> StrokeColors { get => _stroke; set => _stroke = Gradient.Check(value); }

    public float StrokeWidth { get => _widths[0]; set => _widths = [value]; }

    /// <summary>Widths spread evenly along the path, for tapered lines.</summary>
    public IReadOnlyList<float> StrokeWidths { get => _widths; set => _widths = Gradient.Check(value); }

    public Rgba FillColor { get => _fill[0]; set => _fill = [value]; }

    /// <summary>Colours spread across the shape along GradientDirection.</summary>
    public IReadOnlyList<Rgba> FillColors { get => _fill; set => _fill = Gradient.Check(value); }

    public Vector3 GradientDirection { get; set; } = Vector3.UnitX;

    public float FillOpacity { get; set; }

    /// <summary>Draw the outline behind the fill, to make text readable over other things.</summary>
    public bool StrokeBehind { get; set; }

    public int CurveCount => Points.Count / 2;

    public (Vector3 Start, Vector3 Handle, Vector3 End) Curve(int i) =>
        (Points[2 * i], Points[2 * i + 1], Points[2 * i + 2]);

    public bool IsBreak(int i)
    {
        var (a0, h, a1) = Curve(i);
        return Same(a0, h) && !Same(h, a1);
    }

    private static bool Same(Vector3 a, Vector3 b) =>
        Vector3.DistanceSquared(a, b) < Tolerance * Tolerance;

    private Vector3 Last => Points.Count > 0
        ? Points[^1]
        : throw new InvalidOperationException("Call StartNewPath first.");

    // ---------- Path building ----------

    public VMobject StartNewPath(Vector3 point)
    {
        if (Points.Count == 0) Points.Add(point);
        else Points.AddRange([Last, point]);
        return this;
    }

    public VMobject AddQuadTo(Vector3 handle, Vector3 anchor)
    {
        // A handle on the start anchor would read as a break, so use a straight line.
        if (Same(handle, Last)) handle = (Last + anchor) / 2;
        Points.AddRange([handle, anchor]);
        return this;
    }

    public VMobject AddLineTo(Vector3 point) => AddQuadTo((Last + point) / 2, point);

    /// <summary>Approximates a cubic (as found in SVG and fonts) with quadratics.</summary>
    public VMobject AddCubicTo(Vector3 c1, Vector3 c2, Vector3 end, int pieces = 2)
    {
        var p0 = Last;
        for (var k = pieces; k > 0; k--)
        {
            // Split off the first 1/k of what remains (de Casteljau).
            var t = 1f / k;
            var ab = Vector3.Lerp(p0, c1, t);
            var bc = Vector3.Lerp(c1, c2, t);
            var cd = Vector3.Lerp(c2, end, t);
            var abc = Vector3.Lerp(ab, bc, t);
            var bcd = Vector3.Lerp(bc, cd, t);
            var mid = Vector3.Lerp(abc, bcd, t);

            AddQuadTo((3 * (ab + abc) - p0 - mid) / 4, mid);
            (p0, c1, c2) = (mid, bcd, cd);
        }
        return this;
    }

    public VMobject ClosePath()
    {
        if (Points.Count == 0) return this;
        var start = Subpaths()[^1][0];
        if (!Same(Last, start)) AddLineTo(start);
        return this;
    }

    public VMobject SetAsCorners(params ReadOnlySpan<Vector3> corners)
    {
        Points.Clear();
        if (corners.IsEmpty) return this;
        StartNewPath(corners[0]);
        foreach (var p in corners[1..]) AddLineTo(p);
        return this;
    }

    public List<List<Vector3>> Subpaths()
    {
        var result = new List<List<Vector3>>();
        if (Points.Count == 0) return result;
        var start = 0;
        for (var i = 0; i < CurveCount; i++)
        {
            if (!IsBreak(i)) continue;
            result.Add(Points.GetRange(start, 2 * i - start + 1));
            start = 2 * i + 2;
        }
        result.Add(Points.GetRange(start, Points.Count - start));
        return result;
    }

    /// <summary>Splits the longest curves to add this many more, without changing the shape.</summary>
    public VMobject InsertCurves(int count)
    {
        for (; count > 0 && CurveCount > 0; count--)
        {
            var best = -1;
            var longest = 0f;
            for (var i = 0; i < CurveCount; i++)
            {
                if (IsBreak(i)) continue;
                var length = CurveLength(i);
                if (length > longest) (best, longest) = (i, length);
            }
            if (best < 0) break;
            var (a0, h, a1) = Curve(best);
            Vector3 first = Vector3.Lerp(a0, h, 0.5f), second = Vector3.Lerp(h, a1, 0.5f);
            Points[2 * best + 1] = first;
            Points.InsertRange(2 * best + 2, [(first + second) / 2, second]);
        }
        return this;
    }

    /// <summary>How far along the path (0 to 1) the nearest point to the given one lies.</summary>
    public float ProportionFromPoint(Vector3 point)
    {
        const int samples = 500;
        return Enumerable.Range(0, samples + 1).Select(i => (float)i / samples)
            .MinBy(t => Vector3.DistanceSquared(PointFromProportion(t), point));
    }

    // ---------- Queries ----------

    public static Vector3 Evaluate(Vector3 a0, Vector3 h, Vector3 a1, float t) =>
        Vector3.Lerp(Vector3.Lerp(a0, h, t), Vector3.Lerp(h, a1, t), t);

    private float CurveLength(int i, int samples = 10)
    {
        if (IsBreak(i)) return 0;
        var (a0, h, a1) = Curve(i);
        var previous = a0;
        var length = 0f;
        for (var s = 1; s <= samples; s++)
        {
            var next = Evaluate(a0, h, a1, (float)s / samples);
            length += Vector3.Distance(previous, next);
            previous = next;
        }
        return length;
    }

    /// <summary>The point a given fraction (0 to 1) of the way along the path.</summary>
    public Vector3 PointFromProportion(float alpha)
    {
        if (alpha >= 1 || CurveCount == 0) return Last;
        var lengths = Enumerable.Range(0, CurveCount).Select(i => CurveLength(i)).ToArray();
        var target = Math.Max(alpha, 0) * lengths.Sum();
        for (var i = 0; i < lengths.Length; i++)
        {
            if (lengths[i] > 0 && target <= lengths[i])
            {
                var (a0, h, a1) = Curve(i);
                return Evaluate(a0, h, a1, target / lengths[i]);
            }
            target -= lengths[i];
        }
        return Last;
    }

    // ---------- Animation support ----------

    /// <summary>
    /// Makes this the [from, to] portion of source, by curve index. The point
    /// count is unchanged: curves outside the range collapse to a point.
    /// </summary>
    public virtual void BecomePartial(VMobject source, float from, float to)
    {
        var pts = source.Points.ToArray();
        var n = source.CurveCount;
        from = Math.Clamp(from, 0, 1);
        to = Math.Clamp(to, from, 1);

        if (n > 0 && (from > 0 || to < 1))
        {
            var i = Math.Min((int)(from * n), n - 1);
            var j = Math.Min((int)(to * n), n - 1);
            var t0 = from * n - i;
            var t1 = to * n - j;

            if (i == j) Trim(source, pts, i, t0, t1);
            else
            {
                Trim(source, pts, i, t0, 1);
                Trim(source, pts, j, 0, t1);
            }
            Array.Fill(pts, pts[2 * i], 0, 2 * i);
            var end = 2 * j + 2;
            Array.Fill(pts, pts[end], end, pts.Length - end);
        }

        Points.Clear();
        Points.AddRange(pts);
    }

    private static void Trim(VMobject source, Vector3[] pts, int i, float t0, float t1)
    {
        var (a0, h, a1) = source.Curve(i);
        if (source.IsBreak(i))
        {
            var p = t0 > 0 ? a1 : a0;
            (a0, h, a1) = (p, p, p);
        }
        else
        {
            if (t1 < 1) (h, a1) = (Vector3.Lerp(a0, h, t1), Evaluate(a0, h, a1, t1));
            if (t0 > 0)
            {
                var u = t1 > 0 ? t0 / t1 : 0;
                (a0, h) = (Evaluate(a0, h, a1, u), Vector3.Lerp(h, a1, u));
            }
        }
        (pts[2 * i], pts[2 * i + 1], pts[2 * i + 2]) = (a0, h, a1);
    }

    /// <summary>Gives two paths the same subpath layout and point count.</summary>
    public static void AlignPoints(VMobject a, VMobject b)
    {
        if (a is Surface or ImageMobject or ShaderMobject || b is Surface or ImageMobject or ShaderMobject)
        {
            if (a.Points.Count != b.Points.Count)
                throw new InvalidOperationException("Surfaces and images can only morph into ones with the same layout.");
            return;
        }
        if (a is DotCloud || b is DotCloud)
        {
            if (a is not DotCloud || b is not DotCloud || a.Points.Count == 0 || b.Points.Count == 0)
                throw new InvalidOperationException("Dot clouds can only morph into other dot clouds.");
            var (shorter, longer) = a.Points.Count < b.Points.Count ? (a, b) : (b, a);
            for (var i = 0; shorter.Points.Count < longer.Points.Count; i++) shorter.Points.Add(shorter.Points[i]);
            return;
        }
        if (a.Points.Count == 0 && b.Points.Count == 0) return;
        if (a.Points.Count == 0) a.StartNewPath(b.Center);
        if (b.Points.Count == 0) b.StartNewPath(a.Center);

        var sa = a.Subpaths();
        var sb = b.Subpaths();
        var count = Math.Max(sa.Count, sb.Count);
        Pad(sa, count);
        Pad(sb, count);

        for (var i = 0; i < count; i++)
        {
            var curves = Math.Max(sa[i].Count, sb[i].Count) / 2;
            sa[i] = Subdivide(sa[i], curves);
            sb[i] = Subdivide(sb[i], curves);
        }
        Join(a, sa);
        Join(b, sb);

        static void Pad(List<List<Vector3>> paths, int count)
        {
            var p = paths[^1][^1];
            while (paths.Count < count) paths.Add([p, p, p]);
        }

        static void Join(VMobject target, List<List<Vector3>> paths)
        {
            target.Points.Clear();
            foreach (var path in paths)
            {
                if (target.Points.Count > 0) target.Points.Add(target.Points[^1]);
                target.Points.AddRange(path);
            }
        }
    }

    /// <summary>Splits curves, longest first, until the path has the target count.</summary>
    private static List<Vector3> Subdivide(List<Vector3> path, int target)
    {
        var n = path.Count / 2;
        // A lone point has no curves yet.
        if (n == 0) return [.. Enumerable.Repeat(path[0], 2 * target + 1)];
        if (n >= target) return path;

        var lengths = new float[n];
        for (var i = 0; i < n; i++)
            lengths[i] = Vector3.Distance(path[2 * i], path[2 * i + 1])
                       + Vector3.Distance(path[2 * i + 1], path[2 * i + 2]);

        var parts = Enumerable.Repeat(1, n).ToArray();
        for (var extra = target - n; extra > 0; extra--)
            parts[Enumerable.Range(0, n).MaxBy(i => lengths[i] / parts[i])]++;

        var result = new List<Vector3> { path[0] };
        for (var i = 0; i < n; i++)
        {
            var (a0, h, a1) = (path[2 * i], path[2 * i + 1], path[2 * i + 2]);
            for (var k = parts[i]; k > 0; k--)
            {
                var t = 1f / k;
                var m1 = Vector3.Lerp(a0, h, t);
                var m2 = Vector3.Lerp(h, a1, t);
                var mid = Vector3.Lerp(m1, m2, t);
                result.AddRange([m1, mid]);
                (a0, h) = (mid, m2);
            }
        }
        return result;
    }

    /// <summary>Blends aligned paths and their styles (call AlignPoints first).</summary>
    public override void Interpolate(Mobject from, Mobject to, float alpha)
    {
        base.Interpolate(from, to, alpha);
        if (from is not VMobject a || to is not VMobject b) return;

        _stroke = Gradient.Blend(a._stroke, b._stroke, alpha);
        _fill = Gradient.Blend(a._fill, b._fill, alpha);
        _widths = Gradient.Blend(a._widths, b._widths, alpha);
        FillOpacity = float.Lerp(a.FillOpacity, b.FillOpacity, alpha);
        GradientDirection = Vector3.Lerp(a.GradientDirection, b.GradientDirection, alpha);
        StrokeBehind = alpha < 0.5f ? a.StrokeBehind : b.StrokeBehind;
    }
}
