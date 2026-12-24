using System.Numerics;

namespace ManimSharp.Core;

public class ThreeDAxes : VGroup
{
    public Range X { get; }
    public Range Y { get; }
    public Range Z { get; }

    public ThreeDAxes(Range x, Range y, Range z, float width = 6, float depth = 6, float height = 4)
    {
        (X, Y, Z) = (x, y, z);
        var size = new Vector3(width, depth, height);
        var low = new Vector3(x.Min, y.Min, z.Min);
        var span = new Vector3(x.Length, y.Length, z.Length);
        // The axes meet at zero, or at the nearest end of each range.
        var zero = new Vector3(Math.Clamp(0, x.Min, x.Max), Math.Clamp(0, y.Min, y.Max),
                               Math.Clamp(0, z.Min, z.Max));
        Vector3 At(Vector3 value) => ((value - low) / span - new Vector3(0.5f)) * size;

        void Axis(Range range, Vector3 unit, Vector3 tick)
        {
            var from = zero * (Vector3.One - unit) + unit * range.Min;
            var to = zero * (Vector3.One - unit) + unit * range.Max;
            var axis = new Line(At(from), At(to));
            var ticks = new VMobject { StrokeWidth = 2 };
            foreach (var t in range.Ticks())
            {
                var p = At(zero * (Vector3.One - unit) + unit * t);
                ticks.StartNewPath(p - tick * 0.08f).AddLineTo(p + tick * 0.08f);
            }
            Add(axis, ticks);
        }

        Axis(x, Vector3.UnitX, Vector3.UnitY);
        Axis(y, Vector3.UnitY, Vector3.UnitX);
        Axis(z, Vector3.UnitZ, Vector3.UnitX);
    }

    private VMobject Line(int axis) => (VMobject)Submobjects[2 * axis];

    /// <summary>Graph coordinates to scene point; follows the axes if they move.</summary>
    public Vector3 C2P(float x, float y, float z)
    {
        var values = new[] { x, y, z };
        Range[] ranges = [X, Y, Z];
        var origin = Line(0).Points[0];
        // Start from the x axis's left end, then step along each axis direction.
        var result = origin;
        for (var i = 0; i < 3; i++)
        {
            var step = Line(i).Points[^1] - Line(i).Points[0];
            var start = i == 0 ? ranges[0].Min : Math.Clamp(0, ranges[i].Min, ranges[i].Max);
            result += (values[i] - start) / ranges[i].Length * step;
        }
        return result;
    }

    /// <summary>The surface z = f(x, y) in these axes' coordinates.</summary>
    public Surface Graph(Func<float, float, float> f, int resolution = 60) =>
        new((a, b) => C2P(a, b, f(a, b)), X, Y, resolution);
}
