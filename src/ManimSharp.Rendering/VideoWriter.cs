using System.Diagnostics;
using ManimSharp.Core;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace ManimSharp.Rendering;

/// <summary>
/// Renders a scene off screen with FFmpeg, one clip per Play or Wait. Clips that
/// have not changed since the last run are reused.
/// </summary>
public sealed class VideoWriter : IFrameSink
{
    private readonly GL _gl;
    private readonly GlRenderer _renderer;
    private readonly int _width, _height, _fps;
    private readonly uint _msaa, _resolved;
    private readonly byte[] _pixels;
    private readonly IReadOnlyDictionary<int, string> _hashes;
    private readonly string _cache;
    private Process? _ffmpeg;
    private string _clip = "";

    private VideoWriter(GL gl, GlRenderer renderer, int width, int height, int fps,
                        IReadOnlyDictionary<int, string> hashes, string cache)
    {
        (_gl, _renderer, _width, _height, _fps) = (gl, renderer, width, height, fps);
        (_hashes, _cache) = (hashes, cache);
        _pixels = new byte[width * height * 4];
        _msaa = CreateFramebuffer(samples: 4, withStencil: true);
        _resolved = CreateFramebuffer(samples: 0, withStencil: false);
    }

    /// <summary>make must build the same scene each time: it is run twice.</summary>
    public static void Write(Func<Scene> make, string path, int width = 1920, int height = 1080, int fps = 30)
    {
        // Rebuilding the library also invalidates old clips.
        var settings = $"{width}x{height}@{fps} {typeof(Scene).Module.ModuleVersionId} "
                     + $"{typeof(VideoWriter).Module.ModuleVersionId}";
        var hasher = new FrameHasher(settings);
        var first = make();
        first.Run(hasher, fps);
        var hashes = hasher.Finish();

        var cache = Path.Combine(Path.GetDirectoryName(path)!, ".manim-cache");
        Directory.CreateDirectory(cache);
        var clips = hashes.OrderBy(h => h.Key).Select(h => Path.Combine(cache, h.Value + ".mp4")).ToList();
        var reused = clips.Count(File.Exists);

        if (reused < clips.Count)
        {
            var options = WindowOptions.Default with
            {
                IsVisible = false,
                Size = new Vector2D<int>(64, 64),
                API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core,
                                      ContextFlags.ForwardCompatible, new APIVersion(4, 0))
            };
            using var window = Window.Create(options);
            window.Initialize();
            using var gl = GL.GetApi(window);
            using var renderer = new GlRenderer(gl);

            var writer = new VideoWriter(gl, renderer, width, height, fps, hashes, cache);
            make().Run(writer, fps);
            writer.CloseClip();
        }

        // Join the clips without encoding them again.
        var list = Path.Combine(cache, "clips.txt");
        File.WriteAllLines(list, clips.Select(c => $"file '{Path.GetFileName(c)}'"));
        var sounds = first.Sounds;
        var silent = sounds.Count == 0 ? path : Path.Combine(cache, "silent.mp4");
        using (var join = Start("-f", "concat", "-safe", "0", "-i", list, "-c", "copy", silent))
            Finish(join);
        if (sounds.Count > 0) AddSounds(silent, sounds, path);
        Console.WriteLine($"Reused {reused} of {clips.Count} clips.");
    }

    private static void AddSounds(string video, IReadOnlyList<(string Path, double Seconds)> sounds, string output)
    {
        List<string> args = ["-i", video];
        var filter = "";
        for (var i = 0; i < sounds.Count; i++)
        {
            args.AddRange(["-i", sounds[i].Path]);
            filter += $"[{i + 1}:a]adelay={(long)(sounds[i].Seconds * 1000)}:all=1[a{i}];";
        }
        filter += string.Concat(Enumerable.Range(0, sounds.Count).Select(i => $"[a{i}]"))
                  + $"amix=inputs={sounds.Count}:normalize=0,apad[a]";
        args.AddRange(["-filter_complex", filter, "-map", "0:v", "-map", "[a]",
                       "-c:v", "copy", "-c:a", "aac", "-shortest", output]);
        using var mix = Start([.. args]);
        Finish(mix);
    }

    public void UseCamera(CameraFrame camera) => _renderer.Camera = camera;

    public void BeginSegment(int index)
    {
        CloseClip();
        if (!_hashes.TryGetValue(index, out var hash)) return;
        var clip = Path.Combine(_cache, hash + ".mp4");
        if (File.Exists(clip)) return;

        _clip = clip;
        _ffmpeg = Start("-f", "rawvideo", "-pix_fmt", "rgba", "-s", $"{_width}x{_height}",
                        "-r", $"{_fps}", "-i", "-",
                        "-vf", "vflip", // OpenGL rows run bottom to top
                        "-c:v", "libx264", "-crf", "18", "-pix_fmt", "yuv420p",
                        "-f", "mp4", clip + ".part");
    }

    // A clip gets its real name only when complete, so an interrupted run leaves no bad cache.
    private void CloseClip()
    {
        if (_ffmpeg is null) return;
        Finish(_ffmpeg);
        _ffmpeg.Dispose();
        _ffmpeg = null;
        File.Move(_clip + ".part", _clip, overwrite: true);
    }

    public unsafe void Emit(IReadOnlyList<Mobject> mobjects)
    {
        if (_ffmpeg is null) return; // this clip is already cached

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

        _ffmpeg.StandardInput.BaseStream.Write(_pixels);
    }

    private static Process Start(params string[] args)
    {
        var info = new ProcessStartInfo("ffmpeg") { RedirectStandardInput = true, UseShellExecute = false };
        foreach (var a in (string[])["-y", "-loglevel", "error", .. args]) info.ArgumentList.Add(a);
        return Process.Start(info) ?? throw new InvalidOperationException("Could not start FFmpeg.");
    }

    private static void Finish(Process ffmpeg)
    {
        ffmpeg.StandardInput.Close();
        ffmpeg.WaitForExit();
        if (ffmpeg.ExitCode != 0)
            throw new InvalidOperationException($"FFmpeg failed with exit code {ffmpeg.ExitCode}.");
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
}
