using System;
using System.IO;
using CodeBrix.Imaging;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.SkiaSvg.Tests.Common;
using SkiaSharp;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

// Renders the filter documents in Assets/Svg/Filters (authored for this suite) at scale 1 and
// compares them with the reference PNG beside each document, plus pixel checks that pin the
// behavior each document exists for.
public class SvgFilterRenderingTests
{
    private const double ErrorThreshold = 0.022;

    private static string GetAssetPath(string fileName)
        => Path.Combine("Assets", "Svg", "Filters", fileName);

    private static Image<Rgba32> RenderAndCompare(string name)
    {
        var actualPng = Path.Combine(Path.GetTempPath(), $"CodeBrix.SkiaSvg.Tests-{name}-{Guid.NewGuid():N}.png");
        try
        {
            using (var svg = new SKSvg())
            {
                using var _ = svg.Load(GetAssetPath(name + ".svg"));
                Assert.True(svg.Save(actualPng, SKColors.Transparent, scaleX: 1f, scaleY: 1f));
            }

            ImageHelper.CompareImages(name, actualPng, GetAssetPath(name + ".png"), ErrorThreshold);
            return Image.Load<Rgba32>(actualPng);
        }
        finally
        {
            if (File.Exists(actualPng))
            {
                File.Delete(actualPng);
            }
        }
    }

    private static double MeanColumnStep(Image<Rgba32> image, int x, int top, int bottom)
    {
        double total = 0;
        for (var y = top; y < bottom; y++)
        {
            var a = image[x, y];
            var b = image[x + 1, y];
            total += Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
        }

        return total / (bottom - top);
    }

    [Fact]
    public void turbulence_stitch_tiles_repeats_without_seams()
    {
        //Act
        using var image = RenderAndCompare("filter-turbulence-stitch");

        //Assert: the step across a tile edge (x 59 -> 60) is like any step inside the tile when
        //stitched (top row), and much larger without stitching (bottom row)
        double inside = 0;
        for (var x = 5; x < 55; x++)
        {
            inside += MeanColumnStep(image, x, 2, 58);
        }

        inside /= 50;
        var stitchedSeam = MeanColumnStep(image, 59, 2, 58);
        var plainSeam = MeanColumnStep(image, 59, 62, 118);
        Assert.True(stitchedSeam < inside * 1.5, $"stitched seam {stitchedSeam:F1}, inside {inside:F1}");
        Assert.True(plainSeam > inside * 2, $"unstitched seam {plainSeam:F1}, inside {inside:F1}");
    }

    [Fact]
    public void morphology_fractional_radius_is_rounded_at_device_scale()
    {
        //Act
        using var image = RenderAndCompare("filter-morphology-fractional-radius");

        //Assert: radius 0.5 is one device pixel - the 2-pixel bar (x 29..30) dilates to x 28..31,
        //the 8-pixel bar (x 86..93) erodes to x 87..92
        Assert.Equal(255, image[28, 30].A);
        Assert.Equal(255, image[31, 30].A);
        Assert.Equal(0, image[27, 30].A);
        Assert.Equal(0, image[86, 30].A);
        Assert.Equal(255, image[87, 30].A);
        Assert.Equal(255, image[92, 30].A);
        Assert.Equal(0, image[93, 30].A);
    }

    [Fact]
    public void lighting_color_follows_the_primitive_color_space()
    {
        //Act
        using var image = RenderAndCompare("filter-lighting-color-space");

        //Assert: both panels return the light colour, #808080, within the 8-bit table round trip
        var linear = image[30, 30];
        var srgb = image[90, 30];
        Assert.Equal(128, srgb.R);
        Assert.InRange((int)linear.R, 126, 130);
        Assert.InRange((int)linear.G, 126, 130);
        Assert.InRange((int)linear.B, 126, 130);
    }

    [Fact]
    public void local_element_feimage_fills_a_user_space_region_away_from_the_origin()
    {
        //Act
        using var image = RenderAndCompare("filter-feimage-subregion");

        //Assert: the map (authored at 0 0) is drawn at each region's origin, filling both panels
        foreach (var (x, y) in new[] { (12, 12), (60, 80), (108, 148), (132, 12), (180, 80), (228, 148) })
        {
            var pixel = image[x, y];
            Assert.True(pixel.A == 255 && pixel.G == 128 && pixel.R == 0, $"pixel {x},{y} is {pixel}");
        }
    }

    [Fact]
    public void local_element_feimage_reaches_a_displacement_map_in_a_user_space_region()
    {
        //Act
        using var image = RenderAndCompare("filter-feimage-displacement-map");

        //Assert: both panels are displaced by the same map, so they match pixel for pixel
        var differing = 0;
        for (var y = 10; y < 150; y++)
        {
            for (var x = 10; x < 110; x++)
            {
                if (!image[x, y].Equals(image[x + 120, y]))
                {
                    differing++;
                }
            }
        }

        Assert.True(differing < 100 * 140 / 100, $"{differing} pixels differ between the panels");
    }
}
