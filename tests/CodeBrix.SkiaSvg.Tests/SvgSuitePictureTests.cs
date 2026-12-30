using System;
using CodeBrix.SkiaSvg.Tests.Common;
using SkiaSharp;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

/// <summary>
/// What the pictures of the W3C suite itself show and the Chrome pictures beside them do not. The rows of
/// W3CTestSuiteTests that depend on it are skipped, because they are compared with Chrome.
/// </summary>
public class SvgSuitePictureTests : SvgUnitTest
{
    private static readonly SKColor Green = new SKColor(0, 128, 0);

    [Theory]
    [InlineData("FillPaint", "fill=\"green\"")]
    [InlineData("StrokePaint", "fill=\"none\" stroke=\"green\"")]
    public void paint_of_a_filter_covers_the_whole_region(string input, string paint)
    {
        //Act: filters-composite-03-f, filters-overview-01-b to -03-b
        using var bitmap = Draw($"<filter id=\"f\" filterUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"100\" height=\"100\" color-interpolation-filters=\"sRGB\"><feOffset in=\"{input}\"/></filter><rect x=\"40\" y=\"40\" width=\"20\" height=\"20\" {paint} filter=\"url(#f)\"/>");

        //Assert
        Assert.Equal(10000, Array.FindAll(bitmap.Pixels, pixel => pixel == Green).Length);
    }

    [Fact]
    public void focal_point_outside_the_circle_is_moved_to_the_circle()
    {
        //Act: pservers-grad-13-b, pservers-grad-21-b; without the move the colours fill a cone that opens to the left
        using var bitmap = Draw("<radialGradient id=\"g\" cx=\"50%\" cy=\"50%\" r=\"20%\" fx=\"100%\" fy=\"50%\"><stop offset=\"0\" stop-color=\"black\"/><stop offset=\"1\" stop-color=\"black\" stop-opacity=\"0\"/></radialGradient><rect width=\"100\" height=\"100\" fill=\"url(#g)\"/>");

        //Assert
        for (var y = 0; y < 100; y++)
        {
            for (var x = 0; x < 100; x++)
            {
                var distance = Math.Sqrt(((x - 49.5) * (x - 49.5)) + ((y - 49.5) * (y - 49.5)));
                Assert.True(distance < 21 || bitmap.GetPixel(x, y).Alpha == 0, $"({x}, {y}) is outside the circle and painted");
            }
        }

        Assert.True(bitmap.GetPixel(66, 50).Alpha > 200);
    }

    [Fact]
    public void letters_of_vertical_text_stand_upright_when_the_document_says_so()
    {
        //Act: text-align-05-b, text-align-06-b
        using var bitmap = Draw("<text x=\"50\" y=\"5\" font-family=\"Noto Sans\" font-size=\"30\" writing-mode=\"tb\" glyph-orientation-vertical=\"0\">II</text>");

        //Assert: two upright strokes, one below the other, and a gap between them
        var rows = new bool[100];
        var (left, right) = (100, -1);
        for (var y = 0; y < 100; y++)
        {
            for (var x = 0; x < 100; x++)
            {
                if (bitmap.GetPixel(x, y).Alpha > 100)
                {
                    rows[y] = true;
                    (left, right) = (Math.Min(left, x), Math.Max(right, x));
                }
            }
        }

        var strokes = 0;
        for (var y = 1; y < 100; y++)
        {
            strokes += rows[y] && !rows[y - 1] ? 1 : 0;
        }

        Assert.Equal(2, strokes);
        Assert.InRange(right - left, 1, 14);
    }

    private SKBitmap Draw(string body)
    {
        using var svg = new SKSvg();
        SetTypefaceProviders(svg.Settings);
        svg.FromSvg($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"100\">{body}</svg>");
        var bitmap = new SKBitmap(new SKImageInfo(100, 100, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        svg.Draw(canvas);
        return bitmap;
    }
}
