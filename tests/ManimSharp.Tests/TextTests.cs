using ManimSharp.Core;
using ManimSharp.Text;
using Xunit;

namespace ManimSharp.Tests;

public class TextTests // needs latex and dvisvgm
{
    [Fact]
    public void SubstringsPickOutTheirOwnSymbols()
    {
        var tex = new Tex(@"\frac{a}{b} + a^2 = \sqrt{a}");
        Assert.Equal(3, tex.Parts("a").Count);
        Assert.Equal(1, tex.Part("b").Submobjects.Count);
        tex.SetColorByTex("a", Rgba.Red);
        Assert.Equal(3, tex.Submobjects.Count(s => ((VMobject)s).FillColor == Rgba.Red));
        Assert.Equal(1, new Tex("x^2").Part("2").Submobjects.Count);
        Assert.Equal(5, new TexText("Hello").Submobjects.Count);
    }

    [Fact]
    public void NumbersChangeAndKeepTheirLeftEdge()
    {
        var number = new DecimalNumber(9.5f, 1);
        var left = number.Left.X;
        number.Value = -1234.25f;
        Assert.Equal("-1234.2", number.Shown);
        Assert.InRange(number.Left.X - left, -0.001f, 0.001f);
        Assert.Equal("12,000", new Integer(12000, grouped: true).Shown);
    }

    [Fact]
    public void MarkupBecomesStyledRuns()
    {
        var runs = Markup.Parse("a <b>bold</b> <span color=\"#FF0000\">red</span>");
        Assert.Equal("a bold red", string.Concat(runs.Select(r => r.Text)));
        Assert.Equal(true, runs[1].Bold);
        Assert.Equal("if", Markup.Highlight("if x:")[0].Text);
    }
}
