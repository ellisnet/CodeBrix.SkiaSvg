using System;
using SkiaSharp;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

/// <summary>
/// A value that is in error is left out, or what uses it is; the rest of the document is drawn. Each document has a
/// green square of 20 by 20 beside the part in error.
/// </summary>
public class SvgInvalidValueTests
{
    [Theory]
    [InlineData("""<text x="50" y="50"><tspan baseline-shift="garbage">A</tspan></text>""")]
    [InlineData("""<text x="50" y="50"><tspan baseline-shift="1e999">A</tspan></text>""")]
    [InlineData("""<filter id="f"><feImage/></filter><rect x="50" width="20" height="20" filter="url(#f)"/>""")]
    [InlineData("""<filter id="f"><feImage xlink:href=""/></filter><rect x="50" width="20" height="20" filter="url(#f)"/>""")]
    [InlineData("""<filter id="f"><feFlood x="garbage" y="1e999" width="a b" height="%"/></filter><rect x="50" width="20" height="20" filter="url(#f)"/>""")]
    [InlineData("""<pattern id="p" width="5" height="5" patternUnits="userSpaceOnUse" patternTransform="scale(0)"><rect width="5" height="5"/></pattern><rect x="50" width="20" height="20" fill="url(#p)"/>""")]
    [InlineData("""<pattern id="p" width="5" height="5" patternUnits="userSpaceOnUse" patternTransform="matrix(0 0 0 0 0 0)"><rect width="5" height="5"/></pattern><rect x="50" width="20" height="20" stroke="url(#p)"/>""")]
    [InlineData("""<pattern id="p" x="1e999" width="5" height="5" patternUnits="userSpaceOnUse"><rect width="5" height="5"/></pattern><rect x="50" width="20" height="20" fill="url(#p)"/>""")]
    [InlineData("""<symbol id="s" overflow="garbage"><rect width="0" height="0"/></symbol><use xlink:href="#s"/>""")]
    [InlineData("""<symbol id="s" overflow="inherit"><rect width="0" height="0"/></symbol><use xlink:href="#s"/>""")]
    [InlineData("""<rect x="50" width="20" height="20" mask="url(http://)"/>""")]
    [InlineData("""<rect x="50" width="20" height="20" mask="http://"/>""")]
    [InlineData("""<mask id="m" mask="http://"><rect width="100" height="100"/></mask><rect x="50" width="20" height="20" mask="url(#m)"/>""")]
    [InlineData("""<clipPath id="c" clip-path="http://"><rect width="100" height="100"/></clipPath><rect x="50" width="20" height="20" clip-path="url(#c)"/>""")]
    public void value_in_error_does_not_stop_the_picture(string body)
    {
        //Arrange
        using var svg = new SKSvg();

        //Act
        svg.FromSvg($"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"100\" height=\"100\">{body}<rect width=\"20\" height=\"20\" fill=\"#008000\"/></svg>");

        //Assert
        Assert.Equal(400, CountGreen(svg));
    }

    [Theory]
    [InlineData("rect(2,2,2,2)", 256)]
    [InlineData("rect(2 2 2 2)", 256)]
    [InlineData(" rect( 2px, auto, 2px, auto ) ", 320)]
    [InlineData("auto", 400)]
    [InlineData("rect()", 400)]
    [InlineData("rect(1,2,3)", 400)]
    [InlineData("rect(a,b,c,d)", 400)]
    [InlineData("rect(1,2,3,4", 400)]
    public void clip_of_an_image_is_four_lengths_or_left_out(string clip, int green)
    {
        //Arrange
        const string square = "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='20' height='20'%3E%3Crect width='20' height='20' fill='%23008000'/%3E%3C/svg%3E";
        using var svg = new SKSvg();

        //Act
        svg.FromSvg($"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"100\" height=\"100\"><image width=\"20\" height=\"20\" clip=\"{clip}\" xlink:href=\"{square}\"/></svg>");

        //Assert
        Assert.Equal(green, CountGreen(svg));
    }

    private static int CountGreen(SKSvg svg)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(100, 100));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        svg.Draw(canvas);
        return Array.FindAll(bitmap.Pixels, pixel => pixel == new SKColor(0, 128, 0)).Length;
    }
}
