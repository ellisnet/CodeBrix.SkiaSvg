using CodeBrix.SkiaSvg.Model.Services;
using CodeBrix.SkiaSvg.ShimSkiaSharp;
using Xunit;

using CodeBrix.SvgParse;
namespace CodeBrix.SkiaSvg.Tests.Model; //Was previously: namespace Svg.Model.UnitTests;

public class PaintingServiceTests
{
    [Theory]
    [InlineData(SvgFontWeight.W100, SvgFontWeight.Bolder, SvgFontWeight.Normal)]
    [InlineData(SvgFontWeight.W500, SvgFontWeight.Bolder, SvgFontWeight.Bold)]
    [InlineData(SvgFontWeight.W800, SvgFontWeight.Bolder, SvgFontWeight.W900)]
    [InlineData(SvgFontWeight.W900, SvgFontWeight.Bolder, SvgFontWeight.W900)]
    [InlineData(SvgFontWeight.W100, SvgFontWeight.Lighter, SvgFontWeight.W100)]
    [InlineData(SvgFontWeight.W300, SvgFontWeight.Lighter, SvgFontWeight.W100)]
    [InlineData(SvgFontWeight.W400, SvgFontWeight.Lighter, SvgFontWeight.W100)]
    [InlineData(SvgFontWeight.W600, SvgFontWeight.Lighter, SvgFontWeight.Normal)]
    [InlineData(SvgFontWeight.W800, SvgFontWeight.Lighter, SvgFontWeight.Bold)]
    [InlineData(SvgFontWeight.W900, SvgFontWeight.Lighter, SvgFontWeight.Bold)]
    public void ResolveFontWeight_UsesBrowserRelativeWeightTable(
        SvgFontWeight parentWeight,
        SvgFontWeight requestedWeight,
        SvgFontWeight expectedWeight)
    {
        var document = SvgDocument.FromSvg<SvgDocument>($$"""
            <svg xmlns="http://www.w3.org/2000/svg">
              <text id="parent" font-weight="{{parentWeight}}">
                <tspan id="child" font-weight="{{requestedWeight}}">Text</tspan>
              </text>
            </svg>
            """);

        var child = Assert.IsType<SvgTextSpan>(document.GetElementById("child"));

        Assert.Equal(expectedWeight, PaintingService.ResolveFontWeight(child, child.FontWeight));
    }

    [Fact]
    public void ResolveFontWeight_Inherit_UsesComputedParentWeight()
    {
        var parent = new SvgTextSpan
        {
            FontWeight = SvgFontWeight.Bold
        };
        var child = new SvgTextSpan
        {
            FontWeight = SvgFontWeight.Inherit
        };

        parent.Children.Add(child);

        Assert.Equal(SvgFontWeight.W700, PaintingService.ResolveFontWeight(child, SvgFontWeight.Inherit));
    }

    [Theory]
    [InlineData(SvgFontWeight.Bolder, SvgFontWeight.Bold)]
    [InlineData(SvgFontWeight.Lighter, SvgFontWeight.W100)]
    public void resolve_font_weight_of_an_inherited_relative_weight_is_the_one_of_the_parent(SvgFontWeight weight, SvgFontWeight expected)
    {
        //Arrange
        var document = SvgDocument.FromSvg<SvgDocument>($$"""
            <svg xmlns="http://www.w3.org/2000/svg">
              <text font-weight="{{weight}}">
                <tspan><tspan id="child">Text</tspan></tspan>
              </text>
            </svg>
            """);
        var child = (SvgTextSpan)document.GetElementById("child");

        //Act and assert
        Assert.Equal(expected, PaintingService.ResolveFontWeight(child, child.FontWeight));
    }

    [Theory]
    [InlineData("normal", "wider", SvgFontStretch.SemiExpanded)]
    [InlineData("normal", "narrower", SvgFontStretch.SemiCondensed)]
    [InlineData("expanded", "wider", SvgFontStretch.ExtraExpanded)]
    [InlineData("ultra-expanded", "wider", SvgFontStretch.UltraExpanded)]
    [InlineData("semi-condensed", "wider", SvgFontStretch.Normal)]
    [InlineData("semi-expanded", "narrower", SvgFontStretch.Normal)]
    [InlineData("ultra-condensed", "narrower", SvgFontStretch.UltraCondensed)]
    [InlineData("condensed", "inherit", SvgFontStretch.Condensed)]
    [InlineData("condensed", "expanded", SvgFontStretch.Expanded)]
    public void resolve_font_stretch_takes_one_step_from_the_parent(string parentStretch, string requestedStretch, SvgFontStretch expected)
    {
        //Arrange
        var document = SvgDocument.FromSvg<SvgDocument>($$"""
            <svg xmlns="http://www.w3.org/2000/svg">
              <g font-stretch="{{parentStretch}}">
                <text id="child" font-stretch="{{requestedStretch}}">Text<tspan id="grandchild">Text</tspan></text>
              </g>
            </svg>
            """);
        var child = (SvgText)document.GetElementById("child");
        var grandchild = (SvgTextSpan)document.GetElementById("grandchild");

        //Act and assert
        Assert.Equal(expected, PaintingService.ResolveFontStretch(child, child.FontStretch));
        Assert.Equal(expected, PaintingService.ResolveFontStretch(grandchild, grandchild.FontStretch));
    }

    [Fact]
    public void font_stretch_wider_reaches_the_typeface_of_the_text()
    {
        //Arrange
        var document = SvgDocument.FromSvg<SvgDocument>("""
            <svg xmlns="http://www.w3.org/2000/svg"><g font-stretch="condensed"><text id="child" font-stretch="narrower">Text</text></g></svg>
            """);
        var paint = new SKPaint();

        //Act
        PaintingService.SetPaintText((SvgText)document.GetElementById("child"), SKRect.Empty, paint);

        //Assert
        Assert.Equal(SKFontStyleWidth.ExtraCondensed, paint.Typeface.FontWidth);
    }
}
