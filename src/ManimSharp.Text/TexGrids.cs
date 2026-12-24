using ManimSharp.Core;

namespace ManimSharp.Text;

/// <summary>Matrices and tables written as strings of LaTeX.</summary>
public static class TexGrids
{
    public static Matrix Matrix(string[,] entries) => new(Typeset(entries));

    public static Table Table(string[,] entries) => new(Typeset(entries));

    private static VMobject[,] Typeset(string[,] source)
    {
        var result = new VMobject[source.GetLength(0), source.GetLength(1)];
        for (var r = 0; r < result.GetLength(0); r++)
            for (var c = 0; c < result.GetLength(1); c++)
                result[r, c] = new Tex(source[r, c]);
        return result;
    }
}
