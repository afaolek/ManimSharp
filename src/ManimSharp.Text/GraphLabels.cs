using System.Globalization;
using System.Numerics;
using ManimSharp.Core;

namespace ManimSharp.Text;

public static class GraphLabelExtensions
{
    private static Tex Number(float value) => new(value.ToString("0.###", CultureInfo.InvariantCulture));

    /// <summary>A number under each tick.</summary>
    public static VGroup NumberLabels(this NumberLine line, float scale = 0.6f) =>
        new([.. line.Range.Ticks().Select(t => (VMobject)Number(t).Scale(scale).NextTo(
            new Dot(line.N2P(t), 0.1f), Dir.Down, 0.15f))]);

    /// <summary>Numbers along both axes of a plane; a complex plane marks the upright axis with i.</summary>
    public static VGroup CoordinateLabels(this NumberPlane plane, float scale = 0.45f)
    {
        var labels = new VGroup();
        var imaginary = plane is ComplexPlane;
        void Place(Tex label, Vector3 at) =>
            labels.Add(label.Scale(scale).NextTo(new Dot(at, 0.02f), Dir.Down + Dir.Left, 0.05f));

        foreach (var x in plane.X.Ticks().Where(x => x != 0 && x > plane.X.Min))
            Place(Number(x), plane.C2P(x, 0));
        foreach (var y in plane.Y.Ticks().Where(y => y != 0 && y > plane.Y.Min))
            Place(!imaginary ? Number(y) : new Tex(y == 1 ? "i" : y == -1 ? "-i"
                : y.ToString(CultureInfo.InvariantCulture) + "i"), plane.C2P(0, y));
        return labels;
    }

    public static VGroup AxisTitles(this ICoordinateSystem axes, string x = "x", string y = "y")
    {
        var (x0, y0) = (Math.Clamp(0, axes.X.Min, axes.X.Max), Math.Clamp(0, axes.Y.Min, axes.Y.Max));
        return new(new Tex(x).NextTo(new Dot(axes.C2P(axes.X.Max, y0)), Dir.Up),
                   new Tex(y).NextTo(new Dot(axes.C2P(x0, axes.Y.Max)), Dir.Right));
    }

    /// <summary>A formula beside a graph, by default near its right-hand end.</summary>
    public static Tex GraphLabel(this ICoordinateSystem axes, Func<float, float> f, string label,
                                 float? x = null, Vector3? direction = null, Rgba? color = null)
    {
        var at = x ?? Enumerable.Range(0, 101)
            .Select(i => float.Lerp(axes.X.Max, axes.X.Min, i / 100f))
            .FirstOrDefault(t => f(t) >= axes.Y.Min && f(t) <= axes.Y.Max, axes.X.Max);
        var result = new Tex(label);
        result.NextTo(new Dot(axes.C2P(at, f(at))), direction ?? Dir.Up + Dir.Right, 0.1f);
        result.SetColor(color ?? Rgba.Blue);
        return result.ShiftOntoScreen(0.2f);
    }

    public static VGroup BarLabels(this BarChart chart, params string[] names) =>
        new([.. names.Zip(chart.Bars.Submobjects).Select(pair =>
            (VMobject)new Tex($@"\text{{{pair.First}}}").Scale(0.7f).NextTo(pair.Second, Dir.Down, 0.2f))]);
}
