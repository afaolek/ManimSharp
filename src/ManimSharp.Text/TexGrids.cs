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

/// <summary>A matrix of decimals, each a DecimalNumber that can be changed.</summary>
public class DecimalMatrix(float[,] values, int decimals = 1)
    : Matrix(DecimalMatrix.Cells(values, v => new DecimalNumber(v, decimals)))
{
    internal static VMobject[,] Cells<T>(T[,] values, Func<T, VMobject> make)
    {
        var result = new VMobject[values.GetLength(0), values.GetLength(1)];
        for (var r = 0; r < result.GetLength(0); r++)
            for (var c = 0; c < result.GetLength(1); c++)
                result[r, c] = make(values[r, c]);
        return result;
    }
}

public class IntegerMatrix(int[,] values) : Matrix(DecimalMatrix.Cells(values, v => new Integer(v)));
