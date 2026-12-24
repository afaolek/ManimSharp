using System.Globalization;
using System.Numerics;
using ManimSharp.Core;

namespace ManimSharp.Text;

/// <summary>A number that can change while the scene runs. Its left edge stays in place.</summary>
public class DecimalNumber : VGroup
{
    private const string Symbols = "0123456789.,-+";
    private static VMobject[]? _glyphs;

    private readonly int _decimals;
    private readonly bool _grouped, _sign;
    private float _value;

    public DecimalNumber(float value = 0, int decimals = 2, bool grouped = false, bool includeSign = false)
    {
        (_decimals, _grouped, _sign, _value) = (decimals, grouped, includeSign, value);
        Build();
        this.MoveTo(Vector3.Zero);
    }

    /// <summary>The text currently shown.</summary>
    public string Shown { get; private set; } = "";

    public float Value
    {
        get => _value;
        set
        {
            _value = value;
            if (Format() == Shown) return;

            var left = Left;
            var (height, look) = (DigitHeight(), (VMobject)Submobjects[0].Copy());
            Build();
            this.Scale(height / DigitHeight());
            this.Shift(left - Left);
            foreach (var glyph in Submobjects.OfType<VMobject>())
            {
                (glyph.FillColors, glyph.StrokeColors, glyph.StrokeWidths) = (look.FillColors, look.StrokeColors, look.StrokeWidths);
                (glyph.FillOpacity, glyph.Opacity) = (look.FillOpacity, look.Opacity);
            }
        }
    }

    private float DigitHeight() => Submobjects[Shown.IndexOfAny("0123456789".ToCharArray())].Height;

    private string Format()
    {
        var digits = (_grouped ? "N" : "F") + _decimals;
        var text = MathF.Abs(_value).ToString(digits, CultureInfo.InvariantCulture);
        var negative = _value < 0 && text.Any(c => c is >= '1' and <= '9');
        return (negative ? "-" : _sign ? "+" : "") + text;
    }

    private void Build()
    {
        // All symbols are typeset together once, so that they share a baseline.
        _glyphs ??= [.. new Tex(@"0123456789{.}{,}{-}{+}").Submobjects.Cast<VMobject>()];
        var baseline = _glyphs[0].Bottom.Y;

        Shown = Format();
        Submobjects.Clear();
        var x = 0f;
        foreach (var c in Shown)
        {
            var slot = c is '.' or ',' ? 0.17f : c is '-' or '+' ? 0.45f : 0.31f;
            var glyph = _glyphs[Symbols.IndexOf(c)].Copy();
            glyph.Shift(new Vector3(x + slot / 2 - glyph.Center.X, -baseline, 0));
            Add(glyph);
            x += slot;
        }
    }
}

public class Integer(int value = 0, bool grouped = false) : DecimalNumber(value, 0, grouped);

public class ChangeDecimalToValue(DecimalNumber number, float to) : Animation(number)
{
    private float _from;
    public override void Begin() => _from = number.Value;
    public override void Interpolate(float alpha) => number.Value = float.Lerp(_from, to, alpha);
}

/// <summary>Sets the number from your own function of the progress, 0 to 1.</summary>
public class ChangingDecimal(DecimalNumber number, Func<float, float> value) : Animation(number)
{
    public override void Interpolate(float alpha) => number.Value = value(alpha);
}

/// <summary>Counts up (or down) to the number's present value.</summary>
public class CountInFrom(DecimalNumber number, float from = 0) : Animation(number)
{
    private float? _to;
    public override void Begin() => _to ??= number.Value;
    public override void Interpolate(float alpha) => number.Value = float.Lerp(from, _to!.Value, alpha);
}
