using System.Numerics;
using ManimSharp.Core;
using ManimSharp.Text;
using Range = ManimSharp.Core.Range;

namespace ManimSharp.Samples;

public class Controls : Scene
{
    public override void Construct()
    {
        var axes = new Axes(new Range(-4, 4), new Range(-4, 4), 7, 7);
        var a = new Slider(-2, 2, 1, step: 0.1f).Shift(new Vector3(5, 1, 0));
        var label = new Tex("a").NextTo(a, Dir.Left).FixInFrame();
        var shade = new Checkbox().Shift(new Vector3(5, -0.5f, 0));
        var reset = new Button(() => a.Value = 1).Shift(new Vector3(5, -1.8f, 0));
        reset.Add(new Tex(@"\text{reset}").Scale(0.7f).MoveTo(reset.Center));

        var parabola = Updating.AlwaysRedraw(() => axes.Plot(x => a.Value * x * x / 2));
        var area = Updating.AlwaysRedraw(() =>
            axes.Area(x => a.Value * x * x / 4, -2, 2, opacity: shade.Checked ? 0.5f : 0));

        Add(axes, area, parabola, a, label, shade, reset);
        Wait();
        Embed(new { axes, a, parabola }); // drag the slider, or type C#; 'exit' to go on
    }
}
