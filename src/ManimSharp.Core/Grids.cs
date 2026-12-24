using System.Numerics;

namespace ManimSharp.Core;

internal static class GridLayout
{
    /// <summary>Centres each entry in its cell; returns the column and row boundaries.</summary>
    public static (float[] Xs, float[] Ys) Place(VMobject[,] entries, float gapX, float gapY)
    {
        var (rows, columns) = (entries.GetLength(0), entries.GetLength(1));
        var widths = new float[columns];
        var heights = new float[rows];

        for (var r = 0; r < rows; r++)
            for (var c = 0; c < columns; c++)
            {
                var (min, max) = entries[r, c].Bounds();
                widths[c] = MathF.Max(widths[c], max.X - min.X + gapX);
                heights[r] = MathF.Max(heights[r], max.Y - min.Y + gapY);
            }

        var xs = new float[columns + 1];
        var ys = new float[rows + 1];
        xs[0] = -widths.Sum() / 2;
        ys[0] = heights.Sum() / 2;
        for (var c = 0; c < columns; c++) xs[c + 1] = xs[c] + widths[c];
        for (var r = 0; r < rows; r++) ys[r + 1] = ys[r] - heights[r];

        for (var r = 0; r < rows; r++)
            for (var c = 0; c < columns; c++)
                entries[r, c].MoveTo(new Vector3((xs[c] + xs[c + 1]) / 2, (ys[r] + ys[r + 1]) / 2, 0));
        return (xs, ys);
    }
}

public class Matrix : VGroup
{
    private readonly int _columns;

    public VMobject Brackets { get; }

    public Matrix(VMobject[,] entries, float gapX = 0.6f, float gapY = 0.35f)
    {
        _columns = entries.GetLength(1);
        var (xs, ys) = GridLayout.Place(entries, gapX, gapY);
        foreach (var entry in entries) Add(entry);

        float left = xs[0], right = xs[^1], top = ys[0], bottom = ys[^1];
        const float lip = 0.15f;
        var brackets = new VMobject();
        brackets.StartNewPath(new(left + lip, top, 0)).AddLineTo(new(left, top, 0))
                .AddLineTo(new(left, bottom, 0)).AddLineTo(new(left + lip, bottom, 0));
        brackets.StartNewPath(new(right - lip, top, 0)).AddLineTo(new(right, top, 0))
                .AddLineTo(new(right, bottom, 0)).AddLineTo(new(right - lip, bottom, 0));
        Add(Brackets = brackets);
    }

    /// <summary>Row and column count from 0. Do not use on a copy.</summary>
    public VMobject Entry(int row, int column) => (VMobject)Submobjects[row * _columns + column];
}

public class Table : VGroup
{
    private readonly int _columns;

    public VMobject Lines { get; }

    public Table(VMobject[,] entries, float gapX = 0.6f, float gapY = 0.4f)
    {
        _columns = entries.GetLength(1);
        var (xs, ys) = GridLayout.Place(entries, gapX, gapY);
        foreach (var entry in entries) Add(entry);

        var lines = new VMobject { StrokeWidth = 2 };
        foreach (var x in xs) lines.StartNewPath(new(x, ys[0], 0)).AddLineTo(new(x, ys[^1], 0));
        foreach (var y in ys) lines.StartNewPath(new(xs[0], y, 0)).AddLineTo(new(xs[^1], y, 0));
        Add(Lines = lines);
    }

    public VMobject Entry(int row, int column) => (VMobject)Submobjects[row * _columns + column];
}
