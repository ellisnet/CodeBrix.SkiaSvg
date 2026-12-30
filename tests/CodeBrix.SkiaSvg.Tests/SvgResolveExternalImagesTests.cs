using System.IO;
using SkiaSharp;
using CodeBrix.SvgParse;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

/// <summary>The switch of the parser is for the whole process, so nothing else runs beside this test.</summary>
[CollectionDefinition(nameof(SvgResolveExternalImagesTests), DisableParallelization = true)]
public sealed class SvgResolveExternalImagesCollection;

[Collection(nameof(SvgResolveExternalImagesTests))]
public sealed class SvgResolveExternalImagesTests
{
    [Theory]
    [InlineData(ExternalType.Local | ExternalType.Remote, 10000)]
    [InlineData(ExternalType.Local, 10000)]
    [InlineData(ExternalType.Remote, 0)]
    [InlineData(ExternalType.None, 0)]
    public void file_image_follows_the_switch_of_the_parser(ExternalType allowed, int green)
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("codebrix-svg-").FullName;
        var before = SvgDocument.ResolveExternalImages;
        try
        {
            SvgDocument.ResolveExternalImages = allowed;
            File.WriteAllText(Path.Combine(folder, "square.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"100\"><rect width=\"100\" height=\"100\" fill=\"#008000\"/></svg>");
            var path = Path.Combine(folder, "main.svg");
            File.WriteAllText(path, "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"100\" height=\"100\"><image width=\"100\" height=\"100\" xlink:href=\"square.svg\"/></svg>");
            using var svg = new SKSvg();

            //Act
            svg.Load(path);

            //Assert
            using var bitmap = new SKBitmap(new SKImageInfo(100, 100));
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.White);
            svg.Draw(canvas);
            Assert.Equal(green, CountGreen(bitmap));
        }
        finally
        {
            SvgDocument.ResolveExternalImages = before;
            Directory.Delete(folder, true);
        }
    }

    private static int CountGreen(SKBitmap bitmap)
    {
        var count = 0;
        foreach (var pixel in bitmap.Pixels)
        {
            count += pixel == new SKColor(0, 128, 0) ? 1 : 0;
        }

        return count;
    }
}
