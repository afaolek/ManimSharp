namespace ManimSharp.Core;

/// <summary>Changes to appearance. Each applies to the object and everything inside it.</summary>
public static class ColorExtensions
{
    private static IEnumerable<VMobject> Shapes(Mobject m) => m.Family().OfType<VMobject>();

    public static T SetColor<T>(this T mobject, Rgba color) where T : Mobject
    {
        foreach (var part in Shapes(mobject)) part.StrokeColor = part.FillColor = color;
        return mobject;
    }

    public static T SetStroke<T>(this T mobject, Rgba? color = null, float? width = null,
                                 float? opacity = null) where T : Mobject
    {
        foreach (var part in Shapes(mobject))
        {
            if (color is { } c) part.StrokeColor = c;
            if (width is { } w) part.StrokeWidth = w;
            if (opacity is { } a) part.StrokeColors = [.. part.StrokeColors.Select(s => s with { A = a })];
        }
        return mobject;
    }

    public static T SetFill<T>(this T mobject, Rgba? color = null, float? opacity = null) where T : Mobject
    {
        foreach (var part in Shapes(mobject))
        {
            if (color is { } c) part.FillColor = c;
            if (opacity is { } a) part.FillOpacity = a;
        }
        return mobject;
    }

    public static T SetOpacity<T>(this T mobject, float opacity) where T : Mobject
    {
        mobject.Opacity = opacity;
        return mobject;
    }

    /// <summary>A group is coloured child by child; a single shape gets a smooth gradient.</summary>
    public static T SetColorByGradient<T>(this T mobject, params Rgba[] colors) where T : Mobject
    {
        var count = mobject.Submobjects.Count;
        if (mobject.Points.Count == 0 && count > 0)
            for (var i = 0; i < count; i++)
                mobject.Submobjects[i].SetColor(Gradient.At(colors, count == 1 ? 0 : (float)i / (count - 1)));
        else if (mobject is VMobject shape)
            shape.StrokeColors = shape.FillColors = colors;
        return mobject;
    }

    /// <summary>An outline behind the fill, black by default.</summary>
    public static T SetBackstroke<T>(this T mobject, Rgba? color = null, float width = 8) where T : Mobject
    {
        foreach (var part in Shapes(mobject))
        {
            (part.StrokeColor, part.StrokeWidth, part.StrokeBehind) = (color ?? Rgba.Black, width, true);
        }
        return mobject;
    }

    public static T SetZIndex<T>(this T mobject, int zIndex) where T : Mobject
    {
        mobject.ZIndex = zIndex;
        return mobject;
    }
}
