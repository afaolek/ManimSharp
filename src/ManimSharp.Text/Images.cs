using ManimSharp.Core;
using SkiaSharp;

namespace ManimSharp.Text;

public static class Images
{
    /// <summary>Loads a PNG, JPEG or other common picture.</summary>
    public static ImageMobject Load(string path, float height = 4)
    {
        using var codec = SKCodec.Create(path)
            ?? throw new InvalidOperationException($"Cannot read the image '{path}'.");
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height,
                                   SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var bitmap = SKBitmap.Decode(codec, info);
        return new ImageMobject(bitmap.Bytes, info.Width, info.Height, height);
    }
}
