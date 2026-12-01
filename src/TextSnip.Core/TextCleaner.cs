using System.Text;
using System.Text.RegularExpressions;

namespace TextSnip.Core;

/// <summary>
/// Cleans the raw text returned by OCR before it is copied to the clipboard.
/// </summary>
public static class TextCleaner
{
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.Compiled);

    /// <summary>
    /// Normalizes whitespace and optionally joins the lines of each paragraph.
    /// </summary>
    /// <param name="text">Raw OCR text, one visual line per line.</param>
    /// <param name="joinLines">
    /// When true, consecutive lines are merged into a single paragraph (a blank line starts a new
    /// one) and a word split with a hyphen at the end of a line is rejoined.
    /// When false, the original line breaks are kept.
    /// </param>
    public static string Clean(string? text, bool joinLines)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n')
            .Select(NormalizeSpaces)
            .ToList();

        while (lines.Count > 0 && lines[0].Length == 0)
        {
            lines.RemoveAt(0);
        }

        while (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        if (!joinLines)
        {
            return string.Join(Environment.NewLine, lines);
        }

        var paragraphs = new List<string>();
        var current = new StringBuilder();

        foreach (var line in lines)
        {
            if (line.Length == 0)
            {
                if (current.Length > 0)
                {
                    paragraphs.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            if (current.Length == 0)
            {
                current.Append(line);
            }
            else if (EndsWithSplitWord(current) && char.IsLower(line[0]))
            {
                current.Length--; // drop the hyphen and glue the two halves of the word
                current.Append(line);
            }
            else
            {
                current.Append(' ').Append(line);
            }
        }

        if (current.Length > 0)
        {
            paragraphs.Add(current.ToString());
        }

        return string.Join(Environment.NewLine + Environment.NewLine, paragraphs);
    }

    private static string NormalizeSpaces(string line) => Whitespace.Replace(line, " ").Trim();

    private static bool EndsWithSplitWord(StringBuilder sb) =>
        sb.Length >= 2 && sb[sb.Length - 1] == '-' && char.IsLetter(sb[sb.Length - 2]);
}
