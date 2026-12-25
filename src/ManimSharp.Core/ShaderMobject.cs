using System.Numerics;

namespace ManimSharp.Core;

/// <summary>
/// A rectangle painted by your own GLSL. Write a function "vec4 shade(vec2 p)", where p is the position
/// inside the rectangle in scene units, measured from its centre. Declare any uniforms above it.
/// </summary>
public class ShaderMobject : VMobject
{
    private Dictionary<string, float[]> _uniforms = [];

    public string Source { get; }
    public float LocalWidth { get; }
    public float LocalHeight { get; }

    /// <summary>The values passed to the shader, one to four numbers each.</summary>
    public IReadOnlyDictionary<string, float[]> Uniforms => _uniforms;

    /// <summary>The complete fragment shader.</summary>
    public string FragmentSource =>
        "#version 400 core\nin vec2 uv;\nuniform float opacity;\nout vec4 result;\n" + Source +
        "\nvoid main() { vec4 c = shade(uv); result = vec4(c.rgb, c.a * opacity); }\n";

    public ShaderMobject(string source, float width = 4, float height = 4)
    {
        (Source, LocalWidth, LocalHeight) = (source, width, height);
        float x = width / 2, y = height / 2;
        Points.AddRange([new(-x, y, 0), new(x, y, 0), new(x, -y, 0), new(-x, -y, 0)]);
        (StrokeWidth, FillOpacity) = (0, 1);
    }

    /// <summary>Sets a float, vec2, vec3 or vec4 uniform.</summary>
    public ShaderMobject Set(string name, params float[] values)
    {
        if (values.Length is < 1 or > 4) throw new ArgumentException("Give one to four numbers.", nameof(values));
        _uniforms = new(_uniforms) { [name] = [.. values] };
        return this;
    }

    public override void BecomePartial(VMobject source, float from, float to) { }

    public override void Interpolate(Mobject from, Mobject to, float alpha)
    {
        base.Interpolate(from, to, alpha);
        if (from is not ShaderMobject a || to is not ShaderMobject b) return;
        _uniforms = a._uniforms.ToDictionary(u => u.Key, u => b._uniforms.TryGetValue(u.Key, out var end)
            ? u.Value.Zip(end, (s, e) => float.Lerp(s, e, alpha)).ToArray()
            : u.Value);
    }
}
