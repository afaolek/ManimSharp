using System.Globalization;
using System.Numerics;
using ManimSharp.Core;

namespace ManimSharp.Text;

public static class AxisLabels
{
    public static VMobject NumberLabels(this Axes axes, float scale = 0.6f)
    {
        var labels = new VMobject();
        foreach (var x in axes.X.Ticks().Where(t => t != 0))
            labels.Add(Label(x, axes.C2P(x, Math.Clamp(0, axes.Y.Min, axes.Y.Max)) - 0.3f * Vector3.UnitY));
        foreach (var y in axes.Y.Ticks().Where(t => t != 0))
            labels.Add(Label(y, axes.C2P(Math.Clamp(0, axes.X.Min, axes.X.Max), y) - 0.35f * Vector3.UnitX));
        return labels;

        Tex Label(float value, Vector3 at) =>
            new Tex(value.ToString("0.##", CultureInfo.InvariantCulture)).Scale(scale).MoveTo(at);
    }
}
