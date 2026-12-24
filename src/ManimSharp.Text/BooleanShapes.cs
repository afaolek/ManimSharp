using ManimSharp.Core;
using SkiaSharp;

namespace ManimSharp.Text;

/// <summary>A shape made by combining closed shapes. (Here because SkiaSharp does the geometry.)</summary>
public abstract class BooleanShape : VMobject
{
    private const float Scale = 100; // the geometry library is more accurate with larger numbers

    private protected BooleanShape(SKPathOp operation, IReadOnlyList<VMobject> shapes)
    {
        if (shapes.Count < 2) throw new ArgumentException("Give at least two shapes.");
        var result = Read(shapes[0]);
        foreach (var shape in shapes.Skip(1))
        {
            using var next = Read(shape);
            var combined = result.Op(next, operation)
                ?? throw new InvalidOperationException("The shapes could not be combined.");
            result.Dispose();
            result = combined;
        }

        var data = result.ToSvgPathData();
        result.Dispose();
        if (!string.IsNullOrWhiteSpace(data))
        {
            Points.AddRange(SvgImporter.ParsePath(data).Points);
            this.Scale(1 / Scale, System.Numerics.Vector3.Zero);
        }
        (FillColor, FillOpacity) = (Rgba.Blue, 0.5f);
    }

    private static SKPath Read(VMobject shape)
    {
        var path = SKPath.ParseSvgPathData(shape.ToSvgPathData(Scale));
        path.FillType = SKPathFillType.EvenOdd;
        return path;
    }
}

public class Union(params VMobject[] shapes) : BooleanShape(SKPathOp.Union, shapes);

public class Intersection(params VMobject[] shapes) : BooleanShape(SKPathOp.Intersect, shapes);

/// <summary>The first shape with the others cut out of it.</summary>
public class Difference(params VMobject[] shapes) : BooleanShape(SKPathOp.Difference, shapes);

/// <summary>What belongs to one shape or the other, but not both.</summary>
public class Exclusion(params VMobject[] shapes) : BooleanShape(SKPathOp.Xor, shapes);
