using System;
using System.IO;
using SkiaSharp;
using CodeBrix.SkiaSvg.Model.Services;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

/// <summary>
/// A document gets the size of its viewBox where it has no width or height of its own, wherever the viewBox begins.
/// </summary>
public class SvgViewBoxSizeTests
{
    private static readonly SKColor Green = new SKColor(0, 128, 0);

    [Theory]
    [InlineData("-50 -50 100 100", "", 100, 100)]
    [InlineData("-50 -50 100 100", "width=\"60\" height=\"30\"", 60, 30)]
    [InlineData("-50 -50 100 100", "width=\"40\"", 40, 100)]
    [InlineData("-50 -50 100 100", "height=\"40\"", 100, 40)]
    [InlineData("10 10 100 100", "", 100, 100)]
    [InlineData("10 10 100 100", "width=\"60\" height=\"30\"", 60, 30)]
    [InlineData("10 10 100 100", "width=\"40\"", 40, 100)]
    [InlineData("10 10 100 100", "height=\"40\"", 100, 40)]
    [InlineData("-100 -100 100 100", "", 100, 100)]
    [InlineData("-100 -100 100 100", "width=\"60\" height=\"30\"", 60, 30)]
    [InlineData("-100 -100 100 100", "width=\"40\"", 40, 100)]
    [InlineData("-100 -100 100 100", "height=\"40\"", 100, 40)]
    [InlineData("-300 20 100 100", "", 100, 100)]
    [InlineData("0 0 100 100", "", 100, 100)]
    public void picture_has_the_size_of_the_viewBox_and_the_whole_content(string viewBox, string size, int width, int height)
    {
        //Arrange: the viewBox is green, its last tenth in both directions red, and nothing outside it may show
        var place = viewBox.Split(' ');
        var (x, y) = (int.Parse(place[0]), int.Parse(place[1]));
        using var svg = SKSvg.CreateFromSvg($"""
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="{viewBox}" {size} preserveAspectRatio="none">
              <rect x="{x - 100}" y="{y - 100}" width="300" height="300" fill="blue"/>
              <rect x="{x}" y="{y}" width="100" height="100" fill="#008000"/>
              <rect x="{x + 90}" y="{y + 90}" width="10" height="10" fill="red"/>
            </svg>
            """);
        using var saved = new MemoryStream();
        using var image = new MemoryStream();

        //Act
        using var bitmap = svg.Picture.ToBitmap(SKColors.White, 1f, 1f, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        Assert.True(svg.Save(saved, SKColors.White));
        Assert.True(svg.Picture.ToImage(image, SKColors.White, SKEncodedImageFormat.Png, 100, 1f, 1f, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb()));
        using var fromSave = SKBitmap.Decode(saved.ToArray());
        using var fromImage = SKBitmap.Decode(image.ToArray());
        using var fromDraw = new SKBitmap(width, height);
        using var canvas = new SKCanvas(fromDraw);
        svg.Draw(canvas);
        using var fromExtension = new SKBitmap(width, height);
        using var extensionCanvas = new SKCanvas(fromExtension);
        svg.Picture.Draw(SKColors.White, 1f, 1f, extensionCanvas);

        //Assert
        Assert.Equal(new SKRect(0, 0, width, height), svg.Picture.CullRect);
        foreach (var picture in new[] { bitmap, fromSave, fromImage, fromDraw, fromExtension })
        {
            Assert.Equal(width, picture.Width);
            Assert.Equal(height, picture.Height);
            Assert.Equal(Green, picture.GetPixel(0, 0));
            Assert.Equal(Green, picture.GetPixel(width - 1, 0));
            Assert.Equal(Green, picture.GetPixel(0, height - 1));
            Assert.Equal(Green, picture.GetPixel((width * 9 / 10) - 1, (height * 9 / 10) - 1));
            Assert.Equal(SKColors.Red, picture.GetPixel(width - 1, height - 1));
            Assert.Equal(SKColors.Red, picture.GetPixel(width * 9 / 10, height * 9 / 10));
        }
    }

    [Theory]
    [InlineData("width=\"50%\" height=\"50%\"", 50, 50)]
    [InlineData("width=\"200%\" height=\"200%\"", 200, 200)]
    [InlineData("width=\"50%\"", 50, 100)]
    [InlineData("width=\"50%\" height=\"40\"", 50, 40)]
    public void percentage_of_the_root_is_taken_of_the_viewBox_once(string size, int width, int height)
    {
        //Act: a green square that fills the viewBox, red around it
        using var svg = SKSvg.CreateFromSvg($"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="-20 0 100 100" {size} preserveAspectRatio="none">{Body}</svg>""");

        //Assert
        Assert.Equal(new SKRect(0, 0, width, height), svg.Picture.CullRect);
        Assert.Equal(width * height, CountGreen(svg, 1f));
    }

    [Theory]
    [InlineData("", 200, 100)]
    [InlineData("width=\"50%\" height=\"50%\"", 100, 50)]
    [InlineData("viewBox=\"0 0 10 10\" width=\"50%\" height=\"50%\" preserveAspectRatio=\"none\"", 100, 50)]
    public void percentage_of_the_root_is_taken_of_the_standalone_viewport(string attributes, int width, int height)
    {
        //Arrange
        using var svg = new SKSvg();
        svg.Settings.StandaloneViewport = new SKRect(0, 0, 200, 100);

        //Act
        svg.FromSvg($"""<svg xmlns="http://www.w3.org/2000/svg" {attributes}><rect width="100%" height="100%" fill="#008000"/></svg>""");

        //Assert
        Assert.Equal(new SKRect(0, 0, width, height), svg.Picture.CullRect);
        Assert.Equal(width * height, CountGreen(svg, 1f));
    }

    [Theory]
    [InlineData("width=\"50%\" height=\"50%\"")]
    [InlineData("viewBox=\"0 0 100 100\" width=\"50%\" height=\"50%\"")]
    public void document_without_an_outer_viewport_shows_its_whole_content(string attributes)
    {
        //Act
        using var svg = SKSvg.CreateFromSvg($"""<svg xmlns="http://www.w3.org/2000/svg" {attributes}><rect width="100" height="100" fill="#008000"/></svg>""");

        //Assert
        Assert.Equal((int)(svg.Picture.CullRect.Width * svg.Picture.CullRect.Height), CountGreen(svg, 1f));
    }

    [Theory]
    [InlineData("image")]
    [InlineData("feImage")]
    public void linked_document_with_a_size_in_percent_or_a_small_viewBox_fills_its_place(string element)
    {
        foreach (var root in new[] { "viewBox='0 0 100 100' width='50%' height='50%'", "viewBox='0 0 0.4 0.4'", "viewBox='-0.2 -0.2 0.4 0.4'" })
        {
            //Arrange
            var data = Uri.EscapeDataString($"<svg xmlns='http://www.w3.org/2000/svg' {root}><rect x='-100' y='-100' width='300' height='300' fill='#008000'/></svg>");
            var link = $"xlink:href=\"data:image/svg+xml,{data}\"";
            var body = element == "image"
                ? $"<image width=\"100\" height=\"100\" {link}/>"
                : $"<filter id=\"f\" x=\"0\" y=\"0\" width=\"1\" height=\"1\"><feImage {link}/></filter><rect width=\"100\" height=\"100\" filter=\"url(#f)\"/>";

            //Act
            using var svg = SKSvg.CreateFromSvg($"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"100\" height=\"100\">{body}</svg>");

            //Assert
            Assert.True(CountGreen(svg, 1f) == 10000, root);
        }
    }

    [Theory]
    [InlineData("viewBox=\"0 0 0.4 0.4\"", 0.4f, 0.4f)]
    [InlineData("viewBox=\"-0.2 -0.2 0.4 0.4\"", 0.4f, 0.4f)]
    [InlineData("viewBox=\"0 0 20 0.4\"", 20f, 0.4f)]
    [InlineData("viewBox=\"0 0 20 0.4\" width=\"30\"", 30f, 0.4f)]
    [InlineData("viewBox=\"0 0 100 100\" width=\"0.4\" height=\"0.4\"", 0.4f, 0.4f)]
    public void size_below_half_a_unit_is_drawn(string attributes, float width, float height)
    {
        //Act
        using var svg = SKSvg.CreateFromSvg($"""<svg xmlns="http://www.w3.org/2000/svg" {attributes} preserveAspectRatio="none"><rect x="-100" y="-100" width="300" height="300" fill="#008000"/></svg>""");

        //Assert
        Assert.Equal(new SKRect(0, 0, width, height), svg.Picture.CullRect);
        Assert.Equal((int)(width * 50f) * (int)(height * 50f), CountGreen(svg, 50f));
    }

    [Theory]
    [InlineData("50%", 2500)]
    [InlineData("0.3", 900)]
    [InlineData("0.75", 5625)]
    public void svg_inside_a_small_viewBox_keeps_its_exact_size(string size, int green)
    {
        //Act
        using var svg = SKSvg.CreateFromSvg($"""<svg xmlns="http://www.w3.org/2000/svg" width="100" height="100" viewBox="0 0 1 1"><svg width="{size}" height="{size}" viewBox="0 0 100 100"><rect width="100" height="100" fill="#008000"/></svg></svg>""");

        //Assert
        Assert.Equal(green, CountGreen(svg, 1f));
    }

    private const string Body = """<rect x="-120" y="-100" width="300" height="300" fill="red"/><rect x="-20" width="100" height="100" fill="#008000"/>""";

    private static int CountGreen(SKSvg svg, float scale)
    {
        using var bitmap = svg.Picture.ToBitmap(SKColors.White, scale, scale, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        return Array.FindAll(bitmap.Pixels, pixel => pixel == Green).Length;
    }

    [Fact]
    public void StandaloneViewport_gives_its_size_and_not_its_place()
    {
        //Arrange
        using var svg = new SKSvg();
        svg.Settings.StandaloneViewport = new SKRect(10, 20, 110, 70);

        //Act
        svg.FromSvg("""<svg xmlns="http://www.w3.org/2000/svg"><rect width="100%" height="100%" fill="#008000"/></svg>""");

        //Assert
        Assert.Equal(new SKRect(0, 0, 100, 50), svg.Picture.CullRect);
    }

    [Fact]
    public void GetDimensions_of_a_document_with_a_viewBox_is_its_size()
    {
        //Arrange
        var document = SvgService.FromSvg("""<svg xmlns="http://www.w3.org/2000/svg" viewBox="-50 10 100 80"/>""");

        //Act and assert
        Assert.Equal(new CodeBrix.SkiaSvg.ShimSkiaSharp.SKSize(100, 80), SvgService.GetDimensions(document));
    }
}
