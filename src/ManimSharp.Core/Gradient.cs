namespace ManimSharp.Core;

/// <summary>Evenly spaced colour or width stops.</summary>
public static class Gradient
{
    public const int MaxStops = 16;

    public static Rgba At(IReadOnlyList<Rgba> stops, float t)
    {
        var (i, f) = Locate(stops.Count, t);
        return f == 0 ? stops[i] : Rgba.Lerp(stops[i], stops[i + 1], f);
    }

    public static float At(IReadOnlyList<float> stops, float t)
    {
        var (i, f) = Locate(stops.Count, t);
        return f == 0 ? stops[i] : float.Lerp(stops[i], stops[i + 1], f);
    }

    private static (int Index, float Fraction) Locate(int count, float t)
    {
        var x = Math.Clamp(t, 0, 1) * (count - 1);
        var i = (int)x;
        return (i, x - i);
    }

    internal static T[] Check<T>(IReadOnlyList<T> stops) =>
        stops.Count is >= 1 and <= MaxStops
            ? [.. stops]
            : throw new ArgumentException($"Give between 1 and {MaxStops} stops.", nameof(stops));

    internal static Rgba[] Blend(Rgba[] a, Rgba[] b, float alpha)
    {
        var n = Math.Max(a.Length, b.Length);
        return [.. Enumerable.Range(0, n).Select(i =>
            Rgba.Lerp(At(a, Place(i, n)), At(b, Place(i, n)), alpha))];
    }

    internal static float[] Blend(float[] a, float[] b, float alpha)
    {
        var n = Math.Max(a.Length, b.Length);
        return [.. Enumerable.Range(0, n).Select(i =>
            float.Lerp(At(a, Place(i, n)), At(b, Place(i, n)), alpha))];
    }

    private static float Place(int i, int n) => n == 1 ? 0 : (float)i / (n - 1);
}
