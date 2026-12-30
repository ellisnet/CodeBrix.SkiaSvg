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
    public void ToPdf_throws_the_exception_of_a_stream_that_cannot_be_written()
    {
        //Arrange
        using var svg = SKSvg.CreateFromSvg(SmallSvg);
        var stream = new MemoryStream();
        stream.Dispose();

        //Act
        Action write = () => svg.Picture.ToPdf(stream, SkiaSharp.SKColors.White, 1f, 1f);

        //Assert
        Assert.Throws<ObjectDisposedException>(write);
    }

    [Fact]
    public void ToPdf_says_when_the_file_cannot_be_opened_or_is_full()
    {
        //Arrange
        const string Full = "/dev/full";
        Assert.SkipUnless(File.Exists(Full), "This platform has no file that is always full.");
        using var svg = SKSvg.CreateFromSvg(SmallSvg);

        //Act
        var opened = svg.Picture.ToPdf(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "file.pdf"), SkiaSharp.SKColors.White, 1f, 1f);
        Action write = () => svg.Picture.ToPdf(Full, SkiaSharp.SKColors.White, 1f, 1f);

        //Assert
        Assert.False(opened);
        Assert.Throws<IOException>(write);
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

    [Fact]
    public void ToSvg_throws_the_exception_of_a_stream_that_cannot_be_written()
    {
        //Arrange
        using var svg = SKSvg.CreateFromSvg(SmallSvg);
        var stream = new MemoryStream();
        stream.Dispose();

        //Act
        Action write = () => svg.Picture.ToSvg(stream, SkiaSharp.SKColors.White, 1f, 1f);

        //Assert
        Assert.Throws<ObjectDisposedException>(write);
    }

    [Fact]
    public void ToSvg_to_path_returns_false_when_the_file_cannot_be_opened()
    {
        //Arrange
        using var svg = SKSvg.CreateFromSvg(SmallSvg);
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "file.svg");

        //Act
        var written = svg.Picture.ToSvg(path, SkiaSharp.SKColors.White, 1f, 1f);

        //Assert
        Assert.False(written);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void ToSvg_to_path_throws_when_the_file_cannot_be_written_completely()
    {
        //Arrange
        const string Full = "/dev/full";
        Assert.SkipUnless(File.Exists(Full), "This platform has no file that is always full.");
        using var svg = SKSvg.CreateFromSvg(SmallSvg);

        //Act
        Action write = () => svg.Picture.ToSvg(Full, SkiaSharp.SKColors.White, 1f, 1f);

        //Assert
        Assert.Throws<IOException>(write);
    }

    [Fact]
    public void ToSvg_to_path_and_to_stream_write_the_same_document()
    {
        //Arrange
        using var svg = SKSvg.CreateFromSvg(SmallSvg);
        using var stream = new MemoryStream();
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".svg");
        try
        {
            //Act
            var toStream = svg.Picture.ToSvg(stream, SkiaSharp.SKColors.White, 1f, 1f);
            var toPath = svg.Picture.ToSvg(path, SkiaSharp.SKColors.White, 1f, 1f);

            //Assert
            Assert.True(toStream);
            Assert.True(toPath);
            Assert.Equal(stream.ToArray(), File.ReadAllBytes(path));
            using var again = SKSvg.CreateFromStream(new MemoryStream(stream.ToArray()));
            Assert.Equal(200, CountRed(ToBitmap(again, 1f)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(-20, -10, 1f, 40, 30)]
    [InlineData(-20, 0, 2f, 80, 60)]
    [InlineData(0, -10, 1.5f, 60, 45)]
    [InlineData(-20, -10, 0.99f, 40, 30)]
    public void picture_that_does_not_begin_at_the_origin_is_moved_there(int x, int y, float scale, int width, int height)
    {
        //Arrange: no size and no viewBox, so the picture has the bounds of the rectangle
        using var svg = SKSvg.CreateFromSvg($"<svg xmlns=\"http://www.w3.org/2000/svg\"><rect x=\"{x}\" y=\"{y}\" width=\"40\" height=\"30\" fill=\"red\"/></svg>");
        using var png = new MemoryStream();
        using var exported = new MemoryStream();

        //Act
        using var bitmap = ToBitmap(svg, scale);
        Assert.True(svg.Save(png, SkiaSharp.SKColors.White, scaleX: scale, scaleY: scale));
        Assert.True(svg.Picture.ToSvg(exported, SkiaSharp.SKColors.White, 1f, 1f));

        //Assert
        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        Assert.True(CountRed(bitmap) >= (width - 1) * (height - 1));
        using var saved = SkiaSharp.SKBitmap.Decode(png.ToArray());
        Assert.Equal(width, saved.Width);
        Assert.Equal(CountRed(bitmap), CountRed(saved));
        using var again = SKSvg.CreateFromStream(new MemoryStream(exported.ToArray()));
        Assert.Equal(1200, CountRed(ToBitmap(again, 1f)));
    }

    [Theory]
    [InlineData("width=\"20.5\" height=\"10\"", 20, 10)]
    [InlineData("viewBox=\"-20 -10 40 30\" width=\"40\" height=\"30\"", 40, 30)]
    [InlineData("viewBox=\"0 0 40 30\"", 40, 30)]
    public void picture_of_a_document_with_a_size_or_viewBox_is_drawn_as_before(string attributes, int width, int height)
    {
        //Arrange
        using var svg = SKSvg.CreateFromSvg($"<svg xmlns=\"http://www.w3.org/2000/svg\" {attributes}><rect x=\"-20\" y=\"-10\" width=\"80\" height=\"60\" fill=\"red\"/></svg>");

        //Act
        using var bitmap = ToBitmap(svg, 1f);

        //Assert
        Assert.Equal(width, bitmap.Width);
        Assert.Equal(height, bitmap.Height);
        Assert.Equal(width * height, CountRed(bitmap));
    }

    private static SkiaSharp.SKBitmap ToBitmap(SKSvg svg, float scale) =>
        svg.Picture.ToBitmap(SkiaSharp.SKColors.White, scale, scale, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Premul, SkiaSharp.SKColorSpace.CreateSrgb());

    private static int CountRed(SkiaSharp.SKBitmap bitmap)
    {
        var count = 0;
        foreach (var pixel in bitmap.Pixels)
        {
            count += pixel == SkiaSharp.SKColors.Red ? 1 : 0;
        }

        return count;
    }
}
