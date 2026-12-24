using System.Diagnostics;
using ManimSharp.Core;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace ManimSharp.Rendering;

/// <summary>
/// Plays a scene in a window. Left drag orbits, right drag pans, the wheel
/// zooms and R returns to the scene's own view.
/// </summary>
public sealed class PreviewWindow : IFrameSink
{
    private sealed class Closed : OperationCanceledException;

    private readonly IWindow _window;
    private readonly Stopwatch _clock = new();
    private readonly ViewControl _view = new();
    private readonly int _fps;
    private IReadOnlyList<Mobject> _current = [];
    private CameraFrame _camera = new();
    private GlRenderer? _renderer;
    private long _frame;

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
            API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core,
                                  ContextFlags.ForwardCompatible, new APIVersion(4, 0))
        };

        using var window = Window.Create(options);
        var preview = new PreviewWindow(window, fps);
        IInputContext? input = null;

        window.Load += () =>
        {
            preview._renderer = new GlRenderer(GL.GetApi(window));
            input = window.CreateInput();
            preview.Listen(input);
        };
        window.Render += _ =>
        {
            var size = window.FramebufferSize;
            preview._renderer!.Camera = preview._view.Apply(preview._camera);
            preview._renderer.Draw(preview._current, size.X, size.Y);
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
            input?.Dispose();
            preview._renderer?.Dispose();
            window.Reset();
        }
    }

    private void Listen(IInputContext input)
    {
        foreach (var mouse in input.Mice)
        {
            var last = mouse.Position;
            mouse.MouseMove += (m, position) =>
            {
                var drag = position - last;
                last = position;
                if (m.IsButtonPressed(MouseButton.Left)) _view.Orbit(drag.X, drag.Y);
                else if (m.IsButtonPressed(MouseButton.Right))
                    _view.Pan(drag.X, drag.Y, _window.Size.Y, _camera);
            };
            mouse.Scroll += (_, wheel) => _view.Zoom(wheel.Y);
        }
        foreach (var keyboard in input.Keyboards)
            keyboard.KeyDown += (_, key, _) =>
            {
                if (key == Key.R) _view.Reset();
            };
    }

    public void UseCamera(CameraFrame camera) => _camera = camera;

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
