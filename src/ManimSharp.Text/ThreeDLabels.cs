using System.Numerics;
using ManimSharp.Core;

namespace ManimSharp.Text;

public static class ThreeDLabels
{
    /// <summary>x, y and z at the ends of the axes, always facing the viewer.</summary>
    public static VGroup Labels(this ThreeDAxes axes, float scale = 0.8f)
    {
        VMobject At(string name, int axis, Vector3 gap)
        {
            var end = ((VMobject)axes.Submobjects[2 * axis]).Points[^1];
            var label = new Tex(name).Scale(scale).MoveTo(end + gap);
            label.FacesCamera = true;
            return label;
        }

        return new VGroup(At("x", 0, 0.35f * Vector3.UnitX),
                          At("y", 1, 0.35f * Vector3.UnitY),
                          At("z", 2, 0.35f * Vector3.UnitZ));
    }
}
