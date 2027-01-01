using System.Linq;
using CodeBrix.SkiaSvg.Tests.Common;
using CodeBrix.SkiaSvg.TypefaceProviders;
using SkiaSharp;
using Xunit;
using Shim = CodeBrix.SkiaSvg.ShimSkiaSharp;

namespace CodeBrix.SkiaSvg.Tests;

// Which font text gets when the application registered fonts: one of these, never one of the system, unless
// SKSvgSettings.EnableSystemFonts is set.
public class RegisteredFontsTests : SvgUnitTest
{
    private static readonly string[] NotoSans =
        ["NotoSans-Regular.ttf", "NotoSans-Bold.ttf", "NotoSans-Light.ttf", "NotoSans-Thin.ttf", "NotoSans-Black.ttf", "NotoSans-Italic.ttf"];

    [Fact]
    public void EnableSystemFonts_is_false_by_default() =>
        Assert.False(new SKSvgSettings().EnableSystemFonts);

    [Fact]
    public void clone_copies_EnableSystemFonts()
    {
        //Arrange
        using var svg = new SKSvg();
        svg.Settings.EnableSystemFonts = true;

        //Act
        using var clone = svg.Clone();

        //Assert
        Assert.True(clone.Settings.EnableSystemFonts);
    }

    [Theory]
    [InlineData(400, 5, "Upright", 400, "Upright")]
    [InlineData(500, 5, "Upright", 400, "Upright")]
    [InlineData(600, 5, "Upright", 700, "Upright")]
    [InlineData(800, 5, "Upright", 900, "Upright")]
    [InlineData(950, 5, "Upright", 900, "Upright")]
    [InlineData(200, 5, "Upright", 100, "Upright")]
    [InlineData(300, 5, "Upright", 300, "Upright")]
    [InlineData(400, 3, "Upright", 400, "Upright")]
    [InlineData(400, 9, "Upright", 400, "Upright")]
    [InlineData(400, 5, "Italic", 400, "Italic")]
    [InlineData(400, 5, "Oblique", 400, "Italic")]
    [InlineData(700, 5, "Italic", 400, "Italic")]
    public void family_that_is_registered_gives_its_closest_face(int weight, int width, string slant, int expectedWeight, string expectedSlant)
    {
        //Arrange
        var model = new SkiaModel(Settings(NotoSans));

        //Act
        var typeface = model.ToSKTypeface(Shim.SKTypeface.FromFamilyName("Noto Sans", (Shim.SKFontStyleWeight)weight, (Shim.SKFontStyleWidth)width, System.Enum.Parse<Shim.SKFontStyleSlant>(slant)));

        //Assert
        Assert.Equal("Noto Sans", typeface.FamilyName);
        Assert.Equal(expectedWeight, typeface.FontWeight);
        Assert.Equal(expectedSlant, typeface.FontSlant.ToString());
    }

    [Theory]
    [InlineData("Noto Serif", "Noto Serif")]
    [InlineData("noto serif", "Noto Serif")]
    [InlineData("'No Such Font', \"Noto Serif\"", "Noto Serif")]
    [InlineData("No Such Font", "Noto Sans")]
    [InlineData("serif", "Noto Sans")]
    [InlineData("", "Noto Sans")]
    [InlineData(null, "Noto Sans")]
    public void family_that_is_not_registered_gives_the_first_registered_font(string family, string expected)
    {
        //Arrange
        var model = new SkiaModel(Settings("NotoSans-Regular.ttf", "NotoSerif-Regular.ttf"));

        //Act + Assert
        Assert.Equal(expected, model.ToSKTypeface(Regular(family)).FamilyName);
    }

    [Fact]
    public void family_that_is_not_registered_gives_the_first_font_in_its_closest_style()
    {
        //Arrange
        var model = new SkiaModel(Settings("NotoSans-Regular.ttf", "NotoSerif-Regular.ttf", "NotoSans-Bold.ttf"));

        //Act
        var typeface = model.ToSKTypeface(Shim.SKTypeface.FromFamilyName("No Such Font", Shim.SKFontStyleWeight.Bold, Shim.SKFontStyleWidth.Normal, Shim.SKFontStyleSlant.Upright));

        //Assert
        Assert.Equal("Noto Sans", typeface.FamilyName);
        Assert.Equal(700, typeface.FontWeight);
    }

    [Fact]
    public void name_that_the_application_gave_a_font_counts()
    {
        //Arrange
        var settings = Settings("NotoSans-Regular.ttf");
        settings.TypefaceProviders.Add(new CustomTypefaceProvider(GetFontsPath("NotoSerif-Regular.ttf")) { FamilyName = "serif" });
        var loader = new SkiaSvgAssetLoader(new SkiaModel(settings));

        //Act
        var span = Assert.Single(loader.FindTypefaces("Text", Paint("serif")));

        //Assert: the scene keeps the name of the font itself, and it leads to the same font
        Assert.Equal("Noto Serif", span.Typeface.FamilyName);
        Assert.Equal("Noto Serif", new SkiaModel(settings).ToSKTypeface(span.Typeface).FamilyName);
    }

    [Fact]
    public void system_font_is_used_only_when_the_setting_says_so()
    {
        //Arrange
        var systemFamily = SystemFamily();
        var settings = Settings("NotoSans-Regular.ttf");
        var model = new SkiaModel(settings);

        //Act: the same model, so the change of the setting has to be seen as well
        var without = model.ToSKTypeface(Regular(systemFamily)).FamilyName;
        settings.EnableSystemFonts = true;
        var with = model.ToSKTypeface(Regular(systemFamily)).FamilyName;
        var registered = model.ToSKTypeface(Regular("Noto Sans")).FamilyName;

        //Assert
        Assert.Equal("Noto Sans", without);
        Assert.Equal(systemFamily, with);
        Assert.Equal("Noto Sans", registered);
    }

    [Fact]
    public void system_font_of_a_family_that_is_registered_is_the_registered_one()
    {
        //Arrange: the family that the system has for serif, which the document does not name
        var systemFamily = new SkiaModel(new SKSvgSettings()).ToSKTypeface(Regular("serif")).FamilyName;
        Assert.SkipWhen(string.IsNullOrEmpty(systemFamily), "This system has no fonts.");
        using var typeface = SKTypeface.FromFile(GetFontsPath("NotoMono-Regular.ttf"));
        var settings = new SKSvgSettings { EnableSystemFonts = true };
        settings.TypefaceProviders.Insert(0, new OwnProvider(systemFamily, typeface));
        var model = new SkiaModel(settings);

        //Act
        var span = Assert.Single(new SkiaSvgAssetLoader(model).FindTypefaces("Text", Paint("serif")));

        //Assert: the scene keeps only the name, so another face here is measured but not drawn
        Assert.Equal("Noto Mono", span.Typeface.FamilyName);
        Assert.Same(typeface, model.ToSKTypeface(Regular("serif")));
        Assert.Same(typeface, model.ToSKTypeface(span.Typeface));
    }

    [Fact]
    public void fonts_of_the_system_are_used_when_none_is_registered()
    {
        //Arrange
        var systemFamily = SystemFamily();
        var model = new SkiaModel(new SKSvgSettings());

        //Act + Assert
        Assert.Equal(systemFamily, model.ToSKTypeface(Regular(systemFamily)).FamilyName);
    }

    [Fact]
    public void character_that_the_font_does_not_have_comes_from_another_registered_font()
    {
        //Arrange
        var loader = new SkiaSvgAssetLoader(new SkiaModel(Settings("NotoSans-Regular.ttf", "NotoSerif-Regular.ttf", "Amiri-Regular.ttf")));

        //Act
        var spans = loader.FindTypefaces("ab\u0645\u0631", Paint("Noto Sans"));

        //Assert
        Assert.Equal(["Noto Sans", "Amiri"], spans.Select(span => span.Typeface.FamilyName));
    }

    [Fact]
    public void character_that_no_registered_font_has_is_drawn_as_missing_and_reported_once()
    {
        //Arrange: a character of a private area, which only this test uses
        using var recorder = new TraceRecorder("U+E7A5");
        using var svg = new SKSvg();
        svg.Settings.TypefaceProviders = Settings("NotoSans-Regular.ttf").TypefaceProviders;

        //Act
        using var bitmap = Draw(svg, "<text x=\"10\" y=\"70\" font-size=\"60\" font-family=\"Noto Sans\">\uE7A5\uE7A5</text>");

        //Assert
        Assert.True(Ink(bitmap) > 0);
        Assert.Single(recorder.Lines);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void family_that_is_not_registered_is_reported_once(bool throws)
    {
        //Arrange: a name that only this case uses
        var family = "No Such Font " + throws;
        using var recorder = new TraceRecorder(family) { Throws = throws };
        using var svg = new SKSvg();
        svg.Settings.TypefaceProviders = Settings("NotoSans-Regular.ttf").TypefaceProviders;

        //Act
        using var bitmap = Draw(svg, $"<text x=\"10\" y=\"50\" font-family=\"{family}\">One</text><text x=\"10\" y=\"80\" font-family=\"{family}\">Two</text>");

        //Assert
        Assert.True(Ink(bitmap) > 0);
        Assert.Contains("\"Noto Sans\" is used", Assert.Single(recorder.Lines));
    }

    [Fact]
    public void text_in_a_font_of_the_document_is_not_reported()
    {
        //Arrange
        using var recorder = new TraceRecorder("Font Of This Document");
        using var svg = new SKSvg();
        svg.Settings.TypefaceProviders = Settings("NotoSans-Regular.ttf").TypefaceProviders;

        //Act
        using var bitmap = Draw(svg, """<defs><font horiz-adv-x="1000"><font-face font-family="Font Of This Document" units-per-em="1000"/><glyph unicode="A" d="M0 0H1000V1000H0Z"/></font></defs><text x="10" y="60" font-size="40" font-family="Font Of This Document">A</text>""");

        //Assert
        Assert.Equal(40 * 40 * 255, Ink(bitmap));
        Assert.Empty(recorder.Lines);
    }

    [Fact]
    public void bold_text_is_made_bold_when_only_a_regular_face_is_registered()
    {
        //Arrange
        using var regular = new SKSvg();
        using var medium = new SKSvg();
        using var bold = new SKSvg();
        foreach (var svg in new[] { regular, medium, bold })
        {
            svg.Settings.TypefaceProviders = Settings("NotoSans-Regular.ttf").TypefaceProviders;
        }

        //Act
        using var regularBitmap = Draw(regular, """<text x="5" y="60" font-size="40" font-family="Noto Sans">Text</text>""");
        using var mediumBitmap = Draw(medium, """<text x="5" y="60" font-size="40" font-family="Noto Sans" font-weight="500">Text</text>""");
        using var boldBitmap = Draw(bold, """<text x="5" y="60" font-size="40" font-family="Noto Sans" font-weight="bold">Text</text>""");

        //Assert
        Assert.Equal(Ink(regularBitmap), Ink(mediumBitmap));
        Assert.True(Ink(boldBitmap) > Ink(regularBitmap) * 11 / 10);
    }

    [Fact]
    public void provider_of_the_application_is_asked_and_its_answer_is_found_again()
    {
        //Arrange: it knows the font by another name than the font itself does
        using var typeface = SKTypeface.FromFile(GetFontsPath("NotoSerif-Regular.ttf"));
        var settings = new SKSvgSettings();
        settings.TypefaceProviders.Insert(0, new OwnProvider("Brand", typeface));
        var model = new SkiaModel(settings);
        var loader = new SkiaSvgAssetLoader(model);

        //Act
        var span = Assert.Single(loader.FindTypefaces("Text", Paint("Brand")));

        //Assert
        Assert.Equal("Noto Serif", span.Typeface.FamilyName);
        Assert.Same(typeface, model.ToSKTypeface(span.Typeface));
    }

    [Fact]
    public void provider_that_has_no_font_leaves_the_text_out()
    {
        //Arrange
        using var svg = new SKSvg();
        svg.Settings.TypefaceProviders.Insert(0, new OwnProvider("Brand", null));

        //Act
        using var bitmap = Draw(svg, """<text x="5" y="60" font-size="40" font-family="Arial">Text</text><rect x="90" y="90" width="5" height="5"/>""");

        //Assert
        Assert.Equal(25 * 255, Ink(bitmap));
    }

    private static string SystemFamily()
    {
        var family = SKTypeface.Default.FamilyName;
        Assert.SkipWhen(SKTypeface.Default.IsEmpty || string.IsNullOrEmpty(family), "This system has no fonts.");
        return family;
    }

    [Fact]
    public void provider_is_asked_once_for_a_family_that_it_does_not_have()
    {
        //Arrange
        var one = new CountingProvider();
        var many = new CountingProvider();

        //Act
        LoaderOf(one).FindTypefaces("a", Paint("No Such Family"));
        LoaderOf(many).FindTypefaces("abcdefghijkl", Paint("No Such Family"));

        //Assert
        Assert.Equal(one.Asked, many.Asked);
    }

    [Fact]
    public void provider_whose_hash_code_changes_is_asked_again()
    {
        //Arrange
        var provider = new CountingProvider();
        var loader = LoaderOf(provider);
        loader.FindTypefaces("a", Paint("No Such Family"));
        loader.FindTypefaces("b", Paint("No Such Family"));
        var before = provider.Asked;
        loader.FindTypefaces("c", Paint("No Such Family"));
        var unchanged = provider.Asked - before;

        //Act
        provider.Version++;
        loader.FindTypefaces("d", Paint("No Such Family"));

        //Assert
        Assert.True(provider.Asked - before - unchanged > unchanged);
    }

    [Fact]
    public void provider_added_to_the_list_later_is_used()
    {
        //Arrange
        var model = new SkiaModel(new SKSvgSettings { EnableSystemFonts = true });
        var loader = new SkiaSvgAssetLoader(model);
        using var typeface = SKTypeface.FromFile(GetFontsPath("NotoSerif-Regular.ttf"));
        loader.FindTypefaces("Text", Paint("Brand"));

        //Act
        model.Settings.TypefaceProviders.Insert(0, new OwnProvider("Brand", typeface));
        var span = Assert.Single(loader.FindTypefaces("Text", Paint("Brand")));

        //Assert
        Assert.Equal("Noto Serif", span.Typeface.FamilyName);
    }

    [Fact]
    public void another_font_manager_leads_to_a_new_search()
    {
        //Arrange
        var provider = new FontManagerTypefaceProvider();
        var settings = new SKSvgSettings();
        settings.TypefaceProviders.Clear();
        settings.TypefaceProviders.Add(provider);
        var before = SkiaModel.ComputeTypefaceProviderHash(settings);
        using var other = SKFontManager.CreateDefault();

        //Act
        provider.FontManager = other;

        //Assert
        Assert.NotEqual(before, SkiaModel.ComputeTypefaceProviderHash(settings));
    }

    [Theory]
    [InlineData("sans-serif")]
    [InlineData("serif")]
    [InlineData("monospace")]
    [InlineData("No Such Family")]
    public void font_manager_provider_never_answers_with_the_default_typeface_for_another_name(string family)
    {
        //Act
        using var typeface = new FontManagerTypefaceProvider().FromFamilyName(family, SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);

        //Assert
        Assert.NotEqual(SKTypeface.Default.FamilyName, typeface?.FamilyName);
    }

    private static SKSvgSettings Settings(params string[] files)
    {
        var settings = new SKSvgSettings();
        for (var i = 0; i < files.Length; i++)
        {
            settings.TypefaceProviders.Insert(i, new CustomTypefaceProvider(GetFontsPath(files[i])));
        }

        return settings;
    }

    private static Shim.SKTypeface Regular(string family) =>
        Shim.SKTypeface.FromFamilyName(family, Shim.SKFontStyleWeight.Normal, Shim.SKFontStyleWidth.Normal, Shim.SKFontStyleSlant.Upright);

    private static Shim.SKPaint Paint(string family) => new() { TextSize = 20f, Typeface = Regular(family) };

    private static SKBitmap Draw(SKSvg svg, string body)
    {
        svg.FromSvg($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"100\">{body}</svg>");
        var bitmap = new SKBitmap(new SKImageInfo(100, 100));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        svg.Draw(canvas);
        return bitmap;
    }

    private static long Ink(SKBitmap bitmap) => bitmap.Pixels.Sum(pixel => (long)(255 - pixel.Green));

    private sealed class OwnProvider(string name, SKTypeface typeface) : ITypefaceProvider
    {
        public SKTypeface FromFamilyName(string fontFamily, SKFontStyleWeight fontWeight, SKFontStyleWidth fontWidth, SKFontStyleSlant fontStyle) =>
            fontFamily == name ? typeface : null;
    }

    private static SkiaSvgAssetLoader LoaderOf(ITypefaceProvider provider)
    {
        var settings = new SKSvgSettings { EnableSystemFonts = true };
        settings.TypefaceProviders.Insert(0, provider);
        return new SkiaSvgAssetLoader(new SkiaModel(settings));
    }

    private sealed class CountingProvider : ITypefaceProvider
    {
        public int Asked { get; private set; }

        public int Version { get; set; }

        public SKTypeface FromFamilyName(string fontFamily, SKFontStyleWeight fontWeight, SKFontStyleWidth fontWidth, SKFontStyleSlant fontStyle)
        {
            Asked++;
            return null;
        }

        public override int GetHashCode() => Version;

        public override bool Equals(object obj) => ReferenceEquals(this, obj);
    }
}
