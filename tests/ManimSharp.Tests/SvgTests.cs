using ManimSharp.Text;
using Xunit;

namespace ManimSharp.Tests;

public class SvgTests
{
    [Fact]
    public void Imports_uses_and_rects_with_y_flipped()
    {
        const string svg = """
            <svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink'>
              <defs><path id='o' d='M0 0H4V4H0ZM1 1H3V3H1Z'/></defs>
              <g><use x='10' y='20' xlink:href='#o'/><rect x='0' y='0' width='5' height='1'/></g>
            </svg>
            """;
        var shapes = SvgImporter.Import(svg);

        Assert.Equal(2, shapes.Count);
        Assert.Equal(2, shapes[0].Subpaths().Count);
        Assert.Equal(12f, shapes[0].Center.X);
        Assert.Equal(-22f, shapes[0].Center.Y);
    }
}
