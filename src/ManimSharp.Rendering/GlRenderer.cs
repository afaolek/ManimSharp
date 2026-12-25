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
    private record struct MeshVertex(Vector3 Position, Vector4 Color, Vector2 Light, Vector2 Uv);

    [StructLayout(LayoutKind.Sequential)]
    private record struct DotVertex(Vector3 Position, Vector2 Corner, Vector4 Color, float Glow);

    private readonly record struct Mesh(uint Array, uint Buffer);

    private readonly record struct Item(VMobject Shape, List<List<Vector3>> Paths, bool Fixed, float Depth,
        float Opacity, int Z);

    private readonly record struct Pane(float Depth, ImageMobject? Texture, MeshVertex A, MeshVertex B, MeshVertex C);

    private readonly Dictionary<string, uint> _custom = [];
    private Vector2 _half;

    private readonly GL _gl;
    private readonly uint _fill, _stroke, _surface, _image, _dot;
    private readonly Mesh _imageMesh;
    private readonly Dictionary<object, (uint Id, int Version)> _textures = [];
    private readonly Mesh _fillMesh, _strokeMesh, _surfaceMesh;

    private readonly Mesh _dotMesh;
    private readonly List<StrokeVertex> _batch = [];
    private bool _batchFixed;

    public CameraFrame Camera { get; set; } = new();

    public GlRenderer(GL gl)
    {
        _gl = gl;
        _fill = CreateProgram(Shaders.FillVertex, Shaders.FillFragment);
        _stroke = CreateProgram(Shaders.StrokeVertex, Shaders.StrokeFragment);
        _surface = CreateProgram(Shaders.MeshVertex, Shaders.MeshFragment);

        _fillMesh = CreateMesh<FillVertex>(3, 2);
        _strokeMesh = CreateMesh<StrokeVertex>(2, 2, 2, 2, 3, 2, 4, 4);
        _surfaceMesh = CreateMesh<MeshVertex>(3, 4, 2, 2);
        _dot = CreateProgram(Shaders.DotVertex, Shaders.DotFragment);
        _dotMesh = CreateMesh<DotVertex>(3, 2, 4, 1);
        _image = CreateProgram(Shaders.ImageVertex, Shaders.ImageFragment);
        _imageMesh = CreateMesh<FillVertex>(3, 2);
    }

    public void Draw(IEnumerable<Mobject> mobjects, int width, int height)
    {
        if (width <= 0 || height <= 0) return; // minimised window

        var half = new Vector2(FrameHeight * width / height / 2, FrameHeight / 2);
        var zoom = FrameHeight / Camera.Height;
        _half = half;

        _gl.Viewport(0, 0, (uint)width, (uint)height);
        _gl.ClearColor(0.2f, 0.2f, 0.2f, 1);
        _gl.DepthMask(true);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.StencilBufferBit
                  | ClearBufferMask.DepthBufferBit);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.DepthFunc(DepthFunction.Lequal);

        foreach (var program in (ReadOnlySpan<uint>)[_fill, _stroke, _surface, _image, _dot])
        {
            _gl.UseProgram(program);
            _gl.Uniform2(_gl.GetUniformLocation(program, "halfFrame"), half.X, half.Y);
        }

        _gl.Disable(EnableCap.StencilTest);
        var glass = DrawSurfaces(mobjects);

        _gl.DepthMask(false); // surfaces hide paths, but paths do not hide each other
        _gl.Enable(EnableCap.StencilTest);

        var shapes = new List<Item>();

        foreach (var (v, isFixed, anchor, opacity, z) in Walk(mobjects, false, null, 1, 0))
        {
            if (v is Surface || v.Points.Count == 0 || opacity <= 0) continue;
            var paths = v is ImageMobject or DotCloud or ShaderMobject ? [[.. v.Points]] : v.Subpaths(); // copies, so projecting them is safe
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
            shapes.Add(new(v, paths, isFixed, count > 0 ? depth / count : 0, opacity, z));
        }

        // Painter's algorithm: far things first, fixed overlays last.
        var ordered = shapes.OrderBy(s => s.Fixed).ThenBy(s => s.Z).ThenBy(s => s.Depth).ToList();
        var world = ordered.TakeWhile(s => !s.Fixed).ToList();
        DrawShapes(world, zoom);
        if (glass.Count > 0)
        {
            WriteDepth(world, zoom); // so that see-through surfaces tint only what is behind them
            DrawGlass(glass);
        }
        DrawShapes(ordered.Skip(world.Count), zoom);
    }

    private void DrawShapes(IEnumerable<Item> items, float zoom)
    {
        foreach (var (v, paths, isFixed, _, opacity, _) in items)
        {
            if (v is ImageMobject or DotCloud or ShaderMobject)
            {
                Flush();
                if (v is ImageMobject image) DrawImage(image, paths[0], !isFixed, opacity);
                else if (v is ShaderMobject custom) DrawCustom(custom, paths[0], !isFixed, opacity);
                else DrawDots((DotCloud)v, paths[0], isFixed, zoom, opacity);
                continue;
            }

            // Opaque outlines look the same however they overlap, so many can share one draw call.
            if (Batchable(v, opacity))
            {
                if (_batch.Count > 0 && (_batchFixed != isFixed || _batch.Count > 60000)) Flush();
                _batchFixed = isFixed;
                _batch.AddRange(CurveGeometry.Stroke(paths, v.StrokeColors, v.StrokeWidths,
                    StrokeUnit * (isFixed ? 1 : zoom), opacity));
                continue;
            }

            Flush();
            if (v.StrokeBehind) DrawStroke(v, paths, isFixed, zoom, opacity);
            DrawFill(v, paths, isFixed, opacity);
            if (!v.StrokeBehind) DrawStroke(v, paths, isFixed, zoom, opacity);
        }
        Flush();
    }

    /// <summary>Records how near the drawn shapes are, without changing any colour.</summary>
    private void WriteDepth(List<Item> items, float zoom)
    {
        _gl.DepthMask(true);
        foreach (var (v, paths, _, _, opacity, _) in items)
        {
            if (opacity <= 0.05f) continue;
            if (v is ImageMobject or ShaderMobject)
            {
                var corners = paths[0];
                FillVertex At(int k) => new(corners[k], new(0, 1));
                DepthState(StencilFunction.Always);
                _gl.Disable(EnableCap.StencilTest);
                _gl.UseProgram(_fill);
                Submit(_fillMesh, new[] { At(0), At(1), At(2), At(0), At(2), At(3) });
                _gl.Enable(EnableCap.StencilTest);
                continue;
            }
            if (v is DotCloud cloud)
            {
                DrawDots(cloud, paths[0], false, zoom, opacity, depthOnly: true);
                continue;
            }

            if (v.FillOpacity * opacity > 0.05f)
            {
                var triangles = CurveGeometry.Fill(paths);
                Mark(false, StencilOp.Invert);
                _gl.DepthMask(false);
                _gl.UseProgram(_fill);
                Submit(_fillMesh, triangles);
                DepthState(StencilFunction.Notequal);
                Submit(_fillMesh, triangles);
            }
            if (v.StrokeWidths.Max() > 0 && v.StrokeColors.Max(c => c.A) * opacity > 0.05f)
            {
                DepthState(StencilFunction.Always);
                _gl.UseProgram(_stroke);
                Submit(_strokeMesh, CurveGeometry.Stroke(paths, v.StrokeColors, v.StrokeWidths, StrokeUnit * zoom, opacity));
            }
        }
        _gl.DepthMask(false);
        _gl.ColorMask(true, true, true, true);
    }

    private void DepthState(StencilFunction function)
    {
        _gl.ColorMask(false, false, false, false);
        _gl.DepthMask(true);
        _gl.Enable(EnableCap.DepthTest);
        _gl.StencilFunc(function, 0, 0xFF);
        _gl.StencilOp(StencilOp.Zero, StencilOp.Zero, StencilOp.Zero);
    }

    private void DrawCustom(ShaderMobject shape, List<Vector3> corners, bool useDepth, float opacity)
    {
        if (!_custom.TryGetValue(shape.Source, out var program))
            program = _custom[shape.Source] = CreateProgram(Shaders.ImageVertex, shape.FragmentSource);

        if (useDepth) _gl.Enable(EnableCap.DepthTest);
        else _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.StencilTest);
        _gl.ColorMask(true, true, true, true);
        _gl.UseProgram(program);
        _gl.Uniform2(_gl.GetUniformLocation(program, "halfFrame"), _half.X, _half.Y);
        _gl.Uniform1(_gl.GetUniformLocation(program, "opacity"), shape.FillOpacity * opacity);
        foreach (var (name, v) in shape.Uniforms)
        {
            var at = _gl.GetUniformLocation(program, name);
            if (v.Length == 1) _gl.Uniform1(at, v[0]);
            else if (v.Length == 2) _gl.Uniform2(at, v[0], v[1]);
            else if (v.Length == 3) _gl.Uniform3(at, v[0], v[1], v[2]);
            else _gl.Uniform4(at, v[0], v[1], v[2], v[3]);
        }

        float x = shape.LocalWidth / 2, y = shape.LocalHeight / 2;
        FillVertex At(int k, float u, float w) => new(corners[k], new(u, w));
        Submit(_imageMesh, new[] { At(0, -x, y), At(1, x, y), At(2, x, -y), At(0, -x, y), At(2, x, -y), At(3, -x, -y) });
        _gl.Enable(EnableCap.StencilTest);
    }

    private static bool Batchable(VMobject v, float opacity) =>
        v.FillOpacity * opacity <= 0 && opacity >= 1 && v.StrokeColors.All(c => c.A >= 1);

    private void Flush()
    {
        if (_batch.Count == 0) return;
        if (_batchFixed) _gl.Disable(EnableCap.DepthTest);
        else _gl.Enable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.StencilTest);
        _gl.ColorMask(true, true, true, true);
        _gl.UseProgram(_stroke);
        Submit(_strokeMesh, _batch.ToArray());
        _batch.Clear();
        _gl.Enable(EnableCap.StencilTest);
    }

    private void DrawDots(DotCloud cloud, List<Vector3> centres, bool isFixed, float zoom, float opacity,
        bool depthOnly = false)
    {
        var radius = cloud.Radius * (isFixed ? 1 : zoom);
        var (first, last) = ((int)MathF.Round(cloud.From * centres.Count), (int)MathF.Round(cloud.To * centres.Count));
        var vertices = new List<DotVertex>();
        for (var i = first; i < last; i++)
        {
            var c = Gradient.At(cloud.FillColors, centres.Count == 1 ? 0 : (float)i / (centres.Count - 1));
            var color = new Vector4(c.R, c.G, c.B, c.A * opacity);
            foreach (var corner in (ReadOnlySpan<Vector2>)
                     [new(-1, -1), new(1, -1), new(1, 1), new(-1, -1), new(1, 1), new(-1, 1)])
                vertices.Add(new(centres[i] + new Vector3(corner * radius, 0), corner, color, cloud.Glow));
        }

        if (isFixed) _gl.Disable(EnableCap.DepthTest);
        else _gl.Enable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.StencilTest);
        if (depthOnly) DepthState(StencilFunction.Always);
        else _gl.ColorMask(true, true, true, true);
        _gl.UseProgram(_dot);
        Submit(_dotMesh, vertices.ToArray());
        _gl.Enable(EnableCap.StencilTest);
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
        var texture = Texture(image);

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

    // A video keeps one texture and refills it when its frame changes.
    private unsafe uint Texture(ImageMobject image)
    {
        var known = _textures.TryGetValue(image.TextureKey, out var texture);
        if (known && texture.Version == image.Version) return texture.Id;

        var id = known ? texture.Id : _gl.GenTexture();
        _textures[image.TextureKey] = (id, image.Version);
        _gl.BindTexture(TextureTarget.Texture2D, id);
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
        return id;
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

    private List<Pane> DrawSurfaces(IEnumerable<Mobject> mobjects)
    {
        var light = Vector3.Normalize(Camera.LightDirection);
        var opaque = new List<(ImageMobject? Texture, MeshVertex[] Corners)>();
        var clear = new List<Pane>();

        foreach (var (shape, isFixed, _, opacity, _) in Walk(mobjects, false, null, 1, 0))
        {
            if (shape is not Surface surface || surface.FillOpacity * opacity <= 0) continue;
            var texture = surface.Texture;
            var alpha = surface.FillOpacity * opacity;
            var normals = surface.Normals();
            var vertices = new MeshVertex[surface.Points.Count];
            var solid = true;
            for (var i = 0; i < vertices.Length; i++)
            {
                var point = surface.Points[i];
                var normal = normals[i];
                if (!isFixed) (point, normal) = (Camera.Project(point), Camera.ToView(normal));
                var (diffuse, shine) = surface.Material.Light(normal, light);
                var c = texture is null ? surface.VertexColors?[i] ?? surface.FillColor : Rgba.White;
                solid &= c.A * alpha >= 1;
                vertices[i] = new(point, new Vector4(c.R, c.G, c.B, c.A * alpha), new(diffuse, shine),
                                  surface.Uv(i));
            }

            if (solid)
                opaque.Add((texture, surface.Triangles()
                    .SelectMany(t => new[] { vertices[t.A], vertices[t.B], vertices[t.C] }).ToArray()));
            else
                foreach (var (a, b, c) in surface.Triangles())
                    clear.Add(new(vertices[a].Position.Z + vertices[b].Position.Z + vertices[c].Position.Z,
                                  texture, vertices[a], vertices[b], vertices[c]));
        }

        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthMask(true);
        foreach (var (texture, corners) in opaque) DrawMesh(texture, corners);

        return clear;
    }

    /// <summary>All see-through triangles of all surfaces, from far to near.</summary>
    private void DrawGlass(List<Pane> clear)
    {
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthMask(false);
        _gl.Disable(EnableCap.StencilTest);
        _gl.ColorMask(true, true, true, true);
        var run = new List<MeshVertex>();
        ImageMobject? current = null;
        foreach (var t in clear.OrderBy(t => t.Depth))
        {
            if (run.Count > 0 && !ReferenceEquals(current, t.Texture))
            {
                DrawMesh(current, run.ToArray());
                run.Clear();
            }
            current = t.Texture;
            run.AddRange([t.A, t.B, t.C]);
        }
        if (run.Count > 0) DrawMesh(current, run.ToArray());
        _gl.Enable(EnableCap.StencilTest);
    }

    private void DrawMesh(ImageMobject? texture, MeshVertex[] vertices)
    {
        _gl.UseProgram(_surface);
        _gl.Uniform1(_gl.GetUniformLocation(_surface, "textured"), texture is null ? 0 : 1);
        if (texture is not null)
        {
            _gl.ActiveTexture(TextureUnit.Texture0);
            var id = Texture(texture);
            _gl.BindTexture(TextureTarget.Texture2D, id);
        }
        Submit(_surfaceMesh, vertices);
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
        foreach (var program in _custom.Values) _gl.DeleteProgram(program);
        _gl.DeleteProgram(_dot);
        _gl.DeleteBuffer(_dotMesh.Buffer);
        _gl.DeleteVertexArray(_dotMesh.Array);
        _gl.DeleteBuffer(_imageMesh.Buffer);
        _gl.DeleteVertexArray(_imageMesh.Array);
        foreach (var (id, _) in _textures.Values) _gl.DeleteTexture(id);
    }
}
