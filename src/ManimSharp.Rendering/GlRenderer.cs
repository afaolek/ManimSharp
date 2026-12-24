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
        _strokeMesh = CreateMesh<StrokeVertex>(2, 2, 2, 2, 3);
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

        var shapes = new List<(VMobject Shape, List<List<Vector3>> Paths, bool Fixed, float Depth)>();

        foreach (var (v, isFixed, anchor) in Walk(mobjects, false, null))
        {
            if (v is Surface || v.Points.Count == 0) continue;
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
            shapes.Add((v, paths, isFixed, count > 0 ? depth / count : 0));
        }

        // Painter's algorithm: far things first, fixed overlays last.
        foreach (var (v, paths, isFixed, _) in shapes.OrderBy(s => s.Fixed).ThenBy(s => s.Depth))
        {
            if (v is ImageMobject image)
            {
                DrawImage(image, paths[0], !isFixed);
                continue;
            }

            if (v.FillOpacity > 0)
            {
                Mark(!isFixed, StencilOp.Invert);
                _gl.UseProgram(_fill);
                Submit(_fillMesh, CurveGeometry.Fill(paths));
                Cover(CurveGeometry.Cover(paths, 0),
                      v.FillColor with { A = v.FillColor.A * v.FillOpacity });
            }

            if (v.StrokeWidth > 0)
            {
                var radius = v.StrokeWidth * StrokeUnit * (isFixed ? 1 : zoom) / 2;
                Mark(!isFixed, StencilOp.Replace);
                _gl.UseProgram(_stroke);
                _gl.Uniform1(_gl.GetUniformLocation(_stroke, "radius"), radius);
                Submit(_strokeMesh, CurveGeometry.Stroke(paths, radius));
                Cover(CurveGeometry.Cover(paths, radius), v.StrokeColor);
            }
        }
    }

    /// <summary>Every VMobject, with the flags it inherits from its parents.</summary>
    private static IEnumerable<(VMobject Shape, bool Fixed, Vector3? Anchor)> Walk(
        IEnumerable<Mobject> mobjects, bool isFixed, Vector3? anchor)
    {
        foreach (var m in mobjects)
        {
            var fixedHere = isFixed || m.FixedInFrame;
            var anchorHere = anchor ?? (m.FacesCamera ? (Vector3?)m.Center : null);
            if (m is VMobject v) yield return (v, fixedHere, anchorHere);
            foreach (var child in Walk(m.Submobjects, fixedHere, anchorHere))
                yield return child;
        }
    }

    private unsafe void DrawImage(ImageMobject image, List<Vector3> corners, bool useDepth)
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
        _gl.Uniform1(_gl.GetUniformLocation(_image, "opacity"), image.FillOpacity);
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

    /// <summary>Second pass: colour each marked sample once and reset the stencil.</summary>
    private void Cover(FillVertex[] box, Rgba color)
    {
        _gl.ColorMask(true, true, true, true);
        _gl.Disable(EnableCap.DepthTest);
        _gl.StencilFunc(StencilFunction.Notequal, 0, 0xFF);
        _gl.StencilOp(StencilOp.Zero, StencilOp.Zero, StencilOp.Zero);
        _gl.UseProgram(_fill);
        _gl.Uniform4(_gl.GetUniformLocation(_fill, "color"), color.R, color.G, color.B, color.A);
        Submit(_fillMesh, box);
    }

    private void DrawSurfaces(IEnumerable<Mobject> mobjects)
    {
        var surfaces =
            from root in mobjects
            from surface in root.Family().OfType<Surface>()
            where surface.FillOpacity > 0
            orderby surface.FillOpacity < 1 // solid ones first
            select (surface, isFixed: root.FixedInFrame || surface.FixedInFrame);

        _gl.UseProgram(_surface);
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
