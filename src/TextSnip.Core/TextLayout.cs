using System.Text;
using System.Text.RegularExpressions;

namespace TextSnip.Core;

/// <summary>One recognized line and the box around its words, in image pixels.</summary>
public sealed record OcrLineBox(string Text, double Left, double Top, double Right, double Bottom)
{
    public double Height => Bottom - Top;

    public double Width => Right - Left;
}

/// <summary>How a line is separated from the one before it.</summary>
public enum LineBreak
{
    /// <summary>The first line.</summary>
    None,

    /// <summary>The text simply wrapped: same sentence, same paragraph.</summary>
    Wrap,

    /// <summary>A real line break inside a block, such as the next item of a list.</summary>
    Line,

    /// <summary>A new block: a visible gap, or a change of text size (a title above a paragraph).</summary>
    Paragraph,
}

/// <summary>
/// Rebuilds the structure of the text (titles, paragraphs, lists) from where the OCR found each line,
/// because the engine only returns the lines themselves.
/// </summary>
public static partial class TextLayout
{
    /// <summary>A vertical gap larger than this fraction of the text height starts a new block.</summary>
    private const double ParagraphGap = 0.75;

    /// <summary>A line this much taller or shorter than the previous one is a different kind of text (a title).</summary>
    private const double SizeChange = 1.4;

    /// <summary>A line shorter than this fraction of its block's width ended early, so the next one starts a new line.</summary>
    private const double ShortLine = 0.75;

    /// <summary>
    /// Builds the text with the original structure. Blocks are separated by a blank line; when
    /// <paramref name="joinLines"/> is true, wrapped lines are merged into one, otherwise every visual line is kept.
    /// </summary>
    public static string Format(IReadOnlyList<OcrLineBox> lines, bool joinLines) =>
        Join(Blocks(lines, joinLines));

    /// <summary>Joins block texts the way <see cref="Format"/> does: with a blank line between blocks.</summary>
    public static string Join(IEnumerable<string> blocks) =>
        string.Join(Environment.NewLine + Environment.NewLine, blocks);

    /// <summary>The blocks of the text (titles, paragraphs, lists), in order.</summary>
    public static IReadOnlyList<string> Blocks(IReadOnlyList<OcrLineBox> lines, bool joinLines)
    {
        var cleaned = lines
            .Select(l => l with { Text = Spaces().Replace(l.Text, " ").Trim() })
            .Where(l => l.Text.Length > 0)
            .ToList();
        var breaks = Classify(cleaned);

        var blocks = new List<string>();
        var text = new StringBuilder();

        void Finish()
        {
            if (text.Length > 0)
            {
                blocks.Add(text.ToString());
            }

            text.Clear();
        }

        for (var i = 0; i < cleaned.Count; i++)
        {
            var line = cleaned[i].Text;
            switch (breaks[i])
            {
                case LineBreak.Paragraph:
                    Finish();
                    break;
                case LineBreak.Line:
                    text.Append(Environment.NewLine);
                    break;
                case LineBreak.Wrap when !joinLines:
                    text.Append(Environment.NewLine);
                    break;
                case LineBreak.Wrap when EndsWithSplitWord(text) && char.IsLower(line[0]):
                    text.Length--; // drop the hyphen and glue the two halves of the word
                    break;
                case LineBreak.Wrap:
                    text.Append(' ');
                    break;
            }

            text.Append(line);
        }

        Finish();
        return blocks;
    }

    /// <summary>Decides, for every line, how it is separated from the previous one.</summary>
    public static IReadOnlyList<LineBreak> Classify(IReadOnlyList<OcrLineBox> lines)
    {
        var result = new LineBreak[lines.Count];
        if (lines.Count == 0)
        {
            return result;
        }

        var textHeight = Median(lines.Select(l => l.Height));

        // First pass: blocks, separated by gaps or by a change of text size.
        for (var i = 1; i < lines.Count; i++)
        {
            var previous = lines[i - 1];
            var line = lines[i];
            var gap = line.Top - previous.Bottom;
            var reference = Math.Max(textHeight, Math.Min(previous.Height, line.Height));
            var ratio = Math.Max(previous.Height, line.Height) / Math.Max(1, Math.Min(previous.Height, line.Height));

            result[i] = gap > ParagraphGap * reference || ratio >= SizeChange ? LineBreak.Paragraph : LineBreak.Wrap;
        }

        // Second pass: inside each block, find the lines that start a new line instead of continuing the sentence.
        var start = 0;
        while (start < lines.Count)
        {
            var end = start + 1;
            while (end < lines.Count && result[end] != LineBreak.Paragraph)
            {
                end++;
            }

            var blockWidth = lines.Skip(start).Take(end - start).Max(l => l.Width);
            var blockLeft = lines.Skip(start).Take(end - start).Min(l => l.Left);
            for (var i = start + 1; i < end; i++)
            {
                var previous = lines[i - 1];
                var line = lines[i];
                var endedEarly = previous.Width < ShortLine * blockWidth;
                var indented = Math.Abs(line.Left - previous.Left) > previous.Height
                    && line.Left - blockLeft > previous.Height; // a hanging indent of the first line is still a paragraph
                if (endedEarly || indented || StartsListItem(line.Text) || previous.Text.EndsWith(':'))
                {
                    result[i] = LineBreak.Line;
                }
            }

            start = end;
        }

        return result;
    }

    private static bool StartsListItem(string text) => ListMarker().IsMatch(text);

    private static bool EndsWithSplitWord(StringBuilder sb) =>
        sb.Length >= 2 && sb[^1] == '-' && char.IsLetter(sb[^2]);

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return sorted.Length == 0 ? 0 : sorted[sorted.Length / 2];
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    /// <summary>Bullets (-, •, *, ·, ▪, ►) and numbering such as "1.", "2)", "a)" or "iv.".</summary>
    [GeneratedRegex(@"^([-–—•*·▪►]\s|(\d{1,3}|[a-zA-Z]|[ivxIVX]{1,4})[.)]\s)")]
    private static partial Regex ListMarker();
}
