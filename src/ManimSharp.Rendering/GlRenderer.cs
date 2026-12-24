using System.Numerics;
using System.Runtime.InteropServices;
using ManimSharp.Core;
using Silk.NET.OpenGL;

namespace ManimSharp.Rendering;

/// <summary>Draws a scene. Curves are evaluated on the GPU, so they stay smooth at any zoom.</summary>
public sealed class GlRenderer : IDisposable
{
    public const float FrameHeight = 8;
    private const float StrokeUnit = 0.01f;
    private const float LineLift = 0.03f; // keeps lines lying on a surface visible

    [StructLayout(LayoutKind.Sequential)]
    private record struct MeshVertex(Vector3 Position, Vector4 Color);

    private readonly record struct Mesh(uint Array, uint Buffer);

    private readonly GL _gl;
    private readonly uint _fill, _stroke, _surface, _image;
    private readonly Mesh _imageMesh;
    private readonly Dictionary<byte[], uint> _textures = [];
    private readonly Mesh _fillMesh, _strokeMesh, _surfaceMesh;

    public CameraFrame Camera { get; set; } = new();

    public GlRenderer(GL gl)
    {
        _gl = gl;
        _fill = CreateProgram(Shaders.FillVertex, Shaders.FillFragment);
        _stroke = CreateProgram(Shaders.StrokeVertex, Shaders.StrokeFragment);
        _surface = CreateProgram(Shaders.MeshVertex, Shaders.MeshFragment);

        _fillMesh = CreateMesh<FillVertex>(3, 2);
        _strokeMesh = CreateMesh<StrokeVertex>(2, 2, 2, 2, 3, 2, 4, 4);
        _surfaceMesh = CreateMesh<MeshVertex>(3, 4);
        _image = CreateProgram(Shaders.ImageVertex, Shaders.ImageFragment);
        _imageMesh = CreateMesh<FillVertex>(3, 2);
    }

    public void Draw(IEnumerable<Mobject> mobjects, int width, int height)
    {
        if (width <= 0 || height <= 0) return; // minimised window

        var half = new Vector2(FrameHeight * width / height / 2, FrameHeight / 2);
        var zoom = FrameHeight / Camera.Height;

        _gl.Viewport(0, 0, (uint)width, (uint)height);
        _gl.ClearColor(0.2f, 0.2f, 0.2f, 1);
        _gl.DepthMask(true);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.StencilBufferBit
                  | ClearBufferMask.DepthBufferBit);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.DepthFunc(DepthFunction.Lequal);

        foreach (var program in (ReadOnlySpan<uint>)[_fill, _stroke, _surface, _image])
        {
            _gl.UseProgram(program);
            _gl.Uniform2(_gl.GetUniformLocation(program, "halfFrame"), half.X, half.Y);
        }

        _gl.Disable(EnableCap.StencilTest);
        DrawSurfaces(mobjects);

        _gl.DepthMask(false); // surfaces hide paths, but paths do not hide each other
        _gl.Enable(EnableCap.StencilTest);

        var shapes = new List<(VMobject Shape, List<List<Vector3>> Paths, bool Fixed, float Depth, float Opacity, int Z)>();

        foreach (var (v, isFixed, anchor, opacity, z) in Walk(mobjects, false, null, 1, 0))
        {
            if (v is Surface || v.Points.Count == 0 || opacity <= 0) continue;
            var paths = v is ImageMobject ? [[.. v.Points]] : v.Subpaths(); // copies, so projecting them is safe
            float depth = 0;
            var count = 0;
            if (!isFixed)
                foreach (var path in paths)
                    for (var i = 0; i < path.Count; i++)
                    {
                        Vector3 p;
                        if (anchor is { } centre)
                        {
                            // Project only the anchor; keep the shape flat to the screen.
                            var at = Camera.Project(centre);
                            var offset = (path[i] - centre) * zoom;
                            p = new(at.X + offset.X, at.Y + offset.Y, at.Z);
                        }
                        else p = Camera.Project(path[i]);
                        depth += p.Z;
                        count++;
                        path[i] = p with { Z = p.Z + LineLift };
                    }
            shapes.Add((v, paths, isFixed, count > 0 ? depth / count : 0, opacity, z));
        }

        // Painter's algorithm: far things first, fixed overlays last.
        foreach (var (v, paths, isFixed, _, opacity, _) in
                 shapes.OrderBy(s => s.Fixed).ThenBy(s => s.Z).ThenBy(s => s.Depth))
        {
            if (v is ImageMobject image)
            {
                DrawImage(image, paths[0], !isFixed, opacity);
                continue;
            }

            if (v.StrokeBehind) DrawStroke(v, paths, isFixed, zoom, opacity);
            DrawFill(v, paths, isFixed, opacity);
            if (!v.StrokeBehind) DrawStroke(v, paths, isFixed, zoom, opacity);
        }
    }

    private void DrawFill(VMobject v, List<List<Vector3>> paths, bool isFixed, float opacity)
    {
        var alpha = v.FillOpacity * opacity;
        if (alpha <= 0) return;

        Mark(!isFixed, StencilOp.Invert);
        _gl.UseProgram(_fill);
        Submit(_fillMesh, CurveGeometry.Fill(paths));
        SetPaint(v, paths, alpha);
        Cover(CurveGeometry.Cover(paths, 0));
    }

    private void DrawStroke(VMobject v, List<List<Vector3>> paths, bool isFixed, float zoom, float opacity)
    {
        var widest = v.StrokeWidths.Max();
        if (widest <= 0) return;

        var scale = StrokeUnit * (isFixed ? 1 : zoom);
        var vertices = CurveGeometry.Stroke(paths, v.StrokeColors, v.StrokeWidths, scale, opacity);
        if (vertices.Length == 0) return;

        // Colour each sample once, however many pieces overlap it.
        if (isFixed) _gl.Disable(EnableCap.DepthTest);
        else _gl.Enable(EnableCap.DepthTest);
        _gl.ColorMask(true, true, true, true);
        _gl.StencilFunc(StencilFunction.Notequal, 1, 0xFF);
        _gl.StencilOp(StencilOp.Keep, StencilOp.Keep, StencilOp.Replace);
        _gl.UseProgram(_stroke);
        Submit(_strokeMesh, vertices);

        // Then clear the stencil ready for the next shape.
        _gl.ColorMask(false, false, false, false);
        _gl.Disable(EnableCap.DepthTest);
        _gl.StencilFunc(StencilFunction.Always, 0, 0xFF);
        _gl.StencilOp(StencilOp.Zero, StencilOp.Zero, StencilOp.Zero);
        _gl.UseProgram(_fill);
        Submit(_fillMesh, CurveGeometry.Cover(paths, widest * scale / 2));
        _gl.ColorMask(true, true, true, true);
    }

    private void SetPaint(VMobject v, List<List<Vector3>> paths, float alpha)
    {
        var colors = v.FillColors;
        var axis = new Vector2(v.GradientDirection.X, v.GradientDirection.Y);
        axis = axis.LengthSquared() > 1e-9f ? Vector2.Normalize(axis) : Vector2.UnitX;
        var (low, high) = (float.MaxValue, float.MinValue);
        foreach (var p in paths.SelectMany(path => path))
        {
            var d = Vector2.Dot(new(p.X, p.Y), axis);
            (low, high) = (MathF.Min(low, d), MathF.Max(high, d));
        }

        _gl.UseProgram(_fill);
        _gl.Uniform1(_gl.GetUniformLocation(_fill, "count"), colors.Count);
        _gl.Uniform2(_gl.GetUniformLocation(_fill, "axis"), axis.X, axis.Y);
        _gl.Uniform2(_gl.GetUniformLocation(_fill, "extent"), low, high);
        for (var i = 0; i < colors.Count; i++)
        {
            var c = colors[i];
            _gl.Uniform4(_gl.GetUniformLocation(_fill, $"stops[{i}]"), c.R, c.G, c.B, c.A * alpha);
        }
    }

    /// <summary>Every VMobject, with the flags it inherits from its parents.</summary>
    private static IEnumerable<(VMobject Shape, bool Fixed, Vector3? Anchor, float Opacity, int Z)> Walk(
        IEnumerable<Mobject> mobjects, bool isFixed, Vector3? anchor, float opacity, int z)
    {
        foreach (var m in mobjects)
        {
            var fixedHere = isFixed || m.FixedInFrame;
            var anchorHere = anchor ?? (m.FacesCamera ? (Vector3?)m.Center : null);
            var opacityHere = opacity * m.Opacity;
            var zHere = z + m.ZIndex;
            if (m is VMobject v) yield return (v, fixedHere, anchorHere, opacityHere, zHere);
            foreach (var child in Walk(m.Submobjects, fixedHere, anchorHere, opacityHere, zHere))
                yield return child;
        }
    }

    private unsafe void DrawImage(ImageMobject image, List<Vector3> corners, bool useDepth, float opacity)
    {
        if (!_textures.TryGetValue(image.Pixels, out var texture))
        {
            texture = _textures[image.Pixels] = _gl.GenTexture();
            _gl.BindTexture(TextureTarget.Texture2D, texture);
            fixed (byte* p = image.Pixels)
                _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)image.PixelWidth,
                               (uint)image.PixelHeight, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
                             (int)TextureMinFilter.LinearMipmapLinear);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS,
                             (int)TextureWrapMode.ClampToEdge);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT,
                             (int)TextureWrapMode.ClampToEdge);
            _gl.GenerateMipmap(TextureTarget.Texture2D);
        }

        if (useDepth) _gl.Enable(EnableCap.DepthTest);
        else _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.StencilTest);
        _gl.ColorMask(true, true, true, true);
        _gl.UseProgram(_image);
        _gl.Uniform1(_gl.GetUniformLocation(_image, "opacity"), image.FillOpacity * opacity);
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, texture);

        // Corners run top left, top right, bottom right, bottom left.
        FillVertex At(int k, float u, float v) => new(corners[k], new(u, v));
        Submit(_imageMesh, new[] { At(0, 0, 0), At(1, 1, 0), At(2, 1, 1),
                                   At(0, 0, 0), At(2, 1, 1), At(3, 0, 1) });
        _gl.Enable(EnableCap.StencilTest);
    }

    /// <summary>First pass: record the covered samples in the stencil, drawing no colour.</summary>
    private void Mark(bool useDepth, StencilOp onPass)
    {
        if (useDepth) _gl.Enable(EnableCap.DepthTest);
        else _gl.Disable(EnableCap.DepthTest);

        _gl.ColorMask(false, false, false, false);
        _gl.StencilFunc(StencilFunction.Always, 1, 0xFF);
        _gl.StencilOp(StencilOp.Keep, StencilOp.Keep, onPass);
    }

    /// <summary>Second pass: paint each marked sample once and reset the stencil.</summary>
    private void Cover(FillVertex[] box)
    {
        _gl.ColorMask(true, true, true, true);
        _gl.Disable(EnableCap.DepthTest);
        _gl.StencilFunc(StencilFunction.Notequal, 0, 0xFF);
        _gl.StencilOp(StencilOp.Zero, StencilOp.Zero, StencilOp.Zero);
        _gl.UseProgram(_fill);
        Submit(_fillMesh, box);
    }

    private void DrawSurfaces(IEnumerable<Mobject> mobjects)
    {
        var surfaces =
            from item in Walk(mobjects, false, null, 1, 0)
            where item.Shape is Surface && item.Shape.FillOpacity * item.Opacity > 0
            let surface = (Surface)item.Shape
            orderby surface.FillOpacity * item.Opacity < 1 // solid ones first
            select (surface, isFixed: item.Fixed, opacity: item.Opacity);

        _gl.UseProgram(_surface);
        foreach (var (surface, isFixed, opacity) in surfaces)
        {
            var color = surface.FillColor with { A = surface.FillColor.A * surface.FillOpacity * opacity };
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

            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthMask(opaque);
            Submit(_surfaceMesh, triangles
                .SelectMany(t => new[] { vertices[t.A], vertices[t.B], vertices[t.C] })
                .ToArray());
        }
    }

    private unsafe Mesh CreateMesh<T>(params ReadOnlySpan<int> sizes) where T : unmanaged
    {
        var mesh = new Mesh(_gl.GenVertexArray(), _gl.GenBuffer());
        _gl.BindVertexArray(mesh.Array);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, mesh.Buffer);

        var offset = 0;
        for (var i = 0; i < sizes.Length; i++)
        {
            _gl.EnableVertexAttribArray((uint)i);
            _gl.VertexAttribPointer((uint)i, sizes[i], VertexAttribPointerType.Float, false,
                                    (uint)sizeof(T), (void*)(offset * sizeof(float)));
            offset += sizes[i];
        }
        return mesh;
    }

    private void Submit<T>(Mesh mesh, T[] vertices) where T : unmanaged
    {
        if (vertices.Length == 0) return;
        _gl.BindVertexArray(mesh.Array);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, mesh.Buffer);
        _gl.BufferData(BufferTargetARB.ArrayBuffer, (ReadOnlySpan<T>)vertices, BufferUsageARB.StreamDraw);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)vertices.Length);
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
        foreach (var mesh in (ReadOnlySpan<Mesh>)[_fillMesh, _strokeMesh, _surfaceMesh])
        {
            _gl.DeleteBuffer(mesh.Buffer);
            _gl.DeleteVertexArray(mesh.Array);
        }
        _gl.DeleteProgram(_fill);
        _gl.DeleteProgram(_stroke);
        _gl.DeleteProgram(_surface);
        _gl.DeleteProgram(_image);
        _gl.DeleteBuffer(_imageMesh.Buffer);
        _gl.DeleteVertexArray(_imageMesh.Array);
        foreach (var texture in _textures.Values) _gl.DeleteTexture(texture);
    }
}
