using System.Numerics;
using ManimSharp.Core;
using Range = ManimSharp.Core.Range;

namespace ManimSharp.Samples;

public class FieldsAndFractals : Scene
{
    public override void Construct()
    {
        static Vector3 Spiral(Vector3 p) => new(-p.Y - p.X / 3, p.X - p.Y / 3, 0);
        Range across = new(-7, 7, 0.8f), up = new(-4, 4, 0.8f);

        var arrows = new VectorField(Spiral, across, up, strong: 5);
        Play(new LaggedStartMap(a => new ShowCreation(a), arrows, 0.01f) { RunTime = 3 });
        Play(new FadeOut(arrows));

        var streams = new AnimatedStreamLines(new StreamLines(Spiral, across, up, strong: 5));
        Add(streams);
        Wait(3);
        Remove(streams);

        var mandelbrot = new MandelbrotFractal(iterations: 400);
        Play(new FadeIn(mandelbrot));
        Play(new ZoomFractal(mandelbrot, new(-0.7436f, 0.1318f), 0.01f) { RunTime = 5 });
        Play(new FadeOut(mandelbrot));

        var julia = new JuliaFractal(new Complex(-0.8, 0.156));
        Play(new FadeIn(julia));
        Play(new UpdateFromAlphaFunc(julia, (_, a) =>
            julia.SetParameter(new Complex(-0.8 + 0.5 * a, 0.156 + 0.2 * a))) { RunTime = 3 });
        Play(new FadeOut(julia));

        var newton = new NewtonFractal([1, new(-0.5, 0.866), new(-0.5, -0.866)]);
        Play(new FadeIn(newton));
        Wait();
        Play(new FadeOut(newton));

        // Your own shader: ripples whose phase follows a tracker.
        var ripples = new ShaderMobject("""
            uniform float phase;
            vec4 shade(vec2 p) {
                float wave = 0.5 + 0.5 * sin(6.0 * length(p) - phase);
                return vec4(0.1, 0.4 * wave, wave, smoothstep(3.0, 2.8, length(p)));
            }
            """, 6, 6).Set("phase", 0);
        var phase = new ValueTracker();
        Add(phase);
        ripples.AddUpdater(r => r.Set("phase", phase.Value));
        Play(new FadeIn(ripples));
        Play(new ChangeValue(phase, 20) { RunTime = 4, Rate = Rates.Linear });
    }
}
