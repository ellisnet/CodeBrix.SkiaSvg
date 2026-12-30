using CodeBrix.SvgParse;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

/// <summary>Keeps the tests that set SvgDocument.CssCompliantColors away from the others: it holds for the whole process.</summary>
[CollectionDefinition(nameof(CssCompliantColorsTests), DisableParallelization = true)]
public class CssCompliantColorsCollection
{
}

[Collection(nameof(CssCompliantColorsTests))]
public class CssCompliantColorsTests
{
    [Theory]
    [InlineData("a-fill-047", 0.022)]
    public void css_compliant_colors(string name, double errorThreshold)
    {
        //Arrange
        var previous = SvgDocument.CssCompliantColors;
        try
        {
            SvgDocument.CssCompliantColors = true;

            //Act, Assert
            new resvgTests().TestImpl(name, errorThreshold);
        }
        finally
        {
            SvgDocument.CssCompliantColors = previous;
        }
    }
}
