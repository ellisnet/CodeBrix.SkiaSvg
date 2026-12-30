using System;
using SkiaSharp;
using CodeBrix.SkiaSvg.Tests.Common;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

/// <summary>Rules of SVG 1.1 that no document of the resvg suite covers with a picture this library matches.</summary>
public class SvgDrawingRulesTests : SvgUnitTest
{
    private static readonly SKColor Green = new SKColor(0, 128, 0);

    [Fact]
    public void pathLength_scales_dashes_and_startOffset()
    {
        //Act
        using var dashes = Draw("""<path d="M0 50H100" pathLength="10" stroke="green" stroke-width="10" stroke-dasharray="5 5"/>""");
        using var offset = Draw("""<path id="p" d="M0 50H100" fill="none" pathLength="10"/><text font-family="Noto Sans" font-size="20"><textPath xlink:href="#p" startOffset="5">A</textPath></text>""");
        using var percent = Draw("""<path id="p" d="M0 50H100" fill="none" pathLength="10"/><text font-family="Noto Sans" font-size="20"><textPath xlink:href="#p" startOffset="50%">A</textPath></text>""");

        //Assert
        Assert.Equal((0, 45, 49, 54), Box(dashes));
        Assert.InRange(Box(offset).Left, 49, 52);
        Assert.Equal(Box(offset), Box(percent));
    }

    [Theory]
    [InlineData("sRGB", 128)]
    [InlineData("linearRGB", 188)]
    public void color_interpolation_of_a_gradient_is_used(string colorInterpolation, int middle)
    {
        //Act
        using var bitmap = Draw($"""<linearGradient id="g" color-interpolation="{colorInterpolation}"><stop offset="0" stop-color="black"/><stop offset="1" stop-color="white"/></linearGradient><rect width="100" height="100" fill="url(#g)"/>""");

        //Assert
        Assert.InRange((int)bitmap.GetPixel(50, 50).Red, middle - 3, middle + 3);
    }

    [Fact]
    public void percentages_of_a_pattern_in_user_space_are_taken_of_the_viewport()
    {
        //Act
        using var bitmap = Draw("""<pattern id="p" patternUnits="userSpaceOnUse" width="20%" height="20%"><rect width="10" height="20" fill="green"/></pattern><rect width="40" height="40" fill="url(#p)"/>""");

        //Assert: tiles of 20, not of 8
        Assert.Equal(800, CountGreen(bitmap));
        Assert.Equal(Green, bitmap.GetPixel(5, 5));
        Assert.Equal(0, bitmap.GetPixel(15, 5).Alpha);
        Assert.Equal(Green, bitmap.GetPixel(25, 35));
    }

    [Theory]
    [InlineData("auto", true)]
    [InlineData("optimizeSpeed", false)]
    [InlineData("pixelated", false)]
    public void image_rendering_decides_whether_a_picture_is_smoothed(string value, bool smooth)
    {
        //Arrange: two picture elements, black and white
        using var pixels = new SKBitmap(new SKImageInfo(2, 1));
        pixels.SetPixel(0, 0, SKColors.Black);
        pixels.SetPixel(1, 0, SKColors.White);
        using var data = pixels.Encode(SKEncodedImageFormat.Png, 100);

        //Act
        using var bitmap = Draw($"""<g image-rendering="{value}"><image width="100" height="100" preserveAspectRatio="none" xlink:href="data:image/png;base64,{Convert.ToBase64String(data.ToArray())}"/></g>""");

        //Assert
        var beside = bitmap.GetPixel(45, 50).Red;
        Assert.Equal(smooth, (beside is > 20 and < 235));
    }

    [Fact]
    public void lists_of_positions_go_on_after_a_child_element()
    {
        //Act
        using var bitmap = Draw("""<text y="50" x="0 20 40 60" font-family="Noto Sans" font-size="16">I<tspan>I</tspan>II</text>""");

        //Assert: a letter in each quarter of 20
        for (var i = 0; i < 4; i++)
        {
            Assert.True(CountInk(bitmap, i * 20, (i * 20) + 12) > 0);
            Assert.Equal(0, CountInk(bitmap, (i * 20) + 12, (i * 20) + 20));
        }
    }

    [Theory]
    // positions on the child elements
    [InlineData(
        """<tspan x="0">I</tspan>I<tspan x="40">I</tspan>I<tspan x="80">I</tspan>""",
        """<tspan x="0">I</tspan><tspan x="40">I</tspan><tspan x="80">I</tspan>""",
        "",
        5,
        3)]
    // a list of positions on the text element
    [InlineData(
        """<tspan>I</tspan>I<tspan>I</tspan>I<tspan>I</tspan>""",
        """<tspan>I</tspan><tspan>I</tspan><tspan>I</tspan>""",
        "x=\"0 20\"",
        5,
        3)]
    public void text_between_two_child_elements_is_drawn(string body, string bodyWithoutIt, string attributes, int letters, int lettersWithoutIt)
    {
        //Arrange
        const string Text = """<text y="50" font-family="Noto Sans" font-size="16" {0}>{1}</text>""";

        //Act
        using var bitmap = Draw(string.Format(Text, attributes, body));
        using var bitmapWithoutIt = Draw(string.Format(Text, attributes, bodyWithoutIt));

        //Assert: every letter has about the same ink, so the letters between the elements add theirs
        var inkOfOne = CountInk(bitmapWithoutIt, 0, 100) / (double)lettersWithoutIt;
        Assert.True(inkOfOne > 0);
        Assert.True(CountInk(bitmap, 0, 100) / inkOfOne > letters - 0.75);
    }

    [Theory]
    // the space at the end of a child element stays when text follows it
    [InlineData("""<text x="5" y="50"><tspan>   Log   </tspan><tspan>in</tspan></text>""")]
    [InlineData("""<text x="5" y="50"><tspan>Log </tspan>in</text>""")]
    [InlineData("""<text x="5" y="50"><tspan>Log</tspan><tspan> </tspan><tspan>in</tspan></text>""")]
    [InlineData("""<text x="5" y="50"><tspan><tspan>Log </tspan></tspan><tspan>in</tspan></text>""")]
    [InlineData("""<text><tspan x="5" y="50">   Log   </tspan><tspan>in</tspan></text>""")]
    // and is one space with the white space that follows it
    [InlineData("""<text x="5" y="50"><tspan>Log </tspan> in</text>""")]
    [InlineData("""<text x="5" y="50"><tspan>Log </tspan><tspan> in</tspan></text>""")]
    [InlineData("""<text x="5" y="50"><tspan>   Log   </tspan>   <tspan>   in   </tspan>   </text>""")]
    public void white_space_at_the_end_of_a_child_element_is_one_space_before_the_text_that_follows(string text)
    {
        //Arrange
        const string Group = """<g font-family="Noto Sans" font-size="24">{0}</g>""";

        //Act
        using var bitmap = Draw(string.Format(Group, text));
        using var oneSpace = Draw(string.Format(Group, """<text x="5" y="50">Log in</text>"""));
        using var noSpace = Draw(string.Format(Group, """<text x="5" y="50">Login</text>"""));

        //Assert: as wide as "Log in", which is wider than "Login" by the space
        var (left, _, right, _) = Box(bitmap);
        var expected = Box(oneSpace);
        Assert.True(expected.Right - Box(noSpace).Right >= 4);
        Assert.InRange(left, expected.Left - 1, expected.Left + 1);
        Assert.InRange(right, expected.Right - 1, expected.Right + 1);
    }

    [Theory]
    // an element with a position or a shift of its own: the space before it, or at its start, stays
    [InlineData("""<tspan>I </tspan><tspan dy="5">I</tspan>""", """<tspan>I </tspan><tspan dy="5">I</tspan>""")]
    [InlineData("""<tspan>I</tspan><tspan dy="5"> I</tspan>""", """<tspan>I</tspan><tspan dy="5"> I</tspan>""")]
    [InlineData("""I<tspan dx="3"> I </tspan> I""", """I<tspan dx="3"> I </tspan>I""")]
    [InlineData("""<tspan>I </tspan><tspan baseline-shift="super"> I</tspan>""", """<tspan>I </tspan><tspan baseline-shift="super">I</tspan>""")]
    [InlineData("""<tspan>I </tspan><tspan y="70">I</tspan>""", """<tspan>I </tspan><tspan y="70">I</tspan>""")]
    // the values of x belong to the characters that are left, a space among them
    [InlineData("""<tspan>I</tspan><tspan x="50"> I</tspan>""", """<tspan>I</tspan><tspan x="50"> I</tspan>""")]
    [InlineData("""<tspan>I </tspan><tspan x="50"> I</tspan>""", """<tspan>I </tspan><tspan x="50">I</tspan>""")]
    [InlineData("""<tspan dx="0 0 9">I </tspan> <tspan> I</tspan>""", """<tspan dx="0 0 9">I </tspan><tspan>I</tspan>""")]
    // elements inside others, a links, elements that are empty or not drawn
    [InlineData("""I <a><tspan>I</tspan></a>""", """I <a><tspan>I</tspan></a>""")]
    [InlineData("""<a>I </a><a> I</a>""", """<a>I </a><a>I</a>""")]
    [InlineData("""<tspan>I </tspan><tspan/><tspan> I</tspan>""", """<tspan>I </tspan><tspan/><tspan>I</tspan>""")]
    [InlineData("""<tspan>I </tspan><tspan display="none">M</tspan><tspan>I</tspan>""", """<tspan>I </tspan><tspan>I</tspan>""")]
    [InlineData("""<tspan>I </tspan><tspan systemLanguage="xx">M</tspan>I""", """<tspan>I </tspan>I""")]
    // the no-break space is no white space
    [InlineData("""I<tspan>&#160;&#160; I</tspan>""", """I<tspan>&#160;&#160; I</tspan>""")]
    [InlineData("""&#160;I""", """&#160;I""")]
    // white space alone inside an a element, beside its child elements and between comments
    [InlineData("""I<a> </a>I""", """I<a> </a>I""")]
    [InlineData("""I<a> <tspan>I</tspan></a>""", """I<a> <tspan>I</tspan></a>""")]
    [InlineData("""I<a><tspan>I</tspan> </a>I""", """I<a><tspan>I</tspan> </a>I""")]
    [InlineData("""I<a><a> </a></a>I""", """I<a><a> </a></a>I""")]
    [InlineData("""<tspan>I<a> </a>I</tspan>""", """<tspan>I<a> </a>I</tspan>""")]
    [InlineData("""I<a><!-- a --> <!-- b --></a>I""", """I<a> </a>I""")]
    [InlineData("""I <a> </a> I""", """I <a></a>I""")]
    // title and desc are not text, wherever they stand
    [InlineData("""I<title>M</title>I""", """I<tspan/>I""")]
    [InlineData("""<tspan>I<desc>M</desc></tspan>I""", """<tspan>I</tspan>I""")]
    [InlineData("""I<a> <title>M</title> <tspan>I</tspan> </a>I""", """I<a> <tspan>I</tspan> </a>I""")]
    [InlineData("""<a> <title>M</title> <tspan>I</tspan> </a>""", """<a><tspan>I</tspan></a>""")]
    // nor is what stands in metadata, script, style, an animation element or an element that has no place in a text
    [InlineData("""I<metadata>M</metadata>I""", """I<tspan/>I""")]
    [InlineData("""I<script>M</script>I""", """I<tspan/>I""")]
    [InlineData("""I<style>M</style>I""", """I<tspan/>I""")]
    [InlineData("""I<set attributeName="opacity" to="1">M</set>I""", """I<tspan/>I""")]
    [InlineData("""I<animate attributeName="opacity" from="1" to="1" dur="1s">M</animate>I""", """I<tspan/>I""")]
    [InlineData("""<a><metadata>M</metadata><tspan>I</tspan></a>""", """<a><tspan>I</tspan></a>""")]
    [InlineData("""<tspan>I <style>M</style></tspan> <script>M</script> I""", """<tspan>I </tspan>I""")]
    [InlineData("""I<rect>M</rect>I""", """I<tspan/>I""")]
    [InlineData("""I<defs>M</defs>I""", """I<tspan/>I""")]
    // altGlyph is text, and the space before it stays
    [InlineData("""I <altGlyph>M</altGlyph>""", """I <altGlyph>M</altGlyph>""")]
    [InlineData("""<tspan>I </tspan><altGlyph>M</altGlyph>""", """<tspan>I </tspan><altGlyph>M</altGlyph>""")]
    [InlineData("""<a>I </a> <altGlyph> M</altGlyph>""", """<a>I </a><altGlyph>M</altGlyph>""")]
    public void white_space_is_collapsed_over_the_whole_text(string body, string collapsed)
    {
        //Arrange: the same text with the white space that is left, and all of it kept
        const string Path = """<path id="p" d="M5 90H100" fill="none"/>""";
        var documents = new[]
        {
            """<text x="5" y="40" font-family="Noto Sans" font-size="16"{1}>{0}</text>""",
            """<text x="95" y="40" text-anchor="end" font-family="Noto Sans" font-size="16"{1}>{0}</text>""",
            """<text x="5" y="40" textLength="60" font-family="Noto Sans" font-size="16"{1}>{0}</text>""",
            """<text x="40" y="5" writing-mode="tb" font-family="Noto Sans" font-size="16"{1}>{0}</text>""",
            """<text x="5" y="40" text-decoration="underline" font-family="Noto Sans" font-size="16"{1}>{0}</text>""",
            Path + """<text font-family="Noto Sans" font-size="16"{1}><textPath xlink:href="#p"{1}>{0}</textPath></text>""",
            Path + """<text x="5" y="40" font-family="Noto Sans" font-size="16"{1}>I<textPath xlink:href="#p"{1}>{0}</textPath></text>""",
        };

        foreach (var document in documents)
        {
            //Act
            using var actual = Draw(string.Format(document, "  " + body + "  ", string.Empty));
            using var expected = Draw(string.Format(document, (document.Contains(">I<", StringComparison.Ordinal) ? " " : string.Empty) + collapsed, " xml:space=\"preserve\""));

            //Assert
            Assert.True(CountInk(expected, 0, 100) > 0);
            Assert.True(actual.Pixels.AsSpan().SequenceEqual(expected.Pixels), document);
        }
    }

    [Fact]
    public void tref_takes_all_character_data_of_the_element_it_names()
    {
        //Arrange: SVG 1.1, 10.6
        const string Text = """<defs><text id="r">A<title>B</title><tspan>C</tspan></text></defs><text x="5" y="50" font-family="Noto Sans" font-size="24">{0}</text>""";

        //Act
        using var reference = Draw(string.Format(Text, """<tref xlink:href="#r"/>"""));
        using var letters = Draw(string.Format(Text, "ABC"));
        using var withTitle = Draw(string.Format(Text, """I<tref xlink:href="#r"> <title>M</title> </tref>I"""));
        using var withoutTitle = Draw(string.Format(Text, """I<tref xlink:href="#r"/>I"""));

        //Assert: but the title of the tref itself is not text
        Assert.True(CountInk(letters, 0, 100) > 0);
        Assert.Equal(letters.Pixels, reference.Pixels);
        Assert.Equal(withoutTitle.Pixels, withTitle.Pixels);
    }

    [Fact]
    public void default_and_preserved_white_space_in_one_text_are_as_wide_as_the_suite_says()
    {
        //Act: e-tspan-010, where the second text has to cover the first one
        using var whole = Draw("""<text x="0" y="40" font-family="Noto Sans" font-size="11" xml:space="preserve">  Text  Text   Text  </text>""");
        using var parts = Draw("""<text x="0" y="40" font-family="Noto Sans" font-size="11" xml:space="preserve">  Text  <tspan xml:space="default">  Text  </tspan>  Text  </text>""");

        //Assert
        var (left, _, right, _) = Box(parts);
        var expected = Box(whole);
        Assert.InRange(left, expected.Left - 1, expected.Left + 1);
        Assert.InRange(right, expected.Right - 1, expected.Right + 1);
    }

    [Theory]
    [InlineData("letter-spacing=\"3\"")]
    [InlineData("word-spacing=\"3\"")]
    public void spacing_leaves_the_letters_of_an_arabic_word_joined(string spacing)
    {
        //Arrange: joined, the word is much shorter than its letters by themselves
        const string word = "\u0627\u0644\u064A\u0627\u0628\u0627\u0646";
        using var plain = Draw($"""<text x="5" y="50" font-family="Amiri" font-size="20">{word} {word}</text>""");

        //Act
        using var spaced = Draw($"""<text x="5" y="50" font-family="Amiri" font-size="20" {spacing}>{word} {word}</text>""");

        //Assert
        Assert.InRange(Box(spaced).Right - Box(plain).Right, 1, 6);
    }

    [Fact]
    public void arabic_after_latin_is_joined_and_runs_from_right_to_left()
    {
        //Arrange
        const string word = "\u0627\u0644\u064A\u0627\u0628\u0627\u0646";
        using var alone = Draw($"""<text x="5" y="50" font-family="Amiri" font-size="20">{word}</text>""");

        //Act
        using var mixed = Draw($"""<text x="5" y="50" font-family="Amiri" font-size="20">I {word}</text>""");

        //Assert: the same word, moved to the right
        var (left, _, right, _) = Box(alone);
        var move = Box(mixed).Right - right;
        Assert.True(move > 5);
        var (difference, ink) = (0, 0);
        for (var x = left; x <= right; x++)
        {
            var column = CountInk(alone, x, x + 1);
            difference += Math.Abs(CountInk(mixed, x + move, x + move + 1) - column);
            ink += column;
        }

        Assert.True(difference < ink / 5);
    }

    [Fact]
    public void sideways_letters_of_vertical_text_are_turned_to_the_right_and_run_down()
    {
        //Act: an L, whose foot is at the end of its line and its long stroke at the left of the line
        using var bitmap = Draw("""<text x="50" y="10" writing-mode="tb" font-family="Noto Sans" font-size="60">L</text>""");

        //Assert: turned to the right, the long stroke lies above and the foot hangs at the left
        var (left, top, right, bottom) = Box(bitmap);
        Assert.True(CountInk(bitmap, right - 3, right + 1, top, top + 6) > 8);
        Assert.Equal(0, CountInk(bitmap, right - 3, right + 1, bottom - 4, bottom + 1));
        Assert.True(CountInk(bitmap, left, left + 5, bottom - 4, bottom + 1) > 8);
        Assert.True((bottom - top) < right - left);
    }

    [Fact]
    public void underline_of_vertical_text_runs_down_beside_upright_letters()
    {
        //Act
        using var bitmap = Draw("""<text x="50" y="10" writing-mode="tb" font-family="Mplus 1p" font-size="30" text-decoration="underline">&#x65E5;&#x672C;</text>""");
        using var plain = Draw("""<text x="50" y="10" writing-mode="tb" font-family="Mplus 1p" font-size="30">&#x65E5;&#x672C;</text>""");

        //Assert: some column is drawn over the whole length of the two letters
        var longest = 0;
        for (var x = 0; x < 100; x++)
        {
            longest = Math.Max(longest, CountInk(bitmap, x, x + 1) - CountInk(plain, x, x + 1));
        }

        Assert.True(longest > 50);
    }

    [Theory]
    [InlineData("underline", "fill")]
    [InlineData("overline", "fill")]
    [InlineData("line-through", "fill")]
    [InlineData("underline", "stroke")]
    public void gradient_of_a_line_beside_vertical_text_is_the_one_of_the_letters(string decoration, string property)
    {
        //Arrange: red above, blue below
        const string gradient = """<linearGradient id="g" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="0" y2="100"><stop offset="0" stop-color="red"/><stop offset="1" stop-color="blue"/></linearGradient>""";
        var paint = property == "fill" ? "fill=\"url(#g)\"" : "fill=\"none\" stroke=\"url(#g)\" stroke-width=\"2\"";

        //Act
        using var bitmap = Draw($"""{gradient}<text x="50" y="5" writing-mode="tb" font-family="Mplus 1p" font-size="30" text-decoration="{decoration}" {paint}>&#x65E5;&#x672C;&#x65E5;</text>""");

        //Assert: every pixel has the color of its height
        var count = 0;
        for (var y = 6; y < 94; y++)
        {
            for (var x = 0; x < 100; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Alpha > 60)
                {
                    Assert.InRange((int)pixel.Blue, (int)(y * 2.55f) - 8, (int)(y * 2.55f) + 11);
                    count++;
                }
            }
        }

        Assert.True(count > 100);
    }

    [Fact]
    public void pattern_of_a_line_beside_vertical_text_is_the_one_of_the_letters()
    {
        //Arrange: stripes across, ten high
        const string pattern = """<pattern id="p" patternUnits="userSpaceOnUse" width="100" height="20"><rect width="100" height="10" fill="red"/><rect y="10" width="100" height="10" fill="blue"/></pattern>""";

        //Act
        using var bitmap = Draw($"""{pattern}<text x="50" y="5" writing-mode="tb" font-family="Mplus 1p" font-size="30" text-decoration="underline" fill="url(#p)">&#x65E5;&#x672C;&#x65E5;</text>""");

        //Assert
        for (var y = 5; y < 95; y += 10)
        {
            for (var x = 0; x < 100; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Alpha > 60)
                {
                    Assert.Equal((y / 10) % 2 == 0 ? SKColors.Red : SKColors.Blue, pixel.WithAlpha(255));
                }
            }
        }
    }

    [Fact]
    public void x_of_a_tspan_on_a_path_is_an_offset_along_the_path_and_y_is_ignored()
    {
        //Arrange
        const string path = """<path id="p" d="M0 50H100" fill="none"/>""";
        const string text = "<text font-family=\"Noto Sans\" font-size=\"16\"><textPath xlink:href=\"#p\">I{0}</textPath></text>";

        //Act
        using var one = Draw(path + string.Format(text, """<tspan x="40" y="90">I</tspan>"""));
        using var list = Draw(path + string.Format(text, """<tspan x="40 60" dx="0 0 10">III</tspan>"""));
        using var anchored = Draw(path + string.Format(text, """<tspan x="60" text-anchor="end">III</tspan>"""));

        //Assert
        Assert.True(CountInk(one, 0, 10) > 0);
        Assert.Equal(0, CountInk(one, 10, 40));
        Assert.True(CountInk(one, 40, 50) > 0);
        Assert.True(Box(one).Bottom < 52);
        Assert.True(CountInk(list, 40, 50) > 0);
        Assert.Equal(0, CountInk(list, 50, 60));
        Assert.True(CountInk(list, 60, 66) > 0);
        Assert.True(CountInk(list, 74, 84) > 0);
        Assert.InRange(Box(anchored).Right, 55, 60);
    }

    [Theory]
    [InlineData("<text x=\"10\" y=\"50\" font-family=\"Amiri\" font-size=\"30\" rotate=\"0.01\">{0}</text>")]
    [InlineData("<text x=\"10\" y=\"50\" font-family=\"Amiri\" font-size=\"30\" dx=\"0 0.01 0.01 0.01\">{0}</text>")]
    [InlineData("<path id=\"p\" d=\"M10 50H100\" fill=\"none\"/><text font-family=\"Amiri\" font-size=\"30\"><textPath xlink:href=\"#p\">{0}</textPath></text>")]
    [InlineData("<text x=\"10\" y=\"50\" font-family=\"Amiri\" font-size=\"30\"><tspan dx=\"0\">&#x0647;&#x0627;</tspan><tspan dx=\"0.01\">&#x0644;&#x0648;</tspan></text>")]
    public void arabic_letters_drawn_one_by_one_are_those_of_the_word(string document)
    {
        //Arrange
        const string word = "\u0647\u0627\u0644\u0648";
        using var whole = Draw($"<text x=\"10\" y=\"50\" font-family=\"Amiri\" font-size=\"30\">{word}</text>");

        //Act
        using var letters = Draw(string.Format(document, word));

        //Assert: the same picture but for the edges
        var (difference, ink) = (0, 0);
        for (var y = 0; y < 100; y++)
        {
            for (var x = 0; x < 100; x++)
            {
                var (a, b) = (whole.GetPixel(x, y).Alpha, letters.GetPixel(x, y).Alpha);
                difference += Math.Abs(a - b) > 128 ? 1 : 0;
                ink += a > 128 ? 1 : 0;
            }
        }

        Assert.True(difference < ink / 10);
    }

    [Theory]
    [InlineData("ltr", 10)]
    [InlineData("rtl", 90)]
    public void number_between_two_arabic_parts_of_a_text_stands_between_them(string direction, int x)
    {
        //Arrange
        var text = $"""<text x="{x}" y="50" direction="{direction}" font-family="Amiri" font-size="20"><tspan fill="red">&#x0647;&#x0627;</tspan><tspan fill="lime"> 12 </tspan><tspan fill="blue">&#x0644;&#x0648;</tspan></text>""";

        //Act
        using var bitmap = Draw(text);

        //Assert: read from right to left, in both directions of the text
        var first = MiddleOf(bitmap, SKColors.Red);
        var number = MiddleOf(bitmap, SKColors.Lime);
        var last = MiddleOf(bitmap, SKColors.Blue);
        Assert.True(number < first);
        Assert.True(last < number);
    }

    private static double MiddleOf(SKBitmap bitmap, SKColor color)
    {
        var (sum, count) = (0d, 0);
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Alpha > 128 && pixel.WithAlpha(255) == color)
                {
                    sum += x;
                    count++;
                }
            }
        }

        Assert.True(count > 0);
        return sum / count;
    }

    [Fact]
    public void textLength_spreads_arabic_letters_in_the_order_of_the_line()
    {
        //Arrange: he, alef: the alef is the narrow one, and stands at the left
        //Act
        using var bitmap = Draw("""<text x="10" y="50" font-family="Amiri" font-size="30" textLength="60">&#x0647;&#x0627;</text>""");

        //Assert
        Assert.True(CountInk(bitmap, 10, 22) > 0);
        Assert.Equal(0, CountInk(bitmap, 22, 45));
        Assert.True(CountInk(bitmap, 45, 72) > CountInk(bitmap, 10, 22));
    }

    private SKBitmap Draw(string body)
    {
        using var svg = new SKSvg();
        SetTypefaceProviders(svg.Settings);
        svg.FromSvg($"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"100\" height=\"100\">{body}</svg>");
        var bitmap = new SKBitmap(new SKImageInfo(100, 100, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        svg.Draw(canvas);
        return bitmap;
    }

    private static int CountGreen(SKBitmap bitmap) => Array.FindAll(bitmap.Pixels, pixel => pixel == Green).Length;

    private static int CountInk(SKBitmap bitmap, int left, int right, int top = 0, int bottom = 100)
    {
        var count = 0;
        for (var y = Math.Max(top, 0); y < Math.Min(bottom, 100); y++)
        {
            for (var x = Math.Max(left, 0); x < Math.Min(right, 100); x++)
            {
                count += bitmap.GetPixel(x, y).Alpha > 100 ? 1 : 0;
            }
        }

        return count;
    }

    private static (int Left, int Top, int Right, int Bottom) Box(SKBitmap bitmap)
    {
        var (left, top, right, bottom) = (100, 100, -1, -1);
        for (var y = 0; y < 100; y++)
        {
            for (var x = 0; x < 100; x++)
            {
                if (bitmap.GetPixel(x, y).Alpha > 100)
                {
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
                }
            }
        }

        return (left, top, right, bottom);
    }
}
