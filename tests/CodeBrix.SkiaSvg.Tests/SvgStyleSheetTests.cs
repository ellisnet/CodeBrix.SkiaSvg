using System;
using System.IO;
using System.Text;
using SkiaSharp;
using CodeBrix.SkiaSvg.Model;
using CodeBrix.SkiaSvg.Tests.Common;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

/// <summary>
/// Styles, style sheets, colors and the words of font-size as the parser reads them, by the picture that comes of it:
/// each document is drawn beside another one that says the same with plain attributes.
/// </summary>
public class SvgStyleSheetTests : SvgUnitTest
{
    private const string Definitions = """
        <linearGradient id="g"><stop class="s" offset="0"/></linearGradient>
        <mask id="m"><rect width="50" height="100" fill="white"/></mask>
        <clipPath id="c"><rect width="30" height="100"/></clipPath>
        <filter id="f"><feFlood flood-color="green"/></filter>
        """;

    [Theory]
    [InlineData("underline")]
    [InlineData("overline")]
    [InlineData("line-through")]
    [InlineData("underline overline")]
    public void text_decoration_in_a_style_is_drawn(string decoration)
    {
        //Act
        using var plain = Draw(Text(string.Empty));
        using var attribute = Draw(Text($"text-decoration=\"{decoration}\""));
        using var style = Draw(Text($"style=\"text-decoration: {decoration}\""));
        using var styleOfCss3 = Draw(Text($"style=\"text-decoration: {decoration} dotted red\""));
        using var sheet = Draw($"<style>text {{ text-decoration: {decoration} }}</style>" + Text(string.Empty));

        //Assert: the color and the style of the line, of CSS 3, have no effect
        Assert.NotEqual(plain.Pixels, attribute.Pixels);
        Assert.Equal(attribute.Pixels, style.Pixels);
        Assert.Equal(attribute.Pixels, styleOfCss3.Pixels);
        Assert.Equal(attribute.Pixels, sheet.Pixels);
    }

    [Theory]
    [InlineData("""<style>.s { STOP-COLOR: green }</style><rect width="100" height="100" fill="url(#g)"/>""", """<rect width="100" height="100" fill="green"/>""")]
    [InlineData("""<rect width="100" height="100" style="MASK: url(#m)"/>""", """<rect width="100" height="100" mask="url(#m)"/>""")]
    [InlineData("""<rect width="100" height="100" style="CLIP-PATH: url(#c)"/>""", """<rect width="100" height="100" clip-path="url(#c)"/>""")]
    [InlineData("""<rect width="100" height="100" style="Filter: url(#f)"/>""", """<rect width="100" height="100" filter="url(#f)"/>""")]
    [InlineData("""<style>rect { mask: url(#m) }</style><rect width="100" height="100"/>""", """<rect width="100" height="100" mask="url(#m)"/>""")]
    [InlineData("""<style>g { mask: url(#m) !important }</style><g><rect width="100" height="100"/></g>""", """<g mask="url(#m)"><rect width="100" height="100"/></g>""")]
    [InlineData("""<style>a { clip-path: url(#c); opacity: 0.5 }</style><a><rect width="100" height="100"/></a>""", """<a clip-path="url(#c)" opacity="0.5"><rect width="100" height="100"/></a>""")]
    [InlineData("""<style>text { writing-mode: tb }</style><text x="50" y="5" font-family="Noto Sans" font-size="20">Text</text>""", """<text x="50" y="5" writing-mode="tb" font-family="Noto Sans" font-size="20">Text</text>""")]
    [InlineData("""<style>text { direction: rtl }</style><text x="90" y="50" font-family="Noto Sans" font-size="20">Text</text>""", """<text x="90" y="50" direction="rtl" font-family="Noto Sans" font-size="20">Text</text>""")]
    public void property_of_svg_only_works_in_a_style_sheet_and_in_capitals(string document, string same)
        => ShouldDrawTheSame(document, same);

    [Theory]
    [InlineData("""<style>rect { fill: green !important }</style><rect width="100" height="100" style="fill: red"/>""")]
    [InlineData("""<style>rect { fill: green ! IMPORTANT } #r { fill: red }</style><rect id="r" width="100" height="100"/>""")]
    [InlineData("""<style>rect { fill: red !important }</style><rect width="100" height="100" style="fill: green !important"/>""")]
    [InlineData("""<rect width="100" height="100" style="fill: green; fill: nonsense"/>""")]
    [InlineData("""<style>rect,, g { fill: red }</style><rect width="100" height="100" fill="green"/>""")]
    [InlineData("""<style>[a]b { fill: red } > rect { fill: red } rect:not() { fill: red } rect { fill: green }</style><rect width="100" height="100"/>""")]
    [InlineData("""<style>rect { fill: green } @media (min-width:) { rect { fill: red } }</style><rect width="100" height="100"/>""")]
    [InlineData("""<style>rect:not(.a) { fill: red }</style><rect class="a" width="100" height="100" fill="green"/>""")]
    [InlineData("""<g><style>rect:nth-child(2) { fill: green }</style><rect width="100" height="100" fill="red" display="none"/></g><g><rect width="100" height="100" fill="red"/><rect width="100" height="100" fill="red"/></g>""")]
    [InlineData("""<style>svg > rect { fill: green }</style><rect width="100" height="100"/>""")]
    [InlineData("""<style>:root { fill: green }</style><rect width="100" height="100"/>""")]
    public void declaration_that_wins_the_cascade_is_drawn(string document)
        => ShouldDrawTheSame(document, """<rect width="100" height="100" fill="green"/>""");

    [Fact]
    public void important_in_the_style_sheet_of_the_caller_wins_over_the_document()
    {
        //Arrange
        using var svg = new SKSvg();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Document("""<rect width="100" height="100" style="fill: red"/>""")));

        //Act
        svg.Load(stream, new SvgParameters(null, "rect { fill: green !important }"));

        //Assert
        using var bitmap = Draw(svg);
        Assert.Equal(new SKColor(0, 128, 0), bitmap.GetPixel(50, 50));
    }

    [Fact]
    public void rule_for_svg_applies_to_the_document_but_does_not_set_its_size()
    {
        //Arrange
        using var svg = new SKSvg();

        //Act
        svg.FromSvg("""<svg xmlns="http://www.w3.org/2000/svg" width="24" height="16"><style>svg { width: 100%; height: 50px; fill: green }</style><rect width="24" height="16"/></svg>""");

        //Assert
        Assert.Equal(new SKRect(0, 0, 24, 16), svg.Picture.CullRect);
        using var bitmap = Draw(svg);
        Assert.Equal(new SKColor(0, 128, 0), bitmap.GetPixel(12, 8));
    }

    [Theory]
    [InlineData("medium", 12)]
    [InlineData("large", 14.4)]
    [InlineData("x-large", 17.28)]
    [InlineData("xx-large", 20.736)]
    [InlineData("small", 10)]
    [InlineData("x-small", 8.3333)]
    [InlineData("xx-small", 6.9444)]
    [InlineData("larger", 48)]
    [InlineData("smaller", 33.333332)]
    public void word_of_font_size_is_a_size(string word, double size)
    {
        //Arrange: the seven words do not depend on the 40 of the group, the two others do
        var expected = FormattableString.Invariant($"<text y=\"60\" font-family=\"Noto Sans\" font-size=\"{size}\">Text</text>");

        //Act
        using var attribute = Draw($"""<g font-size="40"><text y="60" font-family="Noto Sans" font-size="{word}">Text</text></g>""");
        using var style = Draw($"""<g font-size="40"><text y="60" font-family="Noto Sans" style="font-size: {word}">Text</text></g>""");
        using var animated = Draw($"""<g font-size="40"><text y="60" font-family="Noto Sans" font-size="5">Text<set attributeName="font-size" to="{word}"/></text></g>""");
        using var number = Draw(expected);

        //Assert
        // The size of a word can differ from the number in the last digit, and CoreText draws the edges of the letters differently then.
        var limit = OperatingSystem.IsMacOS() ? 16 : 3;
        Assert.True(Difference(attribute, number) <= limit);
        Assert.True(Difference(style, number) <= limit);
        Assert.True(Difference(animated, number) <= limit);
        Assert.True(Array.Exists(number.Pixels, pixel => pixel != SKColors.White));
    }

    [Theory]
    [InlineData("""<rect width="100" height="100" fill="green icc-color(profile, 0.1, 0.2)"/>""", "green")]
    [InlineData("""<style>.s { stop-color: #008000 icc-color(profile, 1) }</style><rect width="100" height="100" fill="url(#g)"/>""", "green")]
    [InlineData("""<rect width="100" height="100" fill="url(#none) green icc-color(profile, 1)"/>""", "green")]
    [InlineData("""<rect width="100" height="100" fill="HSL(480deg, 100%, 25.1%)"/>""", "green")]
    [InlineData("""<rect width="100" height="100" fill="RGB(0%, 50.2%, 0%)"/>""", "green")]
    [InlineData("""<rect width="100" height="100" fill="hsla(120, 100%, 25.1%, 0.5)"/>""", "rgba(0, 128, 0, 0.5)")]
    [InlineData("""<linearGradient id="h"><stop stop-color="currentColor"/></linearGradient><rect width="100" height="100" fill="url(#h)"/>""", "black")]
    public void color_is_drawn(string document, string color)
        => ShouldDrawTheSame(document, $"""<rect width="100" height="100" fill="{color}"/>""");

    [Fact]
    public void marker_with_a_unit_in_its_orient_is_turned()
        => ShouldDrawTheSame(Marker("0.25turn"), Marker("90"));

    private static string Marker(string orient)
        => $"""<marker id="k" orient="{orient}" markerWidth="20" markerHeight="20" markerUnits="userSpaceOnUse"><rect width="20" height="5"/></marker><path d="M50 50H60" marker-start="url(#k)"/>""";

    private static string Text(string attributes)
        => $"""<text x="5" y="50" font-family="Noto Sans" font-size="20" {attributes}>Text</text>""";

    private void ShouldDrawTheSame(string document, string same)
    {
        //Act
        using var first = Draw(document);
        using var second = Draw(same);

        //Assert
        Assert.True(Difference(first, second) <= 1);
        Assert.True(Array.Exists(second.Pixels, pixel => pixel != SKColors.White));
    }

    private static int Difference(SKBitmap first, SKBitmap second)
    {
        var (a, b) = (first.Pixels, second.Pixels);
        var difference = 0;
        for (var i = 0; i < a.Length; i++)
        {
            difference = Math.Max(difference, Math.Max(Math.Abs(a[i].Red - b[i].Red), Math.Max(Math.Abs(a[i].Green - b[i].Green), Math.Abs(a[i].Blue - b[i].Blue))));
        }

        return difference;
    }

    private static string Document(string body)
        => $"""<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="100" height="100">{Definitions}{body}</svg>""";

    private SKBitmap Draw(string body)
    {
        using var svg = new SKSvg();
        SetTypefaceProviders(svg.Settings);
        svg.FromSvg(Document(body));
        return Draw(svg);
    }

    private static SKBitmap Draw(SKSvg svg)
    {
        var bitmap = new SKBitmap(new SKImageInfo(100, 100));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        svg.Draw(canvas);
        return bitmap;
    }
}
