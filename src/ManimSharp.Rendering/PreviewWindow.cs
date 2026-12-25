using System.Diagnostics;
using System.Numerics;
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
    private Scene _scene = null!;
    private IControl? _control;
    private bool _moving, _controlFixed;
    private readonly List<Process> _sounds = [];
    private bool _noPlayer;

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
            var box = preview._scene.Selected is { } chosen && preview._current.Contains(chosen)
                ? new SurroundingRectangle(chosen, 0.08f) { FixedInFrame = chosen.FixedInFrame } : null;
            preview._renderer.Draw(box is null ? preview._current : [.. preview._current, box], size.X, size.Y);
        };
        preview._scene = scene;
        window.Initialize();

        try
        {
            preview._clock.Start();
            scene.Run(preview, fps);
            while (true) // hold the last frame, with updaters still running for controls
            {
                scene.Update(1f / fps);
                preview.Emit(scene.Mobjects);
            }
        }
        catch (Closed) { }
        finally
        {
            foreach (var sound in preview._sounds.Where(p => !p.HasExited)) sound.Kill();
            input?.Dispose();
            preview._renderer?.Dispose();
            window.Reset();
        }
    }

    private Vector2 OnScreen(Vector2 pixel) => Picker.ToScreen(pixel, _window.Size.X, _window.Size.Y);

    private void Listen(IInputContext input)
    {
        bool Ctrl() => input.Keyboards.Any(k => k.IsKeyPressed(Key.ControlLeft) || k.IsKeyPressed(Key.ControlRight));
        var pointer = Vector2.Zero;

        foreach (var mouse in input.Mice)
        {
            var last = mouse.Position;
            mouse.MouseDown += (m, button) =>
            {
                if (button != MouseButton.Left) return;
                var view = _view.Apply(_camera);
                var at = OnScreen(m.Position);
                if (Ctrl())
                {
                    _scene.Selected = Picker.Pick(_current, view, at);
                    _moving = _scene.Selected is not null;
                    if (_scene.Selected is { } s)
                        Console.WriteLine($"Selected {s.GetType().Name} at ({s.Center.X:0.##}, {s.Center.Y:0.##})");
                }
                else if (Picker.Control(_current, view, at) is { } hit)
                {
                    (_control, _controlFixed) = (hit.Control, hit.Fixed);
                    _control.Press(hit.At);
                }
            };
            mouse.MouseUp += (_, button) =>
            {
                if (button == MouseButton.Left) (_control, _moving) = (null, false);
            };
            mouse.MouseMove += (m, position) =>
            {
                var drag = position - last;
                var (from, to) = (OnScreen(last), OnScreen(position));
                (last, pointer) = (position, position);
                if (m.IsButtonPressed(MouseButton.Left))
                {
                    var view = _view.Apply(_camera);
                    if (_control is not null)
                        _control.Drag(_controlFixed ? new(to, 0) : Picker.OnPlane(view, to));
                    else if (_moving && _scene.Selected is { } s)
                        s.Shift(s.FixedInFrame ? new(to - from, 0) : Picker.OnPlane(view, to) - Picker.OnPlane(view, from));
                    else _view.Orbit(drag.X, drag.Y);
                }
                else if (m.IsButtonPressed(MouseButton.Right))
                    _view.Pan(drag.X, drag.Y, _window.Size.Y, _camera);
            };
            mouse.Scroll += (_, wheel) => _view.Zoom(wheel.Y);
        }
        foreach (var keyboard in input.Keyboards)
            keyboard.KeyDown += (_, key, _) =>
            {
                if (key == Key.R) _view.Reset();
                else if (key == Key.Delete && _scene.Selected is { } s)
                {
                    _scene.Remove(s);
                    _scene.Selected = null;
                }
                else if (key == Key.Escape) _scene.Selected = null;
                else if (key == Key.P)
                {
                    var p = Picker.OnPlane(_view.Apply(_camera), OnScreen(pointer));
                    Console.WriteLine($"Pointer at new({p.X:0.##}f, {p.Y:0.##}f, 0)");
                }
            };
    }

    public bool IsLive => true;

    /// <summary>Sounds are played by ffplay, which comes with FFmpeg.</summary>
    public void PlaySound(string path)
    {
        if (_noPlayer) return;
        try
        {
            var info = new ProcessStartInfo("ffplay", ["-nodisp", "-autoexit", "-loglevel", "quiet", path])
            { UseShellExecute = false, CreateNoWindow = true };
            _sounds.RemoveAll(p => p.HasExited);
            if (Process.Start(info) is { } process) _sounds.Add(process);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            _noPlayer = true;
            Console.WriteLine("No sound in the preview: ffplay was not found on PATH.");
        }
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
