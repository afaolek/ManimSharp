using System.Numerics;

namespace ManimSharp.Core;

/// <summary>Turns mouse positions into places in the scene.</summary>
public static class Picker
{
    /// <summary>A window pixel as a position on the frame, which is 8 units high.</summary>
    public static Vector2 ToScreen(Vector2 pixel, float width, float height) =>
        new((pixel.X - width / 2) * 8 / height, 4 - pixel.Y * 8 / height);

    /// <summary>The point of the z = 0 plane that appears at this place on the screen.</summary>
    public static Vector3 OnPlane(CameraFrame camera, Vector2 screen)
    {
        var centre = camera.Center;
        var eye = centre + camera.FromView(new(0, 0, 2 * camera.Height));
        var through = centre + camera.FromView(new Vector3(screen, 0) * (camera.Height / 8));
        var ray = through - eye;
        return MathF.Abs(ray.Z) < 1e-6f ? through : eye - ray * (eye.Z / ray.Z);
    }

    public static (IControl Control, Vector3 At, bool Fixed)? Control(IEnumerable<Mobject> shown,
        CameraFrame camera, Vector2 screen)
    {
        foreach (var root in shown.Reverse())
            foreach (var m in root.Family())
            {
                if (m is not IControl control) continue;
                var isFixed = root.FixedInFrame || m.FixedInFrame;
                var at = isFixed ? new Vector3(screen, 0) : OnPlane(camera, screen);
                if (control.Hit(at)) return (control, at, isFixed);
            }
        return null;
    }

    /// <summary>The smallest object on screen whose box contains the place.</summary>
    public static Mobject? Pick(IEnumerable<Mobject> shown, CameraFrame camera, Vector2 screen)
    {
        Mobject? best = null;
        var smallest = float.MaxValue;
        foreach (var root in shown)
        {
            var points = root.Family().SelectMany(m => m.Points).ToList();
            if (points.Count == 0) continue;
            var seen = points.Select(p => root.FixedInFrame ? p : camera.Project(p)).ToList();
            var (min, max) = (seen.Aggregate(Vector3.Min), seen.Aggregate(Vector3.Max));
            if (screen.X < min.X - 0.1f || screen.X > max.X + 0.1f ||
                screen.Y < min.Y - 0.1f || screen.Y > max.Y + 0.1f) continue;
            var area = (max.X - min.X + 0.2f) * (max.Y - min.Y + 0.2f);
            if (area <= smallest) (best, smallest) = (root, area);
        }
        return best;
    }
}
