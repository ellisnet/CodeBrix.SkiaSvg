using System.Linq;
using CodeBrix.SkiaSvg.Model.Services;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests.Model;

public class BidiTextTests
{
    // Hebrew letters stand for right-to-left text here: each run is given as it is in the text, the order is the one
    // in the line.
    [Theory]
    [InlineData("abc \u05D0\u05D1", "abc |<\u05D0\u05D1")]
    [InlineData("\u05D0\u05D1 abc", "<\u05D0\u05D1| abc")]
    [InlineData("\u05D0\u05D1.", "<\u05D0\u05D1|.")]
    [InlineData("a \u05D0 12 \u05D1 b", "a |< \u05D1|12|<\u05D0 | b")]
    [InlineData("\u05D0 1,5 \u05D1", "< \u05D1|1,5|<\u05D0 ")]
    [InlineData("a 12 \u05D0", "a 12 |<\u05D0")]
    [InlineData("\u202B\u05D0 abc \u05D1\u202C", "< \u05D1|abc|<\u05D0 ")]
    [InlineData("\u202B\u05D0\u05D1.\u202C", "<\u05D0\u05D1.")]
    [InlineData("\u202Eab \u05D0\u202C", "<ab \u05D0")]
    [InlineData("\u202Dab \u05D0\u202C", "ab \u05D0")]
    public void runs_stand_in_the_order_of_the_line(string text, string expected)
    {
        //Act
        var runs = BidiText.GetVisualRuns(text);

        //Assert
        Assert.Equal(expected, string.Join("|", runs.Select(run => (run.IsRightToLeft ? "<" : "") + text.Substring(run.Start, run.Length))));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("a 12.5 \u65E5\u672C")]
    [InlineData("...")]
    public void text_without_right_to_left_letters_is_one_piece(string text)
    {
        //Act and assert
        Assert.Null(BidiText.GetVisualRuns(text));
    }
}
