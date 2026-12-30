using System.Threading.Tasks;
using CodeBrix.SvgParse;
using SkiaSharp;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

// Documents whose resources reference themselves, directly or through a cycle. Before the cycle
// guards several of these overflowed the stack, which ends the test process; every guard involved
// is bounded (a visited set, a nesting limit and a stack-headroom check), so a regression fails a
// test instead. The gradient cases recurse inside CodeBrix.SvgParse, where no guard here can bound
// them, so those tests first prove the cycle is detected and neutralized and only then render.
public class ReferenceCycleRenderingTests
{
    private const string Header = "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"100\" height=\"100\" viewBox=\"0 0 100 100\">";

    private static SKBitmap Render(string body)
    {
        using var svg = new SKSvg();
        svg.FromSvg(Header + body + "</svg>");
        Assert.NotNull(svg.Picture);
        return svg.Picture.ToBitmap(SKColors.Transparent, 1f, 1f, SKColorType.Rgba8888, SKAlphaType.Unpremul, svg.Settings.Srgb);
    }

    // Green content, anti-aliased edges included
    private static int CountGreenPixels(SKBitmap bitmap)
    {
        var count = 0;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Alpha > 0 && pixel.Green > 60 && pixel.Red < 80 && pixel.Blue < 80)
                {
                    count++;
                }
            }
        }

        return count;
    }

    [Fact]
    public void marker_cycle_that_does_not_lead_back_to_the_first_marker_renders()
    {
        //Arrange
        const string marker = "<marker id=\"{0}\" markerWidth=\"9\" markerHeight=\"9\" markerUnits=\"userSpaceOnUse\"><path d=\"M0 0H9V9H0Z\" marker-start=\"url(#{1})\" fill=\"#008000\"/></marker>";
        var markers = string.Format(marker, "a", "b") + string.Format(marker, "b", "c") + string.Format(marker, "c", "b");

        //Act
        using var bitmap = Render(markers + "<path d=\"M50 50H90\" marker-start=\"url(#a)\"/><rect width=\"10\" height=\"10\" fill=\"#008000\"/>");

        //Assert
        Assert.True(CountGreenPixels(bitmap) >= 100, "the rest of the document is drawn");
    }

    private static void AssertGradientCycleIsNeutralized(string body, string gradientId, string targetId)
    {
        var document = SvgDocument.FromSvg<SvgDocument>(Header + body + "</svg>");
        var gradient = Assert.IsAssignableFrom<SvgGradientServer>(document.GetElementById(gradientId));
        var target = Assert.IsAssignableFrom<SvgVisualElement>(document.GetElementById(targetId));

        Assert.True(SvgScenePaintingService.GetGradientChain(gradient, target, out _), "the href cycle is detected");
        var flattened = SvgScenePaintingService.GetAcyclicGradient(gradient, target);
        Assert.NotSame(gradient, flattened);
        Assert.Null(flattened.InheritGradient);
        Assert.False(SvgScenePaintingService.GetGradientChain(flattened, target, out _), "the copy has no cycle");
    }

    [Fact]
    public void pattern_filled_with_itself_paints_the_cyclic_fill_as_none()
    {
        //Arrange: the inner rect's fill closes the cycle, so only its stroke is drawn
        const string body = """
            <pattern id="p" patternUnits="userSpaceOnUse" width="20" height="20">
              <rect x="2" y="2" width="16" height="16" fill="url(#p)" stroke="#008000" stroke-width="2"/>
            </pattern>
            <rect width="100" height="100" fill="url(#p)"/>
            """;

        //Act
        using var bitmap = Render(body);

        //Assert
        Assert.Equal(new SKColor(0, 128, 0, 255), bitmap.GetPixel(2, 10));
        Assert.Equal(0, bitmap.GetPixel(10, 10).Alpha);
    }

    [Fact]
    public void pattern_cycle_uses_the_fallback_color_of_the_cyclic_reference()
    {
        //Arrange
        const string body = """
            <pattern id="p" patternUnits="userSpaceOnUse" width="20" height="20">
              <rect width="20" height="20" fill="url(#p) #ff0000"/>
            </pattern>
            <rect width="100" height="100" fill="url(#p)"/>
            """;

        //Act
        using var bitmap = Render(body);

        //Assert
        Assert.Equal(new SKColor(255, 0, 0, 255), bitmap.GetPixel(50, 50));
    }

    [Theory]
    [InlineData("""
        <pattern id="a" patternUnits="userSpaceOnUse" width="20" height="20"><rect width="10" height="10" fill="url(#b)" stroke="#008000"/></pattern>
        <pattern id="b" patternUnits="userSpaceOnUse" width="20" height="20"><rect width="10" height="10" fill="url(#a)" stroke="#008000"/></pattern>
        <rect width="100" height="100" fill="url(#a)"/>
        """)]
    [InlineData("""
        <pattern id="a" xlink:href="#b" patternUnits="userSpaceOnUse" width="20" height="20"/>
        <pattern id="b" patternUnits="userSpaceOnUse" width="20" height="20"><rect width="10" height="10" fill="url(#a)" stroke="#008000"/></pattern>
        <rect width="100" height="100" fill="url(#a)"/>
        """)]
    [InlineData("""
        <pattern id="p" patternUnits="userSpaceOnUse" width="20" height="20"><path d="M0 0 L10 10" stroke="#008000" marker-start="url(#m)"/></pattern>
        <marker id="m" markerWidth="10" markerHeight="10"><rect width="10" height="10" fill="url(#p)"/></marker>
        <rect width="100" height="100" fill="url(#p)"/>
        """)]
    [InlineData("""
        <pattern id="p" patternUnits="userSpaceOnUse" width="20" height="20"><use xlink:href="#r"/></pattern>
        <rect id="r" width="20" height="20" fill="url(#p)" stroke="#008000"/>
        """)]
    public void pattern_reference_cycles_through_other_resources_render(string body)
    {
        //Act
        using var bitmap = Render(body);

        //Assert
        Assert.True(CountGreenPixels(bitmap) > 0);
    }

    [Fact]
    public void pattern_cycle_through_a_mask_masks_the_content_away()
    {
        //Arrange: the mask's content is painted with the pattern being compiled, so that fill is
        //none, the mask is empty and the masked pattern content is hidden
        const string body = """
            <pattern id="p" patternUnits="userSpaceOnUse" width="20" height="20"><rect width="10" height="10" fill="#008000" mask="url(#m)"/></pattern>
            <mask id="m"><rect width="100" height="100" fill="url(#p)"/></mask>
            <rect width="100" height="100" fill="url(#p)"/>
            <rect x="90" y="90" width="10" height="10" fill="#008000"/>
            """;

        //Act
        using var bitmap = Render(body);

        //Assert
        Assert.Equal(0, bitmap.GetPixel(5, 5).Alpha);
        Assert.Equal(new SKColor(0, 128, 0, 255), bitmap.GetPixel(95, 95));
    }

    [Fact]
    public void marker_cycle_through_a_use_element_compiles()
    {
        //Arrange: the marker's content uses the path that the marker marks
        const string body = """
            <marker id="m" markerWidth="20" markerHeight="20" markerUnits="userSpaceOnUse"><use xlink:href="#p"/><rect width="5" height="5" fill="#008000"/></marker>
            <path id="p" d="M10 10 L90 90" stroke="#000000" marker-start="url(#m)"/>
            """;
        using var svg = new SKSvg();

        //Act
        svg.FromSvg(Header + body + "</svg>");

        //Assert
        Assert.NotNull(svg.Picture);
    }

    [Fact(Timeout = 30000)]
    public async Task pattern_href_chain_that_loops_back_mid_chain_ends()
    {
        //Arrange: a -> b -> c -> b used to loop for ever; the chain ends at the repeat, so a
        //takes c's size and content
        const string body = """
            <pattern id="a" xlink:href="#b"/>
            <pattern id="b" xlink:href="#c"/>
            <pattern id="c" xlink:href="#b" patternUnits="userSpaceOnUse" width="20" height="20"><rect width="10" height="10" fill="#008000"/></pattern>
            <rect width="100" height="100" fill="url(#a)"/>
            """;

        //Act
        var color = await Task.Run(() =>
        {
            using var bitmap = Render(body);
            return bitmap.GetPixel(5, 5);
        }, TestContext.Current.CancellationToken);

        //Assert
        Assert.Equal(new SKColor(0, 128, 0, 255), color);
    }

    [Theory]
    [InlineData("""
        <marker id="a" markerWidth="20" markerHeight="20" markerUnits="userSpaceOnUse"><path d="M0 0 L10 10" stroke="#008000" marker-end="url(#b)"/></marker>
        <marker id="b" markerWidth="20" markerHeight="20" markerUnits="userSpaceOnUse"><path d="M0 0 L10 10" stroke="#0000ff" marker-start="url(#a)"/></marker>
        <path d="M10 10 L90 90" stroke="#000000" marker-start="url(#a)"/>
        """)]
    public void marker_reference_cycles_draw_the_outer_marker_only(string body)
    {
        //Act
        using var bitmap = Render(body);

        //Assert
        Assert.True(CountGreenPixels(bitmap) > 0);
    }

    [Fact]
    public void gradient_href_to_itself_renders_its_own_stops()
    {
        //Arrange
        const string body = """
            <linearGradient id="g" xlink:href="#g"><stop offset="0" stop-color="#008000"/><stop offset="1" stop-color="#008000"/></linearGradient>
            <rect id="r" width="100" height="100" fill="url(#g)"/>
            """;
        AssertGradientCycleIsNeutralized(body, "g", "r");

        //Act
        using var bitmap = Render(body);

        //Assert
        Assert.Equal(new SKColor(0, 128, 0, 255), bitmap.GetPixel(50, 50));
    }

    [Fact]
    public void gradient_href_chain_that_loops_back_mid_chain_takes_the_first_stops_and_attributes()
    {
        //Arrange: a -> b -> c -> b; a has no stops or units of its own
        const string body = """
            <radialGradient id="a" xlink:href="#b"/>
            <radialGradient id="b" xlink:href="#c" gradientUnits="userSpaceOnUse" cx="50" cy="50" r="40"/>
            <radialGradient id="c" xlink:href="#b"><stop offset="0" stop-color="#008000"/><stop offset="1" stop-color="#0000ff"/></radialGradient>
            <rect id="r" width="100" height="100" fill="url(#a)"/>
            """;
        AssertGradientCycleIsNeutralized(body, "a", "r");

        //Act
        using var bitmap = Render(body);

        //Assert: centre green, outside the 40-unit radius the last stop (blue)
        var centre = bitmap.GetPixel(50, 50);
        var corner = bitmap.GetPixel(2, 2);
        Assert.True(centre.Green > 120 && centre.Blue < 10, $"centre {centre}");
        Assert.Equal(new SKColor(0, 0, 255, 255), corner);
    }

    [Fact]
    public void gradient_href_cycle_without_stops_paints_none()
    {
        //Arrange
        const string body = """
            <linearGradient id="a" xlink:href="#b"/>
            <linearGradient id="b" xlink:href="#a"/>
            <rect id="r" x="10" y="10" width="80" height="80" fill="url(#a)" stroke="#008000" stroke-width="4"/>
            """;
        AssertGradientCycleIsNeutralized(body, "a", "r");

        //Act
        using var bitmap = Render(body);

        //Assert
        Assert.Equal(0, bitmap.GetPixel(50, 50).Alpha);
        Assert.Equal(new SKColor(0, 128, 0, 255), bitmap.GetPixel(10, 50));
    }

    [Theory]
    [InlineData("""<use id="u" xlink:href="#u"/><rect width="10" height="10" fill="#008000"/>""")]
    [InlineData("""<use id="a" xlink:href="#b"/><use id="b" xlink:href="#a"/><rect width="10" height="10" fill="#008000"/>""")]
    [InlineData("""<g id="g"><rect width="10" height="10" fill="#008000"/><use xlink:href="#g" x="10"/></g>""")]
    [InlineData("""<symbol id="s"><rect width="10" height="10" fill="#008000"/><use xlink:href="#s" x="10"/></symbol><use xlink:href="#s"/>""")]
    [InlineData("""<switch id="w"><g><use xlink:href="#w"/><rect width="10" height="10" fill="#008000"/></g></switch>""")]
    [InlineData("""<clipPath id="a" clip-path="url(#b)"><rect width="50" height="50"/></clipPath><clipPath id="b" clip-path="url(#a)"><rect width="60" height="60"/></clipPath><rect width="100" height="100" fill="#008000"/><rect width="100" height="100" fill="#008000" clip-path="url(#a)"/>""")]
    [InlineData("""<mask id="a"><rect width="100" height="100" fill="#ffffff" mask="url(#b)"/></mask><mask id="b"><rect width="100" height="100" fill="#ffffff" mask="url(#a)"/></mask><rect width="10" height="10" fill="#008000"/><rect width="100" height="100" fill="#008000" mask="url(#a)"/>""")]
    [InlineData("""<marker id="m" markerWidth="10" markerHeight="10"><path d="M0 0 L10 10" stroke="#008000" marker-start="url(#m)"/></marker><path d="M10 10 L90 90" stroke="#000000" marker-start="url(#m)"/><rect width="10" height="10" fill="#008000"/>""")]
    [InlineData("""<filter id="f"><feImage xlink:href="#r"/></filter><rect id="r" width="100" height="100" fill="#008000" filter="url(#f)"/><rect width="10" height="10" fill="#008000"/>""")]
    public void reference_cycles_that_were_already_guarded_still_compile(string body)
    {
        //Arrange
        using var svg = new SKSvg();

        //Act
        svg.FromSvg(Header + body + "</svg>");

        //Assert
        Assert.NotNull(svg.Picture);
    }
}
