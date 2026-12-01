using TextSnip.Core;

namespace TextSnip.Core.Tests;

public class TextCleanerTests
{
    private static readonly string NL = Environment.NewLine;

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n \t ")]
    public void Clean_returns_empty_for_blank_input(string? input)
    {
        Assert.Equal(string.Empty, TextCleaner.Clean(input, joinLines: false));
        Assert.Equal(string.Empty, TextCleaner.Clean(input, joinLines: true));
    }

    [Fact]
    public void Clean_collapses_repeated_spaces_and_trims_each_line()
    {
        var result = TextCleaner.Clean("  hello    world \t again  ", joinLines: false);

        Assert.Equal("hello world again", result);
    }

    [Fact]
    public void Clean_keeps_line_breaks_when_not_joining()
    {
        var result = TextCleaner.Clean("first line\r\nsecond line\rthird line", joinLines: false);

        Assert.Equal($"first line{NL}second line{NL}third line", result);
    }

    [Fact]
    public void Clean_removes_blank_lines_at_the_start_and_end()
    {
        var result = TextCleaner.Clean("\n\nhello\nworld\n\n", joinLines: false);

        Assert.Equal($"hello{NL}world", result);
    }

    [Fact]
    public void Clean_joins_lines_into_one_paragraph()
    {
        var result = TextCleaner.Clean("This is a\nsentence split\nover three lines.", joinLines: true);

        Assert.Equal("This is a sentence split over three lines.", result);
    }

    [Fact]
    public void Clean_keeps_paragraphs_separate_when_joining()
    {
        var result = TextCleaner.Clean("First para\ncontinues here.\n\nSecond para.", joinLines: true);

        Assert.Equal($"First para continues here.{NL}{NL}Second para.", result);
    }

    [Fact]
    public void Clean_rejoins_a_word_split_with_a_hyphen_before_a_lowercase_letter()
    {
        var result = TextCleaner.Clean("an exam-\nple of hyphenation", joinLines: true);

        Assert.Equal("an example of hyphenation", result);
    }

    [Fact]
    public void Clean_keeps_the_hyphen_when_the_next_line_starts_with_a_capital()
    {
        var result = TextCleaner.Clean("the New York-\nBoston line", joinLines: true);

        Assert.Equal("the New York- Boston line", result);
    }

    [Fact]
    public void Clean_does_not_treat_a_lone_dash_as_a_split_word()
    {
        var result = TextCleaner.Clean("price -\nlow", joinLines: true);

        Assert.Equal("price - low", result);
    }
}
