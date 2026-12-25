using System.Numerics;

namespace ManimSharp.Core;

/// <summary>A picture of part of the complex plane, computed on the graphics card.</summary>
public abstract class FractalMobject : ShaderMobject
{
    private protected const string Common = """
        uniform vec2 centre;
        uniform float scale;       // plane units per scene unit
        uniform float iterations;

        vec3 palette(float t) {
            vec3 a = vec3(0.02, 0.05, 0.2), b = vec3(0.34, 0.77, 0.87), c = vec3(1.0, 0.95, 0.4);
            t = fract(t) * 3.0;
            return t < 1.0 ? mix(a, b, t) : t < 2.0 ? mix(b, c, t - 1.0) : mix(c, a, t - 2.0);
        }
        vec2 times(vec2 a, vec2 b) { return vec2(a.x * b.x - a.y * b.y, a.x * b.y + a.y * b.x); }
        vec2 over(vec2 a, vec2 b) { return vec2(dot(a, b), a.y * b.x - a.x * b.y) / max(dot(b, b), 1e-20); }

        """;

    private protected FractalMobject(string body, float width, float height, Vector2 centre, float span, int iterations)
        : base(Common + body, width, height)
    {
        View(centre, span);
        Set("iterations", iterations);
    }

    public Vector2 ViewCentre => new(Uniforms["centre"][0], Uniforms["centre"][1]);

    /// <summary>How much of the plane fits from top to bottom.</summary>
    public float Span => Uniforms["scale"][0] * LocalHeight;

    /// <summary>Chooses which part of the plane is shown.</summary>
    public FractalMobject View(Vector2 centre, float span)
    {
        Set("centre", centre.X, centre.Y);
        Set("scale", span / LocalHeight);
        return this;
    }
}

/// <summary>Zooms at an even rate towards a new view.</summary>
public class ZoomFractal(FractalMobject fractal, Vector2 centre, float span) : Animation(fractal)
{
    private Vector2 _centre;
    private float _span;

    public override void Begin() => (_centre, _span) = (fractal.ViewCentre, fractal.Span);

    public override void Interpolate(float alpha)
    {
        var now = _span * MathF.Pow(span / _span, alpha);
        // Move the centre in step with the zoom, so the target stays in view.
        var done = MathF.Abs(_span - span) < 1e-9f ? alpha : (_span - now) / (_span - span);
        fractal.View(Vector2.Lerp(_centre, centre, done), now);
    }
}

public class MandelbrotFractal(float width = 14.22f, float height = 8, int iterations = 200) : FractalMobject("""
    vec4 shade(vec2 p) {
        vec2 c = centre + p * scale, z = vec2(0.0);
        for (int i = 0; i < int(iterations); i++) {
            z = times(z, z) + c;
            float m = dot(z, z);
            if (m > 256.0) return vec4(palette((float(i) + 1.0 - log2(log2(m) / 2.0)) / 40.0), 1.0);
        }
        return vec4(0.0, 0.0, 0.0, 1.0);
    }
    """, width, height, new(-0.6f, 0), 2.6f, iterations);

public class JuliaFractal : FractalMobject
{
    public JuliaFractal(Complex parameter, float width = 14.22f, float height = 8, int iterations = 200)
        : base("""
            uniform vec2 parameter;
            vec4 shade(vec2 p) {
                vec2 z = centre + p * scale;
                for (int i = 0; i < int(iterations); i++) {
                    z = times(z, z) + parameter;
                    float m = dot(z, z);
                    if (m > 256.0) return vec4(palette((float(i) + 1.0 - log2(log2(m) / 2.0)) / 40.0), 1.0);
                }
                return vec4(0.0, 0.0, 0.0, 1.0);
            }
            """, width, height, default, 3, iterations) => SetParameter(parameter);

    public JuliaFractal SetParameter(Complex c)
    {
        Set("parameter", (float)c.Real, (float)c.Imaginary);
        return this;
    }
}

/// <summary>Colours each starting point by the root that Newton's method reaches.</summary>
public class NewtonFractal : FractalMobject
{
    public NewtonFractal(Complex[] roots, float width = 14.22f, float height = 8, int iterations = 30)
        : base("""
            uniform vec2 roots[8];
            uniform float count;
            vec4 shade(vec2 p) {
                const vec3 colours[8] = vec3[8](vec3(0.27, 0.37, 0.60), vec3(0.51, 0.76, 0.40), vec3(0.99, 0.38, 0.33),
                    vec3(0.96, 0.82, 0.28), vec3(0.60, 0.45, 0.70), vec3(0.34, 0.77, 0.87), vec3(0.93, 0.55, 0.20),
                    vec3(0.55, 0.55, 0.55));
                vec2 z = centre + p * scale;
                int n = int(count), used = 0;
                for (int i = 0; i < int(iterations); i++, used++) {
                    vec2 sum = vec2(0.0);      // p'(z)/p(z) is the sum of 1/(z - root)
                    float nearest = 1e20;
                    for (int k = 0; k < n; k++) {
                        vec2 d = z - roots[k];
                        nearest = min(nearest, length(d));
                        sum += over(vec2(1.0, 0.0), d);
                    }
                    if (nearest < 1e-3) break;
                    z -= over(vec2(1.0, 0.0), sum);
                }
                int best = 0;
                for (int k = 1; k < n; k++)
                    if (distance(z, roots[k]) < distance(z, roots[best])) best = k;
                return vec4(colours[best] * (1.0 - 0.7 * float(used) / iterations), 1.0);
            }
            """, width, height, default, 5, iterations) => SetRoots(roots);

    /// <summary>Between two and eight roots.</summary>
    public NewtonFractal SetRoots(params Complex[] roots)
    {
        if (roots.Length is < 2 or > 8) throw new ArgumentException("Give between two and eight roots.");
        for (var i = 0; i < roots.Length; i++) Set($"roots[{i}]", (float)roots[i].Real, (float)roots[i].Imaginary);
        Set("count", roots.Length);
        return this;
    }
}
