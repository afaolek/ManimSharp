using System.Diagnostics;
using ManimSharp.Core;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace ManimSharp.Rendering;

/// <summary>Plays a scene in a window at real speed.</summary>
public sealed class PreviewWindow : IFrameSink
{
    private sealed class Closed : OperationCanceledException;

    private readonly IWindow _window;
    private readonly Stopwatch _clock = new();
    private readonly int _fps;
    private IReadOnlyList<Mobject> _current = [];
    private long _frame;
    private GlRenderer? _renderer;

    public void UseCamera(CameraFrame camera) => _renderer!.Camera = camera;

    private PreviewWindow(IWindow window, int fps) => (_window, _fps) = (window, fps);

    public static void Show(Scene scene, int fps = 60)
    {
        var options = WindowOptions.Default with
        {
            Title = scene.GetType().Name,
            Size = new Vector2D<int>(1280, 720),
            Samples = 4,
            PreferredStencilBufferBits = 8,
            PreferredDepthBufferBits = 24,
            API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(4, 0))
        };

        using var window = Window.Create(options);
        var preview = new PreviewWindow(window, fps);
        window.Load += () => preview._renderer = new GlRenderer(GL.GetApi(window));
        window.Render += _ =>
        {
            var size = window.FramebufferSize;
            preview._renderer!.Draw(preview._current, size.X, size.Y);
        };
        window.Initialize();

        try
        {
            preview._clock.Start();
            scene.Run(preview, fps);
            while (true) preview.Emit(scene.Mobjects); // hold the last frame
        }
        catch (Closed) { }
        finally
        {
            preview._renderer?.Dispose();
            window.Reset();
        }
    }

    public void Emit(IReadOnlyList<Mobject> mobjects)
    {
        _window.DoEvents();
        if (_window.IsClosing) throw new Closed();

        _current = mobjects;
        _window.DoRender();

        var wait = TimeSpan.FromSeconds((double)++_frame / _fps) - _clock.Elapsed;
        if (wait > TimeSpan.Zero) Thread.Sleep(wait);
        // After a stall (compiling, LaTeX), carry on from now instead of rushing to catch up.
        else if (wait < TimeSpan.FromSeconds(-0.1)) _frame = (long)(_clock.Elapsed.TotalSeconds * _fps);
    }
}
