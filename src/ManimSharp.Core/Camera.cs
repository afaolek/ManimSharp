using System.Numerics;

namespace ManimSharp.Core;

/// <summary>
/// The camera's view. It is a rectangle that can be shifted and scaled like any
/// mobject; Theta (spin about z) and Phi (tilt) turn it for 3D, in degrees.
/// </summary>
public class CameraFrame : VMobject
{
    private const float DefaultHeight = 8;
    private const float FocalFactor = 2; // camera distance, in frame heights

    public float Theta { get; set; }
    public float Phi { get; set; }
    /// <summary>Where the light comes from, as seen by the viewer (right, up, towards you).</summary>
    public Vector3 LightDirection { get; set; } = new(-0.4f, 0.6f, 0.7f);

    public float Gamma { get; set; } // roll about the viewing direction

    public CameraFrame()
    {
        const float h = DefaultHeight / 2, w = h * 16 / 9;
        SetAsCorners(new(-w, -h, 0), new(w, -h, 0), new(w, h, 0), new(-w, h, 0), new(-w, -h, 0));
        StrokeWidth = 0;
    }

    public override float Height
    {
        get { var (min, max) = Bounds(); return MathF.Max(max.Y - min.Y, 1e-3f); }
    }

    /// <summary>Turns a direction into the camera's axes: x right, y up, z towards the viewer.</summary>
    public Vector3 ToView(Vector3 direction)
    {
        const float toRadians = MathF.PI / 180;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -Theta * toRadians);
        var tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -Phi * toRadians);
        var roll = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -Gamma * toRadians);
        var turned = Vector3.Transform(Vector3.Transform(direction, turn), tilt);
        return Vector3.Transform(turned, roll);
    }

    /// <summary>The reverse of ToView: camera axes back to scene axes.</summary>
    public Vector3 FromView(Vector3 direction)
    {
        const float toRadians = MathF.PI / 180;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, Theta * toRadians);
        var tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitX, Phi * toRadians);
        var roll = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, Gamma * toRadians);
        var unrolled = Vector3.Transform(Vector3.Transform(direction, roll), tilt);
        return Vector3.Transform(unrolled, turn);
    }

    /// <summary>
    /// Scene point to screen units (a frame 8 high, centred on the origin).
    /// Z is the depth: larger is nearer the viewer.
    /// </summary>
    public Vector3 Project(Vector3 point)
    {
        var q = ToView(point - Center);

        var distance = FocalFactor * Height;
        var perspective = Phi == 0 && q.Z == 0 ? 1 : distance / MathF.Max(distance - q.Z, 0.1f);
        var scale = perspective * DefaultHeight / Height;
        return new(q.X * scale, q.Y * scale, q.Z);
    }
}

public class Reorient(CameraFrame frame, float theta, float phi, float? gamma = null) : Animation(frame)
{
    private float _theta, _phi, _gamma;

    public override void Begin() => (_theta, _phi, _gamma) = (frame.Theta, frame.Phi, frame.Gamma);

    public override void Interpolate(float alpha)
    {
        frame.Theta = float.Lerp(_theta, theta, alpha);
        frame.Phi = float.Lerp(_phi, phi, alpha);
        frame.Gamma = float.Lerp(_gamma, gamma ?? _gamma, alpha);
    }
}

public static class CameraExtensions
{
    public static T FixInFrame<T>(this T mobject) where T : Mobject
    {
        mobject.FixedInFrame = true;
        return mobject;
    }

    public static void StartRotating(this CameraFrame frame, float degreesPerSecond) =>
        frame.Updaters.Add((m, dt) => ((CameraFrame)m).Theta += degreesPerSecond * dt);
}
