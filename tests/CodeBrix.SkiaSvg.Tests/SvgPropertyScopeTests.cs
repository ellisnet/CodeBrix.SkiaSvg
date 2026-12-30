using System;
using SkiaSharp;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

/// <summary>
/// Which elements a property applies to: SVG 1.1, 11.5 (display, visibility), 14.3.5 (clip-path), 14.4 (mask), 14.5
/// (opacity) and 15.4 (filter). Each document is a green square of 100 by 100; the element in question has one property.
/// </summary>
public class SvgPropertyScopeTests
{
    private const string Square = """<rect width="100" height="100" fill="green"/>""";

    // The left half, the left half, and a blue flood.
    private const string Definitions = """
        <defs>
          <clipPath id="C"><rect width="50" height="100"/></clipPath>
          <mask id="K" maskUnits="userSpaceOnUse" x="0" y="0" width="100" height="100"><rect width="50" height="100" fill="white"/></mask>
          <filter id="F" filterUnits="userSpaceOnUse" x="0" y="0" width="100" height="100"><feFlood flood-color="blue"/></filter>
        </defs>
        """;

    // The numbers are the green pixels with clip-path, mask, filter, opacity, display and visibility, in this order.
    [Theory]
    [InlineData("g", $"<g {{0}}>{Square}</g>", 5000, 5000, 0, 0, 0, 0)]
    [InlineData("a", $"<a {{0}}>{Square}</a>", 5000, 5000, 0, 0, 0, 0)]
    [InlineData("switch", $"<switch {{0}}>{Square}</switch>", 5000, 5000, 0, 0, 0, 0)]
    [InlineData("svg inside", $"<svg width=\"100\" height=\"100\" {{0}}>{Square}</svg>", 5000, 5000, 0, 0, 0, 0)]
    [InlineData("svg of a use", $"<defs><svg id=\"u\" width=\"100\" height=\"100\" {{0}}>{Square}</svg></defs><use xlink:href=\"#u\"/>", 5000, 5000, 0, 0, 0, 0)]
    [InlineData("symbol", $"<symbol id=\"u\" {{0}}>{Square}</symbol><use xlink:href=\"#u\" width=\"100\" height=\"100\"/>", 5000, 5000, 0, 0, 0, 0)]
    [InlineData("use", $"<defs><g id=\"u\">{Square}</g></defs><use xlink:href=\"#u\" {{0}}/>", 5000, 5000, 0, 0, 0, 0)]
    [InlineData("rect", "<rect width=\"100\" height=\"100\" fill=\"green\" {0}/>", 5000, 5000, 0, 0, 0, 0)]
    [InlineData("marker", $"<marker id=\"m\" markerUnits=\"userSpaceOnUse\" markerWidth=\"100\" markerHeight=\"100\" {{0}}>{Square}</marker><path d=\"M0 0H1\" marker-start=\"url(#m)\"/>", 5000, 5000, 0, 0, 10000, 0)]
    [InlineData("mask", "<mask id=\"m\" maskUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"100\" height=\"100\" {0}><rect width=\"100\" height=\"100\" fill=\"white\"/></mask><rect width=\"100\" height=\"100\" fill=\"green\" mask=\"url(#m)\"/>", 5000, 5000, 10000, 10000, 10000, 0)]
    [InlineData("clipPath", $"<clipPath id=\"m\" {{0}}><rect width=\"100\" height=\"100\"/></clipPath><rect width=\"100\" height=\"100\" fill=\"green\" clip-path=\"url(#m)\"/>", 5000, 10000, 10000, 10000, 10000, 0)]
    [InlineData("pattern", $"<pattern id=\"m\" patternUnits=\"userSpaceOnUse\" width=\"100\" height=\"100\" {{0}}>{Square}</pattern><rect width=\"100\" height=\"100\" fill=\"url(#m)\"/>", 5000, 5000, 0, 0, 10000, 0)]
    [InlineData("a around a tspan", "<defs><font horiz-adv-x=\"1000\"><font-face font-family=\"F\" units-per-em=\"1000\"/><glyph unicode=\"A\" horiz-adv-x=\"1000\" d=\"M0 0H1000V1000H0Z\"/></font></defs><text y=\"100\" font-family=\"F\" font-size=\"100\" fill=\"green\"><a {0}><tspan>A</tspan></a></text>", 10000, 10000, 10000, 10000, 0, 0)]
    public void property_has_an_effect_on_the_elements_it_applies_to(string element, string body, int clipPath, int mask, int filter, int opacity, int display, int visibility)
    {
        //Act and assert
        Check("", 10000);
        Check("clip-path=\"url(#C)\"", clipPath);
        Check("mask=\"url(#K)\"", mask);
        Check("filter=\"url(#F)\"", filter);
        Check("opacity=\"0.5\"", opacity);
        Check("display=\"none\"", display);
        Check("visibility=\"hidden\"", visibility);

        void Check(string property, int expected)
        {
            var count = CountGreen(Definitions + string.Format(body, property), "");
            Assert.True(expected == count, $"{element} with '{property}': {count}, not {expected}");
        }
    }

    [Theory]
    [InlineData("x=\"5\" y=\"3\" width=\"20\" height=\"20\" patternUnits=\"userSpaceOnUse\"")]
    [InlineData("width=\"20\" height=\"20\" patternUnits=\"userSpaceOnUse\" viewBox=\"0 0 40 40\" patternTransform=\"rotate(20)\"")]
    [InlineData("width=\"0.25\" height=\"0.25\"")]
    public void property_of_a_pattern_is_the_one_of_a_group_around_its_content(string attributes)
    {
        //Arrange
        const string content = "<rect width=\"14\" height=\"14\" fill=\"green\"/><circle cx=\"15\" cy=\"15\" r=\"5\" fill=\"red\"/>";
        const string definitions = """
            <clipPath id="C" clipPathUnits="objectBoundingBox"><rect width="0.5" height="0.7"/></clipPath>
            <mask id="K"><rect width="12" height="20" fill="gray"/></mask>
            <filter id="F"><feGaussianBlur stdDeviation="3"/></filter>
            """;

        foreach (var property in new[] { "clip-path=\"url(#C)\"", "mask=\"url(#K)\"", "filter=\"url(#F)\"", "opacity=\"0.5\"", "opacity=\"0.5\" clip-path=\"url(#C)\" mask=\"url(#K)\" filter=\"url(#F)\"" })
        {
            //Act
            using var onPattern = Draw($"{definitions}<pattern id=\"p\" {attributes} {property}>{content}</pattern><rect width=\"100\" height=\"100\" fill=\"url(#p)\"/>");
            using var onGroup = Draw($"{definitions}<pattern id=\"p\" {attributes}><g {property}>{content}</g></pattern><rect width=\"100\" height=\"100\" fill=\"url(#p)\"/>");
            using var inherited = Draw($"{definitions}<pattern id=\"q\" {attributes}>{content}</pattern><pattern id=\"p\" xlink:href=\"#q\" {property}/><rect width=\"100\" height=\"100\" fill=\"url(#q)\"/><rect width=\"100\" height=\"100\" fill=\"url(#p)\"/>");
            using var plain = Draw($"{definitions}<pattern id=\"p\" {attributes}>{content}</pattern><rect width=\"100\" height=\"100\" fill=\"url(#p)\"/>");

            //Assert
            Assert.True(Difference(onPattern, onGroup) <= 1, property);
            Assert.True(Difference(onPattern, plain) > 50, property);
            Assert.True(CountInk(inherited) > 0);
        }
    }

    [Fact]
    public void property_of_a_pattern_is_not_inherited_through_its_link()
    {
        //Act: the first pattern has the content and an opacity, the second one only a link to it
        using var bitmap = Draw($"<pattern id=\"q\" patternUnits=\"userSpaceOnUse\" width=\"100\" height=\"100\" opacity=\"0.5\">{Square}</pattern><pattern id=\"p\" xlink:href=\"#q\"/><rect width=\"50\" height=\"100\" fill=\"url(#q)\"/><rect x=\"50\" width=\"50\" height=\"100\" fill=\"url(#p)\"/>");

        //Assert
        Assert.InRange((int)bitmap.GetPixel(25, 50).Red, 126, 129);
        Assert.Equal(new SKColor(0, 128, 0), bitmap.GetPixel(75, 50));
    }

    [Fact]
    public void properties_of_the_outermost_svg_have_an_effect()
    {
        //Act and assert
        Assert.Equal(5000, CountGreen(Definitions + Square, "clip-path=\"url(#C)\""));
        Assert.Equal(5000, CountGreen(Definitions + Square, "mask=\"url(#K)\""));
        Assert.Equal(0, CountGreen(Definitions + Square, "filter=\"url(#F)\""));
        Assert.Equal(0, CountGreen(Definitions + Square, "opacity=\"0.5\""));
        Assert.Equal(0, CountGreen(Definitions + Square, "display=\"none\""));
        Assert.Equal(0, CountGreen(Definitions + Square, "visibility=\"hidden\""));
    }

    private static int Difference(SKBitmap first, SKBitmap second)
    {
        var difference = 0;
        for (var y = 0; y < 100; y++)
        {
            for (var x = 0; x < 100; x++)
            {
                var (a, b) = (first.GetPixel(x, y), second.GetPixel(x, y));
                difference = Math.Max(difference, Math.Max(Math.Abs(a.Red - b.Red), Math.Max(Math.Abs(a.Green - b.Green), Math.Abs(a.Blue - b.Blue))));
            }
        }

        return difference;
    }

    private static int CountInk(SKBitmap bitmap) => Array.FindAll(bitmap.Pixels, pixel => pixel != SKColors.White).Length;

    private static int CountGreen(string body, string root)
    {
        using var bitmap = Draw(body, root);
        return Array.FindAll(bitmap.Pixels, pixel => pixel == new SKColor(0, 128, 0)).Length;
    }

    private static SKBitmap Draw(string body, string root = "")
    {
        using var svg = new SKSvg();
        svg.FromSvg($"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"100\" height=\"100\" {root}>{body}</svg>");
        var bitmap = new SKBitmap(new SKImageInfo(100, 100));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        svg.Draw(canvas);
        return bitmap;
    }
}
