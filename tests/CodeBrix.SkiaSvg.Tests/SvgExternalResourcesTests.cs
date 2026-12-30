using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
using SkiaSharp;
using CodeBrix.SkiaSvg.Model;
using CodeBrix.SkiaSvg.Model.Services;
using CodeBrix.SkiaSvg.Tests.Common;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

// What a document links to outside itself: SKSvgSettings.EnableExternalResources, the time limit, the schemes and the
// trace line. Every request goes to a server inside the test, no request leaves the machine.
public sealed class SvgExternalResourcesTests : IDisposable
{
    private const string GreenSquare = "<rect width=\"100\" height=\"100\" fill=\"#008000\"/>";

    private const string GreenDocument = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"100\">" + GreenSquare + "</svg>";

    private const string GreenElementDocument = "<svg xmlns=\"http://www.w3.org/2000/svg\"><rect id=\"r\" width=\"100\" height=\"100\" fill=\"#008000\"/></svg>";

    private const string SvgContentType = "image/svg+xml";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "CodeBrix.SkiaSvg.Tests-" + Guid.NewGuid().ToString("N"));

    public SvgExternalResourcesTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        SvgExternalResources.TestTimeLimit = null;
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void EnableExternalResources_is_true_by_default() =>
        Assert.True(new SKSvgSettings().EnableExternalResources);

    [Fact]
    public void clone_copies_EnableExternalResources()
    {
        //Arrange
        using var svg = new SKSvg();
        svg.Settings.EnableExternalResources = false;

        //Act
        using var clone = svg.Clone();

        //Assert
        Assert.False(clone.Settings.EnableExternalResources);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void web_image_is_drawn_when_enabled_and_not_requested_when_disabled(bool enabled)
    {
        //Arrange
        using var server = new LoopbackServer().Add("/green.png", "image/png", GreenPng());

        //Act
        var isGreen = IsGreen(Document(Image(server.Address + "green.png")), enabled);

        //Assert
        Assert.Equal(enabled, isGreen);
        Assert.Equal(enabled ? ["/green.png"] : [], server.Requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void file_image_is_drawn_when_enabled_and_not_when_disabled(bool enabled)
    {
        //Arrange
        File.WriteAllBytes(Path.Combine(_folder, "green.png"), GreenPng());
        var path = WriteDocument("main.svg", Document(Image("green.png")));

        //Act and assert
        Assert.Equal(enabled, IsGreen(svg => svg.Load(path), enabled));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void feImage_of_a_web_image_is_drawn_when_enabled_and_not_requested_when_disabled(bool enabled)
    {
        //Arrange
        using var server = new LoopbackServer().Add("/green.png", "image/png", GreenPng());
        var body = $"<filter id=\"f\" x=\"0\" y=\"0\" width=\"1\" height=\"1\"><feImage xlink:href=\"{server.Address}green.png\"/></filter><rect width=\"100\" height=\"100\" filter=\"url(#f)\"/>";

        //Act
        var isGreen = IsGreen(Document(body), enabled);

        //Assert
        Assert.Equal(enabled, isGreen);
        Assert.Equal(enabled ? ["/green.png"] : [], server.Requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void linked_svg_document_is_drawn_when_enabled_and_not_requested_when_disabled(bool enabled)
    {
        //Arrange
        using var server = new LoopbackServer().Add("/picture", SvgContentType + "; charset=utf-8", Utf8(GreenDocument));

        //Act
        var isGreen = IsGreen(Document(Image(server.Address + "picture")), enabled);

        //Assert
        Assert.Equal(enabled, isGreen);
        Assert.Equal(enabled ? ["/picture"] : [], server.Requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void element_of_another_file_is_drawn_when_enabled_and_not_when_disabled(bool enabled)
    {
        //Arrange
        WriteDocument("other.svg", GreenElementDocument);
        var path = WriteDocument("main.svg", Document("<use xlink:href=\"other.svg#r\"/>"));

        //Act and assert
        Assert.Equal(enabled, IsGreen(svg => svg.Load(path), enabled));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void element_of_another_web_document_is_requested_once_for_all_its_uses(bool enabled)
    {
        //Arrange
        using var server = new LoopbackServer().Add("/other.svg", SvgContentType, Utf8(GreenElementDocument));
        var body = $"<use xlink:href=\"{server.Address}other.svg#r\" width=\"1\"/><use xlink:href=\"{server.Address}other.svg#r\"/>";

        //Act
        var isGreen = IsGreen(Document(body), enabled);

        //Assert
        Assert.Equal(enabled, isGreen);
        Assert.Equal(enabled ? ["/other.svg"] : [], server.Requests);
    }

    [Fact]
    public void element_of_the_same_document_by_its_own_address_works_when_disabled()
    {
        //Arrange
        var path = WriteDocument("main.svg", Document("<defs><rect id=\"r\" width=\"100\" height=\"100\" fill=\"#008000\"/></defs><use xlink:href=\"main.svg#r\"/>"));

        //Act and assert
        Assert.True(IsGreen(svg => svg.Load(path), enabled: false));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void svg_font_of_another_file_is_not_opened_when_disabled(bool enabled)
    {
        //Arrange
        WriteDocument("font.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\"><defs><font id=\"f\" horiz-adv-x=\"1000\"><font-face font-family=\"F\" units-per-em=\"1000\"/><glyph unicode=\"A\" horiz-adv-x=\"1000\" d=\"M0 0H1000V1000H0Z\"/></font></defs></svg>");
        var path = WriteDocument("main.svg", Document("<defs><font-face font-family=\"Linked\"><font-face-src><font-face-uri xlink:href=\"font.svg#f\"/></font-face-src></font-face></defs><text x=\"0\" y=\"100\" font-family=\"Linked\" font-size=\"100\" fill=\"#008000\">A</text>"));

        //Act and assert
        // Only the linked font draws the letter as a full square.
        Assert.Equal(enabled, IsGreen(svg => svg.Load(path), enabled));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void import_of_a_style_sheet_is_read_when_enabled_and_not_when_disabled(bool enabled, bool fromReader)
    {
        //Arrange
        File.WriteAllText(Path.Combine(_folder, "style.css"), "rect { fill: #008000 }");
        var path = WriteDocument("main.svg", Document("<style>@import url(style.css);</style><rect width=\"100\" height=\"100\"/>"));

        //Act
        var isGreen = IsGreen(
            svg =>
            {
                using var reader = XmlReader.Create(path);
                _ = fromReader ? svg.Load(reader) : svg.Load(path);
                Assert.Equal(path, svg.SourceDocument.BaseUri.LocalPath); // the document knows its address in every case
            },
            enabled);

        //Assert
        Assert.Equal(enabled, isGreen);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void links_inside_a_linked_document_follow_the_setting(bool enabled)
    {
        //Arrange
        using var server = new LoopbackServer()
            .Add("/inner.png", "image/png", GreenPng())
            .Add("/outer.svg", SvgContentType, Utf8(Document(Image("inner.png"))));
        var inlined = "data:image/svg+xml;base64," + Convert.ToBase64String(Utf8(Document(Image(server.Address + "inner.png"))));

        //Act
        var isGreenByAddress = IsGreen(Document(Image(server.Address + "outer.svg")), enabled);
        var isGreenInlined = IsGreen(Document(Image(inlined)), enabled);

        //Assert
        Assert.Equal(enabled, isGreenByAddress);
        Assert.Equal(enabled, isGreenInlined);
        Assert.Equal(enabled ? ["/outer.svg", "/inner.png", "/inner.png"] : [], server.Requests);
    }

    [Fact]
    public void data_links_work_when_disabled()
    {
        //Arrange
        var picture = "data:image/png;base64," + Convert.ToBase64String(GreenPng());
        var document = "data:image/svg+xml;base64," + Convert.ToBase64String(Utf8(GreenDocument));

        //Act and assert
        Assert.True(IsGreen(Document(Image(picture)), enabled: false));
        Assert.True(IsGreen(Document(Image(document)), enabled: false));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void animation_target_in_another_document_is_never_requested(bool enabled)
    {
        //Arrange
        using var server = new LoopbackServer().Add("/other.svg", SvgContentType, Utf8(GreenElementDocument));
        var body = $"{GreenSquare}<set xlink:href=\"{server.Address}other.svg#r\" attributeName=\"fill\" to=\"red\"/>";

        //Act
        var isGreen = IsGreen(Document(body), enabled);

        //Assert
        Assert.True(isGreen);
        Assert.Empty(server.Requests);
    }

    [Theory]
    [InlineData("ftp")]
    [InlineData("gopher")]
    public void refused_scheme_is_traced_and_the_rest_is_drawn(string scheme)
    {
        //Arrange
        var address = $"{scheme}://127.0.0.1/{Guid.NewGuid():N}";
        using var trace = new TraceRecorder(address);

        //Act
        var isGreen = IsGreen(Document($"{Image(address + ".png")}<use xlink:href=\"{address}.svg#r\"/>{GreenSquare}"), enabled: true);

        //Assert
        Assert.True(isGreen);
        Assert.Equal(
            [
                Line(address + ".png", "System.NotSupportedException: Only http, https and file addresses are fetched."),
                Line(address + ".svg", "System.NotSupportedException: Only http, https and file addresses are fetched.")
            ],
            trace.Lines);
    }

    [Fact]
    public void missing_page_is_traced_once_for_two_uses()
    {
        //Arrange
        using var server = new LoopbackServer();
        using var trace = new TraceRecorder(server.Address);
        var image = Image(server.Address + "missing.png#part");

        //Act
        var isGreen = IsGreen(Document(image + image + GreenSquare), enabled: true);

        //Assert
        Assert.True(isGreen);
        var line = Assert.Single(trace.Lines);
        Assert.StartsWith(Line(server.Address + "missing.png", "System.Net.Http.HttpRequestException: ").TrimEnd(')'), line);
        Assert.Contains("404", line);
        Assert.Equal(["/missing.png"], server.Requests);
    }

    [Fact]
    public void missing_file_is_traced_and_the_rest_is_drawn()
    {
        //Arrange
        using var trace = new TraceRecorder(new Uri(_folder).AbsoluteUri);
        var path = WriteDocument("main.svg", Document($"{Image("missing.png")}<use xlink:href=\"missing.svg#r\"/>{GreenSquare}"));

        //Act
        var isGreen = IsGreen(svg => svg.Load(path), enabled: true);

        //Assert
        Assert.True(isGreen);
        Assert.Equal(2, trace.Lines.Length);
        Assert.Contains("/missing.png (System.IO.FileNotFoundException: ", trace.Lines[0]);
        Assert.Contains("/missing.svg (System.IO.FileNotFoundException: ", trace.Lines[1]);
    }

    [Fact]
    public void server_that_never_answers_is_given_up_after_the_limit_and_asked_once()
    {
        //Arrange
        using var server = new LoopbackServer().AddSilence("/silent.svg");
        using var trace = new TraceRecorder(server.Address);
        SvgExternalResources.TestTimeLimit = TimeSpan.FromSeconds(0.5);
        var use = $"<use xlink:href=\"{server.Address}silent.svg#r\"/>";

        //Act
        var isGreen = IsGreen(Document(use + use + Image(server.Address + "silent.svg") + GreenSquare), enabled: true);

        //Assert
        Assert.True(isGreen);
        Assert.Equal([Line(server.Address + "silent.svg", "System.TimeoutException: No complete answer in 0.5 seconds.")], trace.Lines);
        Assert.Equal(["/silent.svg"], server.Requests);
    }

    [Fact]
    public void server_that_stops_in_the_middle_is_given_up_after_the_limit()
    {
        //Arrange
        using var server = new LoopbackServer().AddUnfinished("/unfinished.png", "image/png", GreenPng());
        using var trace = new TraceRecorder(server.Address);
        SvgExternalResources.TestTimeLimit = TimeSpan.FromSeconds(0.5);

        //Act
        var isGreen = IsGreen(Document(Image(server.Address + "unfinished.png")), enabled: true);

        //Assert
        Assert.False(isGreen);
        Assert.Equal([Line(server.Address + "unfinished.png", "System.TimeoutException: No complete answer in 0.5 seconds.")], trace.Lines);
    }

    [Fact]
    public void redirect_is_followed()
    {
        //Arrange
        using var server = new LoopbackServer().Add("/green.png", "image/png", GreenPng()).AddRedirect("/moved.png", "/green.png");

        //Act and assert
        Assert.True(IsGreen(Document(Image(server.Address + "moved.png")), enabled: true));
        Assert.Equal(["/moved.png", "/green.png"], server.Requests);
    }

    [Fact]
    public void content_that_is_no_picture_is_traced()
    {
        //Arrange
        using var server = new LoopbackServer().Add("/page.png", "text/html", Utf8("<html></html>"));
        using var trace = new TraceRecorder(server.Address);

        //Act
        var isGreen = IsGreen(Document(Image(server.Address + "page.png") + GreenSquare), enabled: true);

        //Assert
        Assert.True(isGreen);
        Assert.Equal([Line(server.Address + "page.png", "System.IO.InvalidDataException: The data is not a picture this library can read.")], trace.Lines);
    }

    [Fact]
    public void address_in_the_trace_has_no_user_name_or_password()
    {
        //Arrange
        using var server = new LoopbackServer();
        using var trace = new TraceRecorder(server.Address);

        //Act
        IsGreen(Document(Image(server.Address.Replace("http://", "http://somebody:secret@", StringComparison.Ordinal) + "missing.png")), enabled: true);

        //Assert
        var line = Assert.Single(trace.Lines);
        Assert.DoesNotContain("somebody", line);
        Assert.DoesNotContain("secret", line);
    }

    [Fact]
    public void nothing_is_traced_when_disabled()
    {
        //Arrange
        using var server = new LoopbackServer();
        using var trace = new TraceRecorder(server.Address);
        using var fileTrace = new TraceRecorder(new Uri(_folder).AbsoluteUri);
        var path = WriteDocument("main.svg", Document($"{Image(server.Address + "missing.png")}{Image("missing.png")}<use xlink:href=\"{server.Address}missing.svg#r\"/><use xlink:href=\"missing.svg#r\"/>{GreenSquare}"));

        //Act
        var isGreen = IsGreen(svg => svg.Load(path), enabled: false);

        //Assert
        Assert.True(isGreen);
        Assert.Empty(trace.Lines);
        Assert.Empty(fileTrace.Lines);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public void exception_of_a_trace_listener_does_not_leave_the_load()
    {
        //Arrange
        using var server = new LoopbackServer();
        using var trace = new TraceRecorder(server.Address) { Throws = true };

        //Act
        var isGreen = IsGreen(Document(Image(server.Address + "missing.png") + GreenSquare), enabled: true);

        //Assert
        Assert.True(isGreen);
        Assert.Single(trace.Lines);
    }

    [Fact]
    public void two_instances_do_not_share_the_setting()
    {
        //Arrange
        using var server = new LoopbackServer().Add("/other.svg", SvgContentType, Utf8(GreenElementDocument));
        var text = Document($"<use xlink:href=\"{server.Address}other.svg#r\"/>");
        var document = SvgService.FromSvg(text);

        //Act and assert
        Assert.False(IsGreen(text, enabled: false));
        Assert.True(IsGreen(text, enabled: true));
        Assert.True(IsGreen(svg => svg.FromSvgDocument(document), enabled: true));
        Assert.False(IsGreen(svg => svg.FromSvgDocument(document), enabled: false), "what another instance fetched is not used either");
        Assert.True(IsGreen(svg => svg.FromSvgDocument(document), enabled: true));
    }

    [Fact]
    public void a_failed_address_is_tried_again_by_the_next_load()
    {
        //Arrange
        using var server = new LoopbackServer();
        var text = Document(Image(server.Address + "green.png"));

        //Act and assert
        Assert.False(IsGreen(text, enabled: true));
        server.Add("/green.png", "image/png", GreenPng());
        Assert.True(IsGreen(text, enabled: true));
        Assert.Equal(["/green.png", "/green.png"], server.Requests);
    }

    [Fact]
    public void a_failed_address_is_tried_again_by_the_next_static_call()
    {
        //Arrange
        using var server = new LoopbackServer();
        var document = SvgService.FromSvg(Document(Image(server.Address + "green.png")));
        var model = new SkiaModel(new SKSvgSettings());
        var loader = new SkiaSvgAssetLoader(model);

        //Act
        using var before = SKSvg.ToPicture(document, model, loader);
        server.Add("/green.png", "image/png", GreenPng());
        using var after = SKSvg.ToPicture(document, model, loader);
        SvgSceneRuntime.TryCompile(document, loader, DrawAttributes.None, out var scene);
        using var compiled = model.ToSKPicture(scene.CreateModel());

        //Assert
        Assert.Equal(0, CountGreen(before));
        Assert.Equal(10000, CountGreen(after));
        Assert.Equal(10000, CountGreen(compiled));
        Assert.Equal(["/green.png", "/green.png", "/green.png"], server.Requests);
    }

    [Fact]
    public void a_failed_address_is_tried_again_by_a_mutation_and_traced_once()
    {
        //Arrange
        using var server = new LoopbackServer();
        using var trace = new TraceRecorder(server.Address);
        using var svg = new SKSvg();
        svg.FromSvg(Document($"<image id=\"i\" width=\"100\" height=\"100\" xlink:href=\"{server.Address}green.png\"/>"));

        //Act
        svg.ApplyRetainedSceneMutationById("i");
        server.Add("/green.png", "image/png", GreenPng());
        svg.ApplyRetainedSceneMutationById("i");
        using var picture = svg.CreateRetainedSceneGraphPicture();

        //Assert
        Assert.Equal(10000, CountGreen(picture));
        Assert.Single(trace.Lines);
    }

    [Theory]
    [InlineData("first", "second")]
    [InlineData("same", "same")]
    public void svg_fonts_of_a_document_inside_another_are_its_own(string outerFamily, string innerFamily)
    {
        //Arrange
        var inner = "data:image/svg+xml;base64," + Convert.ToBase64String(Utf8(Document(Font(innerFamily, "M0 0H1000V1000H0Z") + Letter(innerFamily, 100))));

        //Act
        var green = CountGreen(svg => svg.FromSvg(Document(Font(outerFamily, "M0 0Z") + Letter(outerFamily, 10) + Image(inner))), enabled: true);

        //Assert
        Assert.Equal(10000, green); // the letter of the inner font is a full square
    }

    [Theory]
    [InlineData("other.svg")]
    [InlineData("")]
    public void escaped_id_is_found(string address)
    {
        //Arrange
        WriteDocument("other.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\"><rect id=\"\u00E9\" width=\"100\" height=\"100\" fill=\"#008000\"/></svg>");
        var path = WriteDocument("main.svg", Document($"<defs><rect id=\"\u00E9\" width=\"100\" height=\"100\" fill=\"#008000\"/></defs><use xlink:href=\"{address}#%C3%A9\"/>"));

        //Act and assert
        Assert.True(IsGreen(svg => svg.Load(path), enabled: true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void address_that_is_no_document_can_be_a_picture_and_the_reverse(bool imageFirst)
    {
        //Arrange
        using var server = new LoopbackServer()
            .Add("/green.png", "image/png", GreenPng())
            .Add("/other", "text/plain", Utf8(GreenElementDocument));
        using var trace = new TraceRecorder(server.Address);
        string Both(string page) => imageFirst
            ? Image(server.Address + page) + $"<use xlink:href=\"{server.Address}{page}#r\"/>"
            : $"<use xlink:href=\"{server.Address}{page}#r\"/>" + Image(server.Address + page);

        //Act and assert
        Assert.True(IsGreen(Document(Both("green.png")), enabled: true), "it is a picture");
        Assert.True(IsGreen(Document(Both("other")), enabled: true), "it is a document, but not one an image finds by its type");
        Assert.Equal(2, trace.Lines.Length); // one line for each address
    }

    [Fact]
    public void animation_target_by_the_own_address_of_the_document_works()
    {
        //Arrange
        var path = WriteDocument("main.svg", Document("<rect id=\"r\" width=\"100\" height=\"100\" fill=\"red\"/><set xlink:href=\"main.svg#r\" attributeName=\"fill\" to=\"#008000\"/>"));

        //Act and assert
        Assert.True(IsGreen(svg => svg.Load(path), enabled: false));
    }

    [Theory]
    [InlineData("main.svg")]
    [InlineData("other.svg")]
    public void markers_that_use_each_other_by_address_do_not_stop_the_load(string address)
    {
        //Arrange: the cycle never comes back to the first link, "#m", in the same form
        WriteDocument("other.svg", Document("<marker id=\"m\" markerWidth=\"9\" markerHeight=\"9\"><path d=\"M0 0H9\" marker-start=\"url(main.svg#m)\"/></marker>"));
        var path = WriteDocument("main.svg", Document($"<marker id=\"m\" markerWidth=\"9\" markerHeight=\"9\"><path d=\"M0 0H9\" marker-start=\"url({address}#m)\"/></marker><path d=\"M0 0H9\" marker-start=\"url(#m)\"/>" + GreenSquare));

        //Act and assert
        Assert.True(IsGreen(svg => svg.Load(path), enabled: true));
    }

    [Theory]
    [InlineData("<image width=\"10\" height=\"10\" xlink:href=\"http://\"/>")]
    [InlineData("<image width=\"10\" height=\"10\" xlink:href=\"a.png\" xml:base=\"http://\"/>")]
    [InlineData("<filter id=\"f\"><feImage xlink:href=\"http://\"/></filter><rect width=\"10\" height=\"10\" filter=\"url(#f)\"/>")]
    [InlineData("<filter id=\"f\"><feImage xlink:href=\"a.png\" xml:base=\"http://\"/></filter><rect width=\"10\" height=\"10\" filter=\"url(#f)\"/>")]
    public void address_that_is_no_uri_does_not_stop_the_load(string body)
    {
        //Arrange
        var path = WriteDocument("main.svg", Document(body + GreenSquare));

        //Act and assert
        Assert.True(IsGreen(svg => svg.Load(path), enabled: true));
        Assert.True(IsGreen(Document(body + GreenSquare), enabled: false));
    }

    [Theory]
    [InlineData("a%20b.svg")]
    [InlineData("a b.svg")]
    public void escaped_link_is_found_when_the_document_was_loaded_from_a_path(string link)
    {
        //Arrange
        WriteDocument("a b.svg", Document("<g id=\"r\">" + GreenSquare + "</g>"));
        var image = WriteDocument("image.svg", Document(Image(link)));
        var use = WriteDocument("use.svg", Document($"<use xlink:href=\"{link}#r\"/>"));

        //Act and assert
        Assert.True(IsGreen(svg => svg.Load(image), enabled: true));
        Assert.True(IsGreen(svg => svg.Load(use), enabled: true));
    }

    [Theory]
    [InlineData("a.svgz", "image/svg+xml\r\nContent-Encoding: gzip")]
    [InlineData("a.svgz", "image/svg+xml")]
    [InlineData("a.svgz", "application/octet-stream")]
    [InlineData("a.svg", "image/svg+xml\r\nContent-Encoding: gzip")]
    [InlineData("a", "image/svg+xml")]
    public void compressed_svg_is_unpacked_however_the_server_names_it(string name, string contentType)
    {
        //Arrange
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            gzip.Write(Utf8(Document("<g id=\"r\">" + GreenSquare + "</g>")));
        }

        using var server = new LoopbackServer().Add("/" + name, contentType, packed.ToArray());

        //Act and assert
        Assert.True(IsGreen(Document(Image(server.Address + name)), enabled: true));
        Assert.True(IsGreen(Document($"<use xlink:href=\"{server.Address}{name}#r\"/>"), enabled: true));
    }

    private static string Font(string family, string letter) =>
        $"<defs><font horiz-adv-x=\"1000\"><font-face font-family=\"{family}\" units-per-em=\"1000\"/><glyph unicode=\"A\" horiz-adv-x=\"1000\" d=\"{letter}\"/></font></defs>";

    private static string Letter(string family, int size) =>
        $"<text x=\"0\" y=\"100\" font-family=\"{family}\" font-size=\"{size}\" fill=\"#008000\">A</text>";

    private static string Document(string body) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"100\" height=\"100\">{body}</svg>";

    private static string Image(string link) => $"<image width=\"100\" height=\"100\" xlink:href=\"{link}\"/>";

    private static string Line(string address, string failure) =>
        $"CodeBrix.SkiaSvg: a link of the document could not be fetched, and what uses it is left out: {address} ({failure})";

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    private static byte[] GreenPng()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(10, 10));
        bitmap.Erase(new SKColor(0, 128, 0));
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private string WriteDocument(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, text);
        return path;
    }

    private static bool IsGreen(string text, bool enabled) => IsGreen(svg => svg.FromSvg(text), enabled);

    private static bool IsGreen(Action<SKSvg> load, bool enabled) => CountGreen(load, enabled) == 10000;

    private static int CountGreen(Action<SKSvg> load, bool enabled)
    {
        using var svg = new SKSvg();
        svg.Settings.EnableExternalResources = enabled;
        load(svg);
        return CountGreen(svg.Picture);
    }

    private static int CountGreen(SKPicture picture)
    {
        using var srgb = SKColorSpace.CreateSrgb();
        using var bitmap = picture.ToBitmap(SKColors.Transparent, 1f, 1f, SKColorType.Rgba8888, SKAlphaType.Unpremul, srgb);
        if (bitmap is null)
        {
            return 0; // a picture without any drawing has no size
        }

        var count = 0;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y) == new SKColor(0, 128, 0))
                {
                    count++;
                }
            }
        }

        return count;
    }
}
