using System.Numerics;
using System.Security.Cryptography;

namespace ManimSharp.Core;

/// <summary>A picture. Its four points are its corners, so it moves and scales like a shape.</summary>
public class ImageMobject : VMobject
{
    public byte[] Pixels { get; protected set; } // RGBA, top row first
    public byte[] Digest { get; protected set; }

    /// <summary>For the renderer: what owns the texture, and a number that changes with the pixels.</summary>
    public virtual object TextureKey => Pixels;
    public int Version { get; protected set; }
    public int PixelWidth { get; }
    public int PixelHeight { get; }

    public ImageMobject(byte[] pixels, int width, int height, float displayHeight = 4)
    {
        if (pixels.Length != width * height * 4)
            throw new ArgumentException("Expected four bytes per pixel.", nameof(pixels));
        (Pixels, PixelWidth, PixelHeight) = (pixels, width, height);
        Digest = SHA256.HashData(pixels);

        var y = displayHeight / 2;
        var x = y * width / height;
        Points.AddRange([new(-x, y, 0), new(x, y, 0), new(x, -y, 0), new(-x, -y, 0)]);
        StrokeWidth = 0;
        FillOpacity = 1;
    }

    // Pictures cannot be drawn gradually; use FadeIn.
    public override void BecomePartial(VMobject source, float from, float to) { }
}
