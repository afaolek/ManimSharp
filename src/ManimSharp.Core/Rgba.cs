namespace ManimSharp.Core;

public readonly record struct Rgba(float R, float G, float B, float A = 1f)
{
    public static readonly Rgba White = new(1, 1, 1);
    public static readonly Rgba Black = new(0, 0, 0);
    public static readonly Rgba Red = FromHex(0xFC6255);
    public static readonly Rgba Green = FromHex(0x83C167);
    public static readonly Rgba Yellow = FromHex(0xFFFF00);
    public static readonly Rgba Blue = FromHex(0x58C4DD);
    public static readonly Rgba Pink = FromHex(0xD147BD);

    public static Rgba FromHex(int rgb) =>
        new((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);

    public static Rgba Lerp(Rgba a, Rgba b, float t) => new(
        float.Lerp(a.R, b.R, t), float.Lerp(a.G, b.G, t),
        float.Lerp(a.B, b.B, t), float.Lerp(a.A, b.A, t));
}
