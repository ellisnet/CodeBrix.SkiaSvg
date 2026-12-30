using CodeBrix.SkiaSvg.Tests.Common;
using SkiaSharp;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

/// <summary>A relative font-size is taken of the font size of the parent.</summary>
public class SvgFontSizeTests : SvgUnitTest
{
    [Theory]
    [InlineData("<g font-size=\"40\"><text y=\"60\" font-size=\"1.2em\">A</text></g>")]
    [InlineData("<g font-size=\"40\"><text y=\"60\" font-size=\"120%\">A</text></g>")]
    [InlineData("<g font-size=\"40\"><text y=\"60\" font-size=\"2.4ex\">A</text></g>")]
    [InlineData("<g font-size=\"40\"><g font-size=\"1.2em\"><text y=\"60\">A</text></g></g>")]
    [InlineData("<g font-size=\"40\"><g font-size=\"2em\"><text y=\"60\" font-size=\"0.6em\">A</text></g></g>")]
    [InlineData("<g font-size=\"40\"><g font-size=\"50%\"><g font-size=\"3em\"><text y=\"60\" font-size=\"80%\">A</text></g></g></g>")]
    [InlineData("<text y=\"60\" font-size=\"40\"><tspan font-size=\"1.2em\">A</tspan></text>")]
    [InlineData("<g font-size=\"40\"><text y=\"60\" font-size=\"50%\"><tspan font-size=\"2.4em\">A</tspan></text></g>")]
    [InlineData("<text y=\"60\" font-size=\"4em\">A</text>")] // of the 12 of a document that sets none
    public void relative_font_size_is_taken_of_the_parent(string body)
    {
        //Act
        var expected = Draw("<text y=\"60\" font-size=\"48\">A</text>");
        var other = Draw("<text y=\"60\" font-size=\"40\">A</text>");
        var actual = Draw(body);

        //Assert
        Assert.Equal(expected, actual);
        Assert.NotEqual(other, actual);
    }

    [Theory]
    [InlineData("<g font-size=\"40\"><g font-size=\"1.2em\"><rect width=\"1em\" height=\"1em\"/></g></g>")]
    [InlineData("<g font-size=\"40\"><rect font-size=\"120%\" width=\"1em\" height=\"2ex\"/></g>")]
    public void length_in_em_is_taken_of_the_font_size_of_the_element(string body)
    {
        //Act and assert
        Assert.Equal(Draw("<rect width=\"48\" height=\"48\"/>"), Draw(body));
    }

    private SKColor[] Draw(string body)
    {
        using var svg = new SKSvg();
        SetTypefaceProviders(svg.Settings);
        svg.FromSvg($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"80\" height=\"80\" font-family=\"Noto Sans\">{body}</svg>");
        using var bitmap = new SKBitmap(new SKImageInfo(80, 80, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        svg.Draw(canvas);
        return bitmap.Pixels;
    }
}
