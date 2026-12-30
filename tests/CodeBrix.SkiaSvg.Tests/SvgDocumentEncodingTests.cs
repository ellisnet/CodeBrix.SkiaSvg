using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
using SkiaSharp;
using CodeBrix.SkiaSvg.Tests.Common;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

/// <summary>Documents that are not UTF-8, on every way they reach the library.</summary>
public class SvgDocumentEncodingTests : SvgUnitTest
{
    // "Privet" in Cyrillic letters
    private const string Word = "\u041f\u0440\u0438\u0432\u0435\u0442";

    private static readonly Encoding s_cyrillic = CodePagesEncodingProvider.Instance.GetEncoding(1251);

    [Fact]
    public void row_of_the_suite_in_a_code_page_draws_like_its_utf8_twin()
    {
        //Arrange: e-svg-007, for which the suite has no reference picture
        var path = Path.Combine("..", "..", "..", "..", "..", "externals", "resvg", "tests", "svg", "e-svg-007.svg");
        var text = s_cyrillic.GetString(File.ReadAllBytes(path));
        Assert.Contains("encoding=\"Windows-1251\"", text);
        using var twin = new MemoryStream(Encoding.UTF8.GetBytes(text.Replace("Windows-1251", "UTF-8")));

        //Act
        var expected = Draw(svg => svg.Load(twin));
        var actual = Draw(svg => svg.Load(path));

        //Assert
        Assert.Equal(expected, actual);
        Assert.Contains(Word, text);
        Assert.NotEqual(Draw(svg => svg.FromSvg(text.Replace(Word, string.Empty))), actual);
    }

    [Theory]
    [InlineData(".svg", true)]
    [InlineData(".svg", false)]
    [InlineData(".svgz", true)]
    [InlineData(".svgz", false)]
    [InlineData(".xml", true)]
    [InlineData(".xml", false)]
    public void file_in_a_code_page_is_drawn(string extension, bool enableExternalResources)
    {
        //Arrange
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        var bytes = s_cyrillic.GetBytes(Document("windows-1251"));
        try
        {
            using (var file = File.Create(path))
            using (var stream = extension == ".svgz" ? new GZipStream(file, CompressionMode.Compress) : (Stream)file)
            {
                stream.Write(bytes);
            }

            //Act
            var actual = Draw(svg =>
            {
                svg.Settings.EnableExternalResources = enableExternalResources;
                svg.Load(path);
            });

            //Assert
            Assert.Equal(Draw(svg => svg.FromSvg(Document("utf-8"))), actual);
            Assert.True(CountInk(actual) > 100);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("data:image/svg+xml;base64,", "windows-1251")]
    [InlineData("data:image/svg+xml;charset=windows-1251;base64,", "windows-1251")]
    [InlineData("data:image/svg+xml;charset=windows-1251;base64,", "utf-8")]
    public void document_in_a_code_page_is_drawn_as_an_image(string prefix, string declared)
    {
        //Arrange
        var link = prefix + Convert.ToBase64String(s_cyrillic.GetBytes(Document(declared)));

        //Act
        var actual = Draw(svg => svg.FromSvg(Image(link)));

        //Assert
        Assert.Equal(Draw(svg => svg.FromSvg(Image("data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(Document("utf-8")))))), actual);
        Assert.True(CountInk(actual) > 100);
    }

    [Fact]
    public void xml_file_with_the_document_type_of_svg_is_drawn()
    {
        //Arrange
        const string documentType = "<!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd\">";
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            File.WriteAllText(path, Document("utf-8").Replace("?>", "?>" + documentType));

            //Act
            var actual = Draw(svg => svg.Load(path));

            //Assert
            Assert.Equal(Draw(svg => svg.FromSvg(Document("utf-8"))), actual);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void malformed_xml_file_is_refused()
    {
        //Arrange
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            File.WriteAllText(path, "<svg xmlns=\"http://www.w3.org/2000/svg\"><g></svg>");
            using var svg = new SKSvg();

            //Act
            var load = () => svg.Load(path);

            //Assert
            Assert.ThrowsAny<XmlException>(load);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string Document(string encoding)
        => $"""<?xml version="1.0" encoding="{encoding}"?><svg xmlns="http://www.w3.org/2000/svg" width="100" height="100"><text x="5" y="50" font-family="Noto Sans" font-size="24">{Word}</text></svg>""";

    private static string Image(string link)
        => $"""<svg xmlns="http://www.w3.org/2000/svg" width="100" height="100"><image href="{link}" width="100" height="100"/></svg>""";

    private static int CountInk(SKColor[] pixels) => Array.FindAll(pixels, pixel => pixel != SKColors.White).Length;

    private SKColor[] Draw(Action<SKSvg> load)
    {
        using var svg = new SKSvg();
        SetTypefaceProviders(svg.Settings);
        load(svg);
        using var bitmap = new SKBitmap(new SKImageInfo(200, 200));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        svg.Draw(canvas);
        return bitmap.Pixels;
    }
}
