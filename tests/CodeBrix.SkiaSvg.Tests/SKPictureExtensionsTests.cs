using System;
using System.IO;
using System.Text;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

public class SKPictureExtensionsTests
{
    private const string SmallSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" width="20" height="10">
          <rect width="20" height="10" fill="red" />
        </svg>
        """;

    [Fact]
    public void ToXps_to_stream_returns_false_where_skia_has_no_xps_backend()
    {
        //Arrange
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Skia has an XPS backend on Windows.");
        using var svg = SKSvg.CreateFromSvg(SmallSvg);
        using var stream = new MemoryStream();

        //Act
        var written = svg.Picture.ToXps(stream, SkiaSharp.SKColors.White, 1f, 1f);

        //Assert
        Assert.False(written);
        Assert.Equal(0L, stream.Length);
    }

    [Fact]
    public void ToXps_to_path_returns_false_and_creates_no_file_where_skia_has_no_xps_backend()
    {
        //Arrange
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Skia has an XPS backend on Windows.");
        using var svg = SKSvg.CreateFromSvg(SmallSvg);
        var path = Path.Combine(Path.GetTempPath(), "CodeBrix.SkiaSvg.Tests-" + Guid.NewGuid().ToString("N") + ".xps");

        //Act
        var written = svg.Picture.ToXps(path, SkiaSharp.SKColors.White, 1f, 1f);

        //Assert
        Assert.False(written);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void ToPdf_to_stream_writes_a_pdf_document()
    {
        //Arrange
        using var svg = SKSvg.CreateFromSvg(SmallSvg);
        using var stream = new MemoryStream();

        //Act
        var written = svg.Picture.ToPdf(stream, SkiaSharp.SKColors.White, 1f, 1f);

        //Assert
        Assert.True(written);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(stream.ToArray(), 0, 5));
    }
}
