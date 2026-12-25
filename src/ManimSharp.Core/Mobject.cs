using System.Numerics;

namespace ManimSharp.Core;

/// <summary>Base class for everything that can appear in a scene.</summary>
public class Mobject
{
    public List<Vector3> Points { get; private set; } = [];
    public List<Mobject> Submobjects { get; private set; } = [];

    /// <summary>Run before every frame; the float is the frame duration in seconds.</summary>
    public List<Action<Mobject, float>> Updaters { get; private set; } = [];

    /// <summary>Stays put on screen while the camera moves (titles, captions).</summary>
    public bool FixedInFrame { get; set; }

    /// <summary>Always turned towards the viewer, though placed in 3D (labels).</summary>
    public bool FacesCamera { get; set; }

    /// <summary>Multiplies the opacity of this object and everything inside it.</summary>
    public float Opacity { get; set; } = 1;

    /// <summary>Higher values are drawn later, on top. Added to the parents' values.</summary>
    public int ZIndex { get; set; }

    /// <summary>The copy made by SaveState.</summary>
    public Mobject? SavedState { get; internal set; }

    /// <summary>The copy made by GenerateTarget.</summary>
    public Mobject? Target { get; internal set; }

    public float Width { get { var (min, max) = Bounds(); return max.X - min.X; } }
    public virtual float Height { get { var (min, max) = Bounds(); return max.Y - min.Y; } }
    public float Depth { get { var (min, max) = Bounds(); return max.Z - min.Z; } }

    /// <summary>The first child is number 0.</summary>
    public Mobject this[int index] => Submobjects[index];

    /// <summary>The first point of the first part that has any.</summary>
    public Vector3 Start => Family().First(m => m.Points.Count > 0).Points[0];

    /// <summary>The last point of the last part that has any.</summary>
    public Vector3 End => Family().Last(m => m.Points.Count > 0).Points[^1];

    public Mobject Remove(params ReadOnlySpan<Mobject> children)
    {
        foreach (var child in children) Submobjects.Remove(child);
        return this;
    }

    /// <summary>Adds children behind the existing ones.</summary>
    public Mobject AddToBack(params ReadOnlySpan<Mobject> children)
    {
        Submobjects.InsertRange(0, children.ToArray());
        return this;
    }

    public Vector3 Left => GetCorner(-Vector3.UnitX);
    public Vector3 Right => GetCorner(Vector3.UnitX);
    public Vector3 Top => GetCorner(Vector3.UnitY);
    public Vector3 Bottom => GetCorner(-Vector3.UnitY);

    /// <summary>A point on the bounding box: an edge for one direction, a corner for two.</summary>
    public Vector3 GetCorner(Vector3 direction)
    {
        var (min, max) = Bounds();
        var side = new Vector3(MathF.Sign(direction.X), MathF.Sign(direction.Y), MathF.Sign(direction.Z));
        return (min + max) / 2 + side * (max - min) / 2;
    }

    /// <summary>Sets this object part of the way between two objects with the same layout.</summary>
    public virtual void Interpolate(Mobject from, Mobject to, float alpha)
    {
        if (from.Points.Count != to.Points.Count)
            throw new InvalidOperationException("These objects cannot be morphed into one another.");
        Points.Clear();
        for (var i = 0; i < from.Points.Count; i++)
            Points.Add(Vector3.Lerp(from.Points[i], to.Points[i], alpha));
        Opacity = float.Lerp(from.Opacity, to.Opacity, alpha);
    }

    public Mobject Add(params ReadOnlySpan<Mobject> children)
    {
        foreach (var child in children) Submobjects.Add(child);
        return this;
    }

    /// <summary>This object followed by all of its descendants.</summary>
    public IEnumerable<Mobject> Family() =>
        Submobjects.SelectMany(s => s.Family()).Prepend(this);

    public void ApplyFunction(Func<Vector3, Vector3> f)
    {
        foreach (var m in Family())
            for (var i = 0; i < m.Points.Count; i++)
                m.Points[i] = f(m.Points[i]);
    }

    /// <summary>Box around all anchors and handles (slightly loose for curves).</summary>
    public (Vector3 Min, Vector3 Max) Bounds()
    {
        var all = Family().SelectMany(m => m.Points).ToList();
        if (all.Count == 0) return default;
        return (all.Aggregate(Vector3.Min), all.Aggregate(Vector3.Max));
    }

    public Vector3 Center
    {
        get { var (min, max) = Bounds(); return (min + max) / 2; }
    }

    /// <summary>Deep copy of points and submobjects.</summary>
    internal Mobject Shallow() => (Mobject)MemberwiseClone();

    public virtual Mobject Clone()
    {
        var copy = (Mobject)MemberwiseClone();
        copy.Points = [.. Points];
        copy.Updaters = [.. Updaters];
        copy.Submobjects = [.. Submobjects.Select(s => s.Clone())];
        return copy;
    }
}

/// <summary>A group that can hold any kind of object, including pictures and other groups.</summary>
public class Group : Mobject
{
    public Group(params ReadOnlySpan<Mobject> items)
    {
        foreach (var item in items) Add(item);
    }
}
