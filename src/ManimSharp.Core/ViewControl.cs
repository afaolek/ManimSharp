using System.Numerics;

namespace ManimSharp.Core;

/// <summary>
/// The viewer's own orbit, pan and zoom, laid over the scene's camera so that
/// it never disturbs the animations.
/// </summary>
public sealed class ViewControl
{
    private const float DegreesPerPixel = 0.3f;
    private float _theta, _phi, _zoom = 1;
    private Vector3 _pan;

    public void Reset() => (_theta, _phi, _zoom, _pan) = (0, 0, 1, Vector3.Zero);

    /// <summary>Drag in pixels, y downwards.</summary>
    public void Orbit(float dx, float dy)
    {
        _theta -= dx * DegreesPerPixel;
        _phi -= dy * DegreesPerPixel;
    }

    /// <summary>Drag in pixels; the picture follows the mouse.</summary>
    public void Pan(float dx, float dy, float windowHeight, CameraFrame camera)
    {
        var view = Apply(camera);
        _pan += view.FromView(new Vector3(-dx, dy, 0) * (view.Height / windowHeight));
    }

    /// <summary>Positive steps zoom in.</summary>
    public void Zoom(float steps) => _zoom = Math.Clamp(_zoom * MathF.Pow(0.9f, steps), 0.05f, 20);

    public CameraFrame Apply(CameraFrame camera)
    {
        var view = camera.Copy();
        view.Scale(_zoom);
        view.Shift(_pan);
        view.Theta += _theta;
        view.Phi = Math.Clamp(view.Phi + _phi, 0, 180);
        return view;
    }
}
