using System.Numerics;
using System.Runtime.InteropServices;
using ManimSharp.Core;
using Silk.NET.OpenGL;

namespace ManimSharp.Rendering;

/// <summary>Draws VMobjects in 2D. The frame is 8 units high, as in ManimGL.</summary>
public sealed class GlRenderer : IDisposable
{
    public const float FrameHeight = 8;
    private const float StrokeUnit = 0.01f;

    private const float LineLift = 0.03f; // keeps lines lying on a surface visible

    private const string MeshVertexSource = """
        #version 330 core
        layout (location = 0) in vec3 position;
        layout (location = 1) in vec4 vertexColor;
        uniform vec2 halfFrame;
        out vec4 shade;
        void main() {
            shade = vertexColor;
            gl_Position = vec4(position.xy / halfFrame, -position.z / 100.0, 1.0);
        }
        """;

    private const string MeshFragmentSource = """
        #version 330 core
        in vec4 shade;
        out vec4 result;
        void main() { result = shade; }
        """;

    [StructLayout(LayoutKind.Sequential)]
    private record struct MeshVertex(Vector3 Position, Vector4 Color);

    private const string VertexSource = """
        #version 330 core
        layout (location = 0) in vec3 position;
        uniform vec2 halfFrame;
        void main() { gl_Position = vec4(position.xy / halfFrame, -position.z / 100.0, 1.0); }
        """;

    private const string FragmentSource = """
        #version 330 core
        uniform vec4 color;
        out vec4 result;
        void main() { result = color; }
        """;

    private readonly GL _gl;
    private readonly uint _program, _vao, _vbo;
    private readonly uint _meshProgram, _meshVao, _meshVbo;
    private readonly int _meshHalfFrameLocation;
    private readonly int _halfFrameLocation, _colorLocation;

    public unsafe GlRenderer(GL gl)
    {
        _gl = gl;
        _program = CreateProgram(VertexSource, FragmentSource);
        _meshProgram = CreateProgram(MeshVertexSource, MeshFragmentSource);
        _meshHalfFrameLocation = gl.GetUniformLocation(_meshProgram, "halfFrame");

        _meshVao = gl.GenVertexArray();
        _meshVbo = gl.GenBuffer();
        gl.BindVertexArray(_meshVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _meshVbo);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false,
                               (uint)sizeof(MeshVertex), (void*)0);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false,
                               (uint)sizeof(MeshVertex), (void*)sizeof(Vector3));
        _halfFrameLocation = gl.GetUniformLocation(_program, "halfFrame");
        _colorLocation = gl.GetUniformLocation(_program, "color");

        _vao = gl.GenVertexArray();
        _vbo = gl.GenBuffer();
        gl.BindVertexArray(_vao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false,
                               (uint)sizeof(Vector3), (void*)0);
    }

    public CameraFrame Camera { get; set; } = new();

    public void Draw(IEnumerable<Mobject> mobjects, int width, int height)
    {
        if (width <= 0 || height <= 0) return; // minimised window

        var half = new Vector2(FrameHeight * width / height / 2, FrameHeight / 2);

        _gl.Viewport(0, 0, (uint)width, (uint)height);
        _gl.ClearColor(0.2f, 0.2f, 0.2f, 1);
        _gl.DepthMask(true);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.StencilBufferBit
                  | ClearBufferMask.DepthBufferBit);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.DepthFunc(DepthFunction.Lequal);
        var zoom = FrameHeight / Camera.Height;

        _gl.Disable(EnableCap.StencilTest);
        DrawSurfaces(mobjects, half);

        _gl.DepthMask(false); // surfaces hide paths, but paths do not hide each other
        _gl.Enable(EnableCap.StencilTest);
        _gl.UseProgram(_program);
        _gl.Uniform2(_halfFrameLocation, half.X, half.Y);
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);

        var shapes = new List<(VMobject Shape, List<List<Vector3>> Lines, bool Fixed, float Depth)>();

        foreach (var root in mobjects)
            foreach (var v in root.Family().OfType<VMobject>())
            {
                if (v is Surface) continue;
                var lines = Tessellator.Flatten(v);
                if (lines.Count == 0) continue;

                var isFixed = root.FixedInFrame || v.FixedInFrame;
                float depth = 0;
                var count = 0;
                if (!isFixed)
                    foreach (var line in lines)
                        for (var i = 0; i < line.Count; i++)
                        {
                            var p = Camera.Project(line[i]);
                            depth += p.Z;
                            count++;
                            line[i] = p with { Z = p.Z + LineLift };
                        }
                shapes.Add((v, lines, isFixed, count > 0 ? depth / count : 0));
            }

        // Painter's algorithm: far things first, fixed overlays last.
        foreach (var (v, lines, isFixed, _) in shapes.OrderBy(s => s.Fixed).ThenBy(s => s.Depth))
        {
            if (v.FillOpacity > 0)
                Paint(Tessellator.Fill(lines), evenOdd: true,
                      v.FillColor with { A = v.FillColor.A * v.FillOpacity }, half, useDepth: !isFixed);

            if (v.StrokeWidth > 0)
                Paint(Tessellator.Stroke(lines, v.StrokeWidth * StrokeUnit * (isFixed ? 1 : zoom)),
                      evenOdd: false, v.StrokeColor, half, useDepth: !isFixed);
        }
    }

    private void DrawSurfaces(IEnumerable<Mobject> mobjects, Vector2 half)
    {
        _gl.UseProgram(_meshProgram);
        _gl.Uniform2(_meshHalfFrameLocation, half.X, half.Y);
        _gl.BindVertexArray(_meshVao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _meshVbo);

        var surfaces =
            from root in mobjects
            from surface in root.Family().OfType<Surface>()
            where surface.FillOpacity > 0
            orderby surface.FillOpacity < 1 // solid ones first
            select (surface, isFixed: root.FixedInFrame || surface.FixedInFrame);

        foreach (var (surface, isFixed) in surfaces)
        {
            var color = surface.FillColor with { A = surface.FillColor.A * surface.FillOpacity };
            var vertices = new MeshVertex[surface.Points.Count];
            for (var i = 0; i < vertices.Length; i++)
            {
                var point = surface.Points[i];
                var normal = surface.Normal(i);
                if (!isFixed) (point, normal) = (Camera.Project(point), Camera.ToView(normal));
                var lit = Surface.Shade(normal, color);
                vertices[i] = new(point, new Vector4(lit.R, lit.G, lit.B, lit.A));
            }

            var triangles = surface.Triangles();
            var opaque = color.A >= 1;
            if (!opaque) // blend from far to near
                triangles = triangles.OrderBy(t => vertices[t.A].Position.Z
                    + vertices[t.B].Position.Z + vertices[t.C].Position.Z);

            var data = triangles
                .SelectMany(t => new[] { vertices[t.A], vertices[t.B], vertices[t.C] })
                .ToArray();

            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthMask(opaque);
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (ReadOnlySpan<MeshVertex>)data,
                           BufferUsageARB.StreamDraw);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)data.Length);
        }
    }

    /// <summary>
    /// Stencil then cover: mark the shape, then colour each marked pixel once,
    /// so overlapping triangles never blend twice.
    /// </summary>
    private void Paint(List<Vector3> triangles, bool evenOdd, Rgba color, Vector2 half, bool useDepth)
    {
        if (triangles.Count == 0) return;

        // Only the marking pass is depth tested, so hidden parts are never marked.
        if (useDepth) _gl.Enable(EnableCap.DepthTest);
        else _gl.Disable(EnableCap.DepthTest);

        _gl.ColorMask(false, false, false, false);
        _gl.StencilFunc(StencilFunction.Always, 1, 0xFF);
        _gl.StencilOp(StencilOp.Keep, StencilOp.Keep, evenOdd ? StencilOp.Invert : StencilOp.Replace);
        Submit(triangles);

        _gl.ColorMask(true, true, true, true);
        _gl.Disable(EnableCap.DepthTest);
        _gl.StencilFunc(StencilFunction.Notequal, 0, 0xFF);
        _gl.StencilOp(StencilOp.Zero, StencilOp.Zero, StencilOp.Zero);
        _gl.Uniform4(_colorLocation, color.R, color.G, color.B, color.A);

        Vector3 a = new(-half.X, -half.Y, 0), b = new(half.X, -half.Y, 0);
        Vector3 c = new(half.X, half.Y, 0), d = new(-half.X, half.Y, 0);
        Submit([a, b, c, a, c, d]);
    }

    private void Submit(List<Vector3> vertices)
    {
        ReadOnlySpan<Vector3> data = CollectionsMarshal.AsSpan(vertices);
        _gl.BufferData(BufferTargetARB.ArrayBuffer, data, BufferUsageARB.StreamDraw);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)vertices.Count);
    }

    private uint CreateProgram(string vertexSource, string fragmentSource)
    {
        var vertex = Compile(ShaderType.VertexShader, vertexSource);
        var fragment = Compile(ShaderType.FragmentShader, fragmentSource);
        var program = _gl.CreateProgram();
        _gl.AttachShader(program, vertex);
        _gl.AttachShader(program, fragment);
        _gl.LinkProgram(program);
        _gl.GetProgram(program, ProgramPropertyARB.LinkStatus, out var ok);
        if (ok == 0) throw new InvalidOperationException(_gl.GetProgramInfoLog(program));
        _gl.DeleteShader(vertex);
        _gl.DeleteShader(fragment);
        return program;
    }

    private uint Compile(ShaderType type, string source)
    {
        var shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);
        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out var ok);
        if (ok == 0) throw new InvalidOperationException(_gl.GetShaderInfoLog(shader));
        return shader;
    }

    public void Dispose()
    {
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteProgram(_program);
        _gl.DeleteBuffer(_meshVbo);
        _gl.DeleteVertexArray(_meshVao);
        _gl.DeleteProgram(_meshProgram);
    }
}
