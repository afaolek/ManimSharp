using System.Numerics;

namespace ManimSharp.Core;

/// <summary>Sizing, placing and arranging. Changes happen at once; wrap them in Animate to show them.</summary>
public static class PlacementExtensions
{
    private static readonly Vector2 HalfFrame = new(4f * 16 / 9, 4);

    // ---------- Size ----------

    /// <summary>Scales along one axis only (Vector3.UnitX, UnitY or UnitZ).</summary>
    public static T Stretch<T>(this T m, float factor, Vector3 axis, Vector3? about = null) where T : Mobject
    {
        var c = about ?? m.Center;
        var scale = Vector3.One + (factor - 1) * Vector3.Abs(axis);
        m.ApplyFunction(p => c + (p - c) * scale);
        return m;
    }

    private static T Resize<T>(T m, float wanted, float now, Vector3 axis, bool stretch) where T : Mobject =>
        now < 1e-6f ? m : stretch ? m.Stretch(wanted / now, axis) : m.Scale(wanted / now);

    /// <summary>Scales to a width, keeping the proportions unless stretch is true.</summary>
    public static T SetWidth<T>(this T m, float width, bool stretch = false) where T : Mobject =>
        Resize(m, width, m.Width, Vector3.UnitX, stretch);

    public static T SetHeight<T>(this T m, float height, bool stretch = false) where T : Mobject =>
        Resize(m, height, m.Height, Vector3.UnitY, stretch);

    public static T SetDepth<T>(this T m, float depth, bool stretch = false) where T : Mobject =>
        Resize(m, depth, m.Depth, Vector3.UnitZ, stretch);

    public static T MatchWidth<T>(this T m, Mobject other, bool stretch = false) where T : Mobject =>
        m.SetWidth(other.Width, stretch);

    public static T MatchHeight<T>(this T m, Mobject other, bool stretch = false) where T : Mobject =>
        m.SetHeight(other.Height, stretch);

    /// <summary>Takes the place and size of another object.</summary>
    public static T Replace<T>(this T m, Mobject other, bool stretch = false) where T : Mobject
    {
        if (stretch) m.SetWidth(other.Width, true).SetHeight(other.Height, true);
        else if (other.Width > 1e-6f) m.SetWidth(other.Width);
        else m.SetHeight(other.Height);
        return m.MoveTo(other.Center);
    }

    // ---------- Placement ----------

    /// <summary>Moves into a corner of the frame: ToCorner(Dir.Up + Dir.Left).</summary>
    public static T ToCorner<T>(this T m, Vector3 corner, float buff = 0.5f) where T : Mobject =>
        m.ToEdge(corner, buff);

    /// <summary>Lines up one edge with the same edge of another object.</summary>
    public static T AlignTo<T>(this T m, Mobject other, Vector3 direction) where T : Mobject
    {
        var gap = other.GetCorner(direction) - m.GetCorner(direction);
        return m.Shift(gap * Vector3.Abs(Vector3.Clamp(direction * 1e6f, -Vector3.One, Vector3.One)));
    }

    public static T SetX<T>(this T m, float x) where T : Mobject => m.Shift(new(x - m.Center.X, 0, 0));
    public static T SetY<T>(this T m, float y) where T : Mobject => m.Shift(new(0, y - m.Center.Y, 0));
    public static T SetZ<T>(this T m, float z) where T : Mobject => m.Shift(new(0, 0, z - m.Center.Z));
    public static T MatchX<T>(this T m, Mobject other) where T : Mobject => m.SetX(other.Center.X);
    public static T MatchY<T>(this T m, Mobject other) where T : Mobject => m.SetY(other.Center.Y);
    public static T MatchZ<T>(this T m, Mobject other) where T : Mobject => m.SetZ(other.Center.Z);

    /// <summary>Nudges the object back inside the normal 16:9 frame.</summary>
    public static T ShiftOntoScreen<T>(this T m, float buff = 0.5f) where T : Mobject
    {
        var (min, max) = m.Bounds();
        var limit = HalfFrame - new Vector2(buff);
        var x = max.X > limit.X ? limit.X - max.X : min.X < -limit.X ? -limit.X - min.X : 0;
        var y = max.Y > limit.Y ? limit.Y - max.Y : min.Y < -limit.Y ? -limit.Y - min.Y : 0;
        return m.Shift(new(x, y, 0));
    }

    /// <summary>Mirrors by turning half way round an axis; Dir.Up swaps left and right.</summary>
    public static T Flip<T>(this T m, Vector3? axis = null) where T : Mobject =>
        m.Rotate(MathF.PI, axis ?? Vector3.UnitY);

    /// <summary>Turns, scales and moves the object so that its ends land on the two points.</summary>
    public static T PutStartAndEndOn<T>(this T m, Vector3 start, Vector3 end) where T : Mobject
    {
        var origin = m.Start;
        var now = m.End - origin;
        var wanted = end - start;
        if (now.LengthSquared() < 1e-12f)
            throw new InvalidOperationException("The object starts and ends at the same point.");

        var from = Vector3.Normalize(now);
        var to = wanted.LengthSquared() < 1e-12f ? from : Vector3.Normalize(wanted);
        var dot = Math.Clamp(Vector3.Dot(from, to), -1, 1);
        var axis = Vector3.Cross(from, to);
        if (axis.LengthSquared() < 1e-10f) // parallel or opposite
            axis = MathF.Abs(from.Z) < 0.9f
                ? Vector3.Cross(from, Vector3.Cross(Vector3.UnitZ, from))
                : Vector3.UnitY;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(dot));
        var scale = wanted.Length() / now.Length();
        m.ApplyFunction(p => start + Vector3.Transform(p - origin, turn) * scale);
        return m;
    }

    // ---------- Groups ----------

    /// <summary>Arranges the children in rows and columns, about the same centre.</summary>
    public static T ArrangeInGrid<T>(this T group, int? rows = null, int? columns = null, float buff = 0.25f)
        where T : Mobject
    {
        var n = group.Submobjects.Count;
        if (n == 0) return group;
        var across = columns ?? (rows is { } r ? (n + r - 1) / r : (int)Math.Ceiling(Math.Sqrt(n)));
        var down = (n + across - 1) / across;
        var centre = group.Center;
        var cellWidth = group.Submobjects.Max(s => s.Width) + buff;
        var cellHeight = group.Submobjects.Max(s => s.Height) + buff;

        for (var i = 0; i < n; i++)
            group[i].MoveTo(new Vector3((i % across - (across - 1) / 2f) * cellWidth,
                                        ((down - 1) / 2f - i / across) * cellHeight, 0));
        return group.MoveTo(centre);
    }

    /// <summary>A group of independent copies.</summary>
    public static Group Replicate(this Mobject m, int count) =>
        new([.. Enumerable.Range(0, count).Select(_ => m.Copy())]);

    public static VGroup Replicate(this VMobject m, int count) =>
        new([.. Enumerable.Range(0, count).Select(_ => m.Copy())]);

    public static Group GetGrid(this Mobject m, int rows, int columns, float buff = 0.25f) =>
        m.Replicate(rows * columns).ArrangeInGrid(rows, columns, buff);

    public static VGroup GetGrid(this VMobject m, int rows, int columns, float buff = 0.25f) =>
        m.Replicate(rows * columns).ArrangeInGrid(rows, columns, buff);

    /// <summary>Reorders the children, from left to right unless another key is given.</summary>
    public static T Sort<T>(this T group, Func<Mobject, float>? key = null) where T : Mobject
    {
        var ordered = group.Submobjects.OrderBy(key ?? (s => s.Center.X)).ToList();
        group.Submobjects.Clear();
        group.Submobjects.AddRange(ordered);
        return group;
    }

    /// <summary>Mixes up the children. The same seed always gives the same order.</summary>
    public static T Shuffle<T>(this T group, int seed = 0) where T : Mobject
    {
        var random = new Random(seed);
        var list = group.Submobjects;
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return group;
    }

    // ---------- Matching appearance ----------

    private static VMobject FirstShape(Mobject m) =>
        m.Family().OfType<VMobject>().FirstOrDefault(v => v.Points.Count > 0)
        ?? m as VMobject ?? throw new InvalidOperationException("There is no shape to copy from.");

    public static T MatchColor<T>(this T m, Mobject other) where T : Mobject
    {
        var from = FirstShape(other);
        foreach (var part in m.Family().OfType<VMobject>())
            (part.StrokeColors, part.FillColors) = (from.StrokeColors, from.FillColors);
        return m;
    }

    public static T MatchStyle<T>(this T m, Mobject other) where T : Mobject
    {
        var from = FirstShape(other);
        m.MatchColor(other);
        foreach (var part in m.Family().OfType<VMobject>())
        {
            (part.StrokeWidths, part.FillOpacity) = (from.StrokeWidths, from.FillOpacity);
            (part.GradientDirection, part.StrokeBehind) = (from.GradientDirection, from.StrokeBehind);
        }
        return m;
    }
}
