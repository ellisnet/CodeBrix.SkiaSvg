using System;
using System.IO;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

public class SvgFontTextRendererTests
{
    private const string MissingExternalFontSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="200" height="60">
          <defs>
            <font-face font-family="MissingSvgFont">
              <font-face-src>
                <font-face-uri xlink:href="no-such-font.svg#ascii" />
              </font-face-src>
            </font-face>
          </defs>
          <text x="10" y="40" font-family="MissingSvgFont, sans-serif" font-size="24" fill="black">Fallback</text>
        </svg>
        """;

    [Fact]
    public void load_with_missing_external_svg_font_document_falls_back_and_renders()
    {
        //Arrange
        var directory = Path.Combine(Path.GetTempPath(), "CodeBrix.SkiaSvg.Tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var svgPath = Path.Combine(directory, "missing-font.svg");
            File.WriteAllText(svgPath, MissingExternalFontSvg);
            using var svg = new SKSvg();

            //Act
            using var picture = svg.Load(svgPath);

            //Assert
            Assert.NotNull(picture);
            Assert.NotNull(svg.Model);
            Assert.Equal(200f, svg.Picture.CullRect.Width);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
