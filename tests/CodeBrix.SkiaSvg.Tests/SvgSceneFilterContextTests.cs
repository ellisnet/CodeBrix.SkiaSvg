using System.Collections.Generic;
using System.Linq;
using CodeBrix.SkiaSvg.ShimSkiaSharp;
using CodeBrix.SkiaSvg.ShimSkiaSharp.Editing;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

public class SvgSceneFilterContextTests
{
    private const string SvgHeader = "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"240\" height=\"160\" viewBox=\"0 0 240 160\">";

    private static List<SKImageFilter> CompileImageFilters(string body)
    {
        using var svg = new SKSvg();
        svg.FromSvg(SvgHeader + body + "</svg>");

        var filters = new List<SKImageFilter>();
        Assert.NotNull(svg.Model);
        foreach (var saveLayer in svg.Model.FindCommands<SaveLayerCanvasCommand>())
        {
            CollectImageFilters(saveLayer.Paint?.ImageFilter, filters);
        }

        return filters;
    }

    private static void CollectImageFilters(SKImageFilter imageFilter, List<SKImageFilter> filters)
    {
        if (imageFilter is null)
        {
            return;
        }

        filters.Add(imageFilter);

        switch (imageFilter)
        {
            case ArithmeticImageFilter f:
                CollectImageFilters(f.Background, filters);
                CollectImageFilters(f.Foreground, filters);
                break;
            case BlendModeImageFilter f:
                CollectImageFilters(f.Background, filters);
                CollectImageFilters(f.Foreground, filters);
                break;
            case DisplacementMapEffectImageFilter f:
                CollectImageFilters(f.Displacement, filters);
                CollectImageFilters(f.Input, filters);
                break;
            case MergeImageFilter f:
                foreach (var child in f.Filters ?? new SKImageFilter[0])
                {
                    CollectImageFilters(child, filters);
                }
                break;
            case BlurImageFilter f: CollectImageFilters(f.Input, filters); break;
            case ColorFilterImageFilter f: CollectImageFilters(f.Input, filters); break;
            case DilateImageFilter f: CollectImageFilters(f.Input, filters); break;
            case ErodeImageFilter f: CollectImageFilters(f.Input, filters); break;
            case MatrixConvolutionImageFilter f: CollectImageFilters(f.Input, filters); break;
            case OffsetImageFilter f: CollectImageFilters(f.Input, filters); break;
            case TileImageFilter f: CollectImageFilters(f.Input, filters); break;
            case DistantLitDiffuseImageFilter f: CollectImageFilters(f.Input, filters); break;
            case DistantLitSpecularImageFilter f: CollectImageFilters(f.Input, filters); break;
            case PointLitDiffuseImageFilter f: CollectImageFilters(f.Input, filters); break;
            case PointLitSpecularImageFilter f: CollectImageFilters(f.Input, filters); break;
            case SpotLitDiffuseImageFilter f: CollectImageFilters(f.Input, filters); break;
            case SpotLitSpecularImageFilter f: CollectImageFilters(f.Input, filters); break;
        }
    }

    private static TFilter Single<TFilter>(IEnumerable<SKImageFilter> filters)
        where TFilter : SKImageFilter
        => Assert.Single(filters.OfType<TFilter>());

    private static IEnumerable<SKShader> Shaders(IEnumerable<SKImageFilter> filters)
        => filters.OfType<PaintImageFilter>().Select(f => f.Paint?.Shader).Where(s => s is not null);

    [Fact]
    public void turbulence_stitch_tiles_sets_the_shader_tile_size_to_the_primitive_subregion()
    {
        //Arrange
        const string body = """
            <filter id="f" filterUnits="userSpaceOnUse" x="0" y="0" width="240" height="160">
              <feTurbulence type="fractalNoise" baseFrequency="0.05" stitchTiles="stitch" x="10" y="20" width="60.7" height="40"/>
            </filter>
            <rect width="240" height="160" filter="url(#f)"/>
            """;

        //Act
        var shader = Assert.IsType<PerlinNoiseFractalNoiseShader>(Assert.Single(Shaders(CompileImageFilters(body))));

        //Assert
        Assert.Equal(new SKPointI(60, 40), shader.TileSize);
    }

    [Fact]
    public void turbulence_stitch_tiles_uses_the_filter_region_when_the_primitive_has_no_subregion()
    {
        //Arrange
        const string body = """
            <filter id="f" filterUnits="userSpaceOnUse" x="20" y="10" width="100" height="50">
              <feTurbulence type="turbulence" baseFrequency="0.05" stitchTiles="stitch"/>
            </filter>
            <rect width="240" height="160" filter="url(#f)"/>
            """;

        //Act
        var shader = Assert.IsType<PerlinNoiseTurbulenceShader>(Assert.Single(Shaders(CompileImageFilters(body))));

        //Assert
        Assert.Equal(new SKPointI(100, 50), shader.TileSize);
    }

    [Fact]
    public void turbulence_without_stitch_tiles_keeps_an_empty_tile_size()
    {
        //Arrange
        const string body = """
            <filter id="f" filterUnits="userSpaceOnUse" x="0" y="0" width="240" height="160">
              <feTurbulence type="turbulence" baseFrequency="0.05" x="10" y="20" width="60" height="40"/>
            </filter>
            <rect width="240" height="160" filter="url(#f)"/>
            """;

        //Act
        var shader = Assert.IsType<PerlinNoiseTurbulenceShader>(Assert.Single(Shaders(CompileImageFilters(body))));

        //Assert
        Assert.Equal(SKPointI.Empty, shader.TileSize);
    }

    [Fact]
    public void morphology_radii_keep_their_fractional_user_values()
    {
        //Arrange
        const string body = """
            <filter id="d"><feMorphology operator="dilate" radius="0.5 1.25"/></filter>
            <filter id="e"><feMorphology operator="erode" radius="2.75"/></filter>
            <rect x="10" y="10" width="50" height="50" filter="url(#d)"/>
            <rect x="100" y="10" width="50" height="50" filter="url(#e)"/>
            """;

        //Act
        var filters = CompileImageFilters(body);
        var dilate = Single<DilateImageFilter>(filters);
        var erode = Single<ErodeImageFilter>(filters);

        //Assert
        Assert.Equal(0.5f, dilate.RadiusX);
        Assert.Equal(1.25f, dilate.RadiusY);
        Assert.Equal(2.75f, erode.RadiusX);
        Assert.Equal(2.75f, erode.RadiusY);
    }

    [Fact]
    public void morphology_radius_in_object_bounding_box_units_is_not_truncated()
    {
        //Arrange: 0.01 of a 100 x 50 box is 0.79 user units (the box's normalized diagonal)
        const string body = """
            <filter id="d" primitiveUnits="objectBoundingBox"><feMorphology operator="dilate" radius="0.01"/></filter>
            <rect x="10" y="10" width="100" height="50" filter="url(#d)"/>
            """;

        //Act
        var dilate = Single<DilateImageFilter>(CompileImageFilters(body));

        //Assert
        Assert.InRange(dilate.RadiusX, 0.78f, 0.80f);
        Assert.Equal(dilate.RadiusX, dilate.RadiusY);
    }

    [Fact]
    public void lighting_color_is_converted_to_linear_rgb_when_the_primitive_works_in_linear_rgb()
    {
        //Arrange: sRGB 128 is 55 in the 8-bit linearRGB table the filter inputs are converted with
        const string body = """
            <filter id="d"><feDiffuseLighting lighting-color="#808080"><feDistantLight azimuth="0" elevation="90"/></feDiffuseLighting></filter>
            <filter id="s" color-interpolation-filters="linearRGB"><feSpecularLighting lighting-color="#808080"><fePointLight x="50" y="50" z="30"/></feSpecularLighting></filter>
            <rect x="10" y="10" width="50" height="50" filter="url(#d)"/>
            <rect x="100" y="10" width="50" height="50" filter="url(#s)"/>
            """;

        //Act
        var filters = CompileImageFilters(body);
        var diffuse = Single<DistantLitDiffuseImageFilter>(filters);
        var specular = Single<PointLitSpecularImageFilter>(filters);

        //Assert
        Assert.Equal(new SKColor(55, 55, 55, 255), diffuse.LightColor);
        Assert.Equal(new SKColor(55, 55, 55, 255), specular.LightColor);
    }

    [Fact]
    public void lighting_color_is_kept_when_the_primitive_works_in_srgb()
    {
        //Arrange
        const string body = """
            <filter id="d" color-interpolation-filters="sRGB"><feDiffuseLighting lighting-color="#808080"><feSpotLight x="50" y="50" z="30" pointsAtX="50" pointsAtY="50"/></feDiffuseLighting></filter>
            <filter id="s"><feSpecularLighting lighting-color="#808080" color-interpolation-filters="sRGB"><feDistantLight azimuth="0" elevation="90"/></feSpecularLighting></filter>
            <rect x="10" y="10" width="50" height="50" filter="url(#d)"/>
            <rect x="100" y="10" width="50" height="50" filter="url(#s)"/>
            """;

        //Act
        var filters = CompileImageFilters(body);
        var diffuse = Single<SpotLitDiffuseImageFilter>(filters);
        var specular = Single<DistantLitSpecularImageFilter>(filters);

        //Assert
        Assert.Equal(new SKColor(128, 128, 128, 255), diffuse.LightColor);
        Assert.Equal(new SKColor(128, 128, 128, 255), specular.LightColor);
    }

    [Fact]
    public void kernel_unit_length_reaches_the_convolve_matrix_filter()
    {
        //Arrange
        const string body = """
            <filter id="c"><feConvolveMatrix order="3" kernelMatrix="0 0 0 0 1 0 0 0 0" kernelUnitLength="2 3"/></filter>
            <rect x="10" y="10" width="50" height="50" filter="url(#c)"/>
            """;

        //Act
        var convolve = Single<MatrixConvolutionImageFilter>(CompileImageFilters(body));

        //Assert
        Assert.Equal(new SKSize(2f, 3f), convolve.KernelUnitLength);
    }

    [Theory]
    [InlineData("")]
    [InlineData("kernelUnitLength=\"0\"")]
    [InlineData("kernelUnitLength=\"-1 2\"")]
    [InlineData("kernelUnitLength=\"1 2 3\"")]
    public void kernel_unit_length_is_null_when_absent_or_invalid(string attribute)
    {
        //Arrange
        var body = $"""
            <filter id="c"><feConvolveMatrix order="3" kernelMatrix="0 0 0 0 1 0 0 0 0" {attribute}/></filter>
            <rect x="10" y="10" width="50" height="50" filter="url(#c)"/>
            """;

        //Act
        var convolve = Single<MatrixConvolutionImageFilter>(CompileImageFilters(body));

        //Assert
        Assert.Null(convolve.KernelUnitLength);
    }

    [Fact]
    public void kernel_unit_length_reaches_the_lighting_filters()
    {
        //Arrange
        const string body = """
            <filter id="a"><feDiffuseLighting kernelUnitLength="1.5"><feDistantLight/></feDiffuseLighting></filter>
            <filter id="b"><feSpecularLighting kernelUnitLength="2 0.5"><fePointLight x="1" y="2" z="3"/></feSpecularLighting></filter>
            <filter id="c"><feDiffuseLighting><feSpotLight x="1" y="2" z="3"/></feDiffuseLighting></filter>
            <rect x="10" y="10" width="50" height="50" filter="url(#a)"/>
            <rect x="80" y="10" width="50" height="50" filter="url(#b)"/>
            <rect x="150" y="10" width="50" height="50" filter="url(#c)"/>
            """;

        //Act
        var filters = CompileImageFilters(body);

        //Assert
        Assert.Equal(new SKSize(1.5f, 1.5f), Single<DistantLitDiffuseImageFilter>(filters).KernelUnitLength);
        Assert.Equal(new SKSize(2f, 0.5f), Single<PointLitSpecularImageFilter>(filters).KernelUnitLength);
        Assert.Null(Single<SpotLitDiffuseImageFilter>(filters).KernelUnitLength);
    }

    [Fact]
    public void kernel_unit_length_scales_with_object_bounding_box_primitive_units()
    {
        //Arrange
        const string body = """
            <filter id="c" primitiveUnits="objectBoundingBox"><feConvolveMatrix order="3" kernelMatrix="0 0 0 0 1 0 0 0 0" kernelUnitLength="0.1 0.2"/></filter>
            <rect x="10" y="10" width="100" height="50" filter="url(#c)"/>
            """;

        //Act
        var convolve = Single<MatrixConvolutionImageFilter>(CompileImageFilters(body));

        //Assert
        Assert.Equal(new SKSize(10f, 10f), convolve.KernelUnitLength);
    }

    [Fact]
    public void local_element_feimage_is_cropped_to_the_primitive_subregion()
    {
        //Arrange
        const string body = """
            <defs>
              <rect id="map" x="0" y="0" width="100" height="140" fill="green"/>
              <filter id="f" filterUnits="userSpaceOnUse" x="130" y="10" width="100" height="140">
                <feImage xlink:href="#map"/>
              </filter>
            </defs>
            <rect x="130" y="10" width="100" height="140" fill="red" filter="url(#f)"/>
            """;

        //Act
        var image = Single<PictureImageFilter>(CompileImageFilters(body).Where(f => f is PictureImageFilter { Picture.Commands.Count: > 0 }));

        //Assert
        Assert.Equal(SKRect.Create(130f, 10f, 100f, 140f), image.Clip);
    }
}
