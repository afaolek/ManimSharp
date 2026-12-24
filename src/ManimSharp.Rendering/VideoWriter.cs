using System.Diagnostics;
using ManimSharp.Core;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace ManimSharp.Rendering;

/// <summary>Renders a scene off screen and pipes the frames to FFmpeg.</summary>
public sealed class VideoWriter : IFrameSink
{
    private readonly GL _gl;
    private readonly GlRenderer _renderer;
    private readonly Stream _output;
    private readonly int _width, _height;
    private readonly uint _msaa, _resolved;
    private readonly byte[] _pixels;

    private VideoWriter(GL gl, GlRenderer renderer, Stream output, int width, int height)
    {
        (_gl, _renderer, _output, _width, _height) = (gl, renderer, output, width, height);
        _pixels = new byte[width * height * 4];
        _msaa = CreateFramebuffer(samples: 4, withStencil: true);
        _resolved = CreateFramebuffer(samples: 0, withStencil: false);
    }

    public static void Write(Scene scene, string path, int width = 1920, int height = 1080, int fps = 30)
    {
        // A hidden window is the simplest way to get an OpenGL context.
        var options = WindowOptions.Default with { IsVisible = false, API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(4, 0)), Size = new Vector2D<int>(64, 64) };
        using var window = Window.Create(options);
        window.Initialize();

        using var gl = GL.GetApi(window);
        using var renderer = new GlRenderer(gl);
        using var ffmpeg = StartFfmpeg(path, width, height, fps);

        var writer = new VideoWriter(gl, renderer, ffmpeg.StandardInput.BaseStream, width, height);
        scene.Run(writer, fps);

        ffmpeg.StandardInput.Close();
        ffmpeg.WaitForExit();
        if (ffmpeg.ExitCode != 0)
            throw new InvalidOperationException($"FFmpeg failed with exit code {ffmpeg.ExitCode}.");
        // Closing the window's context frees the framebuffers.
    }

    public void UseCamera(CameraFrame camera) => _renderer.Camera = camera;

    public unsafe void Emit(IReadOnlyList<Mobject> mobjects)
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _msaa);
        _renderer.Draw(mobjects, _width, _height);

        // Resolve the anti-aliased image, then read it back.
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _msaa);
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _resolved);
        _gl.BlitFramebuffer(0, 0, _width, _height, 0, 0, _width, _height,
                            ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _resolved);
        fixed (byte* p = _pixels)
            _gl.ReadPixels(0, 0, (uint)_width, (uint)_height, PixelFormat.Rgba, PixelType.UnsignedByte, p);

        _output.Write(_pixels);
    }

    private uint CreateFramebuffer(uint samples, bool withStencil)
    {
        var framebuffer = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, framebuffer);
        Attach(InternalFormat.Rgba8, FramebufferAttachment.ColorAttachment0, samples);
        if (withStencil)
            Attach(InternalFormat.Depth24Stencil8, FramebufferAttachment.DepthStencilAttachment, samples);

        if (_gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != GLEnum.FramebufferComplete)
            throw new InvalidOperationException("Could not create the off-screen framebuffer.");
        return framebuffer;
    }

    private void Attach(InternalFormat format, FramebufferAttachment slot, uint samples)
    {
        var buffer = _gl.GenRenderbuffer();
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, buffer);
        _gl.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, samples, format,
                                           (uint)_width, (uint)_height);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, slot,
                                    RenderbufferTarget.Renderbuffer, buffer);
    }

    private static Process StartFfmpeg(string path, int width, int height, int fps)
    {
        var info = new ProcessStartInfo("ffmpeg") { RedirectStandardInput = true, UseShellExecute = false };
        string[] args =
        [
            "-y", "-loglevel", "error",
            "-f", "rawvideo", "-pix_fmt", "rgba", "-s", $"{width}x{height}", "-r", $"{fps}", "-i", "-",
            "-vf", "vflip", // OpenGL rows run bottom to top
            "-c:v", "libx264", "-crf", "18", "-pix_fmt", "yuv420p",
            path
        ];
        foreach (var a in args) info.ArgumentList.Add(a);
        return Process.Start(info) ?? throw new InvalidOperationException("Could not start FFmpeg.");
    }
}
