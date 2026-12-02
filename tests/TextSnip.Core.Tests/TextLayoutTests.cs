using TextSnip.Core;

namespace TextSnip.Core.Tests;

public class TextLayoutTests
{
    private static readonly string NL = Environment.NewLine;

    /// <summary>A line of body text, 20 px tall, with the usual 8 px between lines.</summary>
    private static OcrLineBox Body(int row, string text, double width = 500, double left = 0) =>
        new(text, left, row * 28, left + width, row * 28 + 20);

    [Fact]
    public void Wrapped_lines_of_a_paragraph_are_joined()
    {
        var lines = new[]
        {
            Body(0, "This guide explains how the"),
            Body(1, "app works and why."),
        };

        Assert.Equal("This guide explains how the app works and why.", TextLayout.Format(lines, joinLines: true));
        Assert.Equal($"This guide explains how the{NL}app works and why.", TextLayout.Format(lines, joinLines: false));
    }

    [Fact]
    public void A_visible_gap_starts_a_new_paragraph()
    {
        var lines = new[]
        {
            Body(0, "First paragraph ends here."),
            Body(2, "Second paragraph."), // one empty row between them
        };

        Assert.Equal($"First paragraph ends here.{NL}{NL}Second paragraph.", TextLayout.Format(lines, joinLines: true));
    }

    [Fact]
    public void A_larger_title_is_its_own_block_even_without_a_gap()
    {
        var lines = new[]
        {
            new OcrLineBox("Getting started", 0, 0, 300, 34),
            new OcrLineBox("This guide explains how the", 0, 40, 500, 60),
            new OcrLineBox("app works.", 0, 68, 200, 88),
        };

        Assert.Equal(
            new[] { LineBreak.None, LineBreak.Paragraph, LineBreak.Wrap },
            TextLayout.Classify(lines));
    }

    [Fact]
    public void List_items_stay_on_their_own_lines()
    {
        var lines = new[]
        {
            Body(0, "Install:", width: 120),
            Body(1, "- Download the file", width: 260),
            Body(2, "- Run it", width: 110),
            Body(3, "2) Open the menu", width: 240),
        };

        Assert.Equal(
            $"Install:{NL}- Download the file{NL}- Run it{NL}2) Open the menu",
            TextLayout.Format(lines, joinLines: true));
    }

    [Fact]
    public void A_line_that_ends_early_ends_its_sentence()
    {
        var lines = new[]
        {
            Body(0, "Name: Ana"),
            Body(1, "City: Lima", width: 500),
        };
        lines[0] = lines[0] with { Right = 150 };

        Assert.Equal($"Name: Ana{NL}City: Lima", TextLayout.Format(lines, joinLines: true));
    }

    [Fact]
    public void An_indented_first_line_still_belongs_to_its_paragraph()
    {
        var lines = new[]
        {
            Body(0, "Once upon a time there", width: 460, left: 40),
            Body(1, "was a small app.", width: 500),
        };

        Assert.Equal("Once upon a time there was a small app.", TextLayout.Format(lines, joinLines: true));
    }

    [Fact]
    public void Words_split_with_a_hyphen_are_rejoined()
    {
        var lines = new[]
        {
            Body(0, "the recog-"),
            Body(1, "nition engine"),
        };

        Assert.Equal("the recognition engine", TextLayout.Format(lines, joinLines: true));
    }

    [Fact]
    public void Blocks_are_the_titles_paragraphs_and_lists_in_order()
    {
        var lines = new[]
        {
            new OcrLineBox("Getting started", 10, 0, 300, 34),
            new OcrLineBox("This guide explains how the", 0, 40, 500, 60),
            new OcrLineBox("app works.", 0, 68, 200, 88),
        };

        Assert.Equal(
            ["Getting started", "This guide explains how the app works."],
            TextLayout.Blocks(lines, joinLines: true));
    }

    [Fact]
    public void Extra_spaces_and_empty_lines_are_removed()
    {
        var lines = new[]
        {
            Body(0, "  hello    world "),
            Body(1, "   "),
        };

        Assert.Equal("hello world", TextLayout.Format(lines, joinLines: true));
        Assert.Equal(string.Empty, TextLayout.Format([], joinLines: true));
    }
}
