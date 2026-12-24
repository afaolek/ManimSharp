using System.Numerics;
using ManimSharp.Core;
using ManimSharp.Text;
using Xunit;

namespace ManimSharp.Tests;

public class MediaTests
{
    [Fact]
    public void Svg_styles_and_basic_shapes_are_read()
    {
        const string svg = """
            <svg xmlns='http://www.w3.org/2000/svg'>
              <g fill='none' stroke='#f00' stroke-width='2'>
                <circle cx='5' cy='5' r='5'/>
                <polygon points='0,0 4,0 4,4' style='fill:blue'/>
              </g>
            </svg>
            """;
        var shapes = SvgImporter.Import(svg, useStyles: true);

        Assert.Equal(2, shapes.Count);
        Assert.Equal(0f, shapes[0].FillOpacity);
        Assert.Equal(2f, shapes[0].StrokeWidth);
        Assert.Equal(1f, shapes[1].FillOpacity);
    }

    [Fact]
    public void Arc_command_draws_a_half_circle()
    {
        var path = SvgImporter.ParsePath("M0 0A5 5 0 0110 0");
        var (min, max) = path.Bounds();
        Assert.InRange(path.PointFromProportion(0.5f).Y, -5.01f, -4.99f);
        Assert.InRange(max.X, 9.99f, 10.01f);
    }

    private sealed class Silent : IFrameSink
    {
        public void Emit(IReadOnlyList<Mobject> mobjects) { }
    }

    private sealed class Noisy(string file) : Scene
    {
        public override void Construct()
        {
            Wait(1.5f);
            AddSound(file);
        }
    }

    [Fact]
    public void Sounds_remember_when_they_start()
    {
        var file = Path.GetTempFileName();
        var scene = new Noisy(file);
        scene.Run(new Silent(), fps: 10);
        Assert.InRange((float)scene.Sounds[0].Seconds, 1.49f, 1.51f);
        File.Delete(file);
    }
}
