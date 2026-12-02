using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace TextSnip.Core;

/// <summary>A change to make in a text: replace <c>Length</c> characters at <c>Start</c>.</summary>
public readonly record struct TextReplacement(int Start, int Length, string Replacement);

/// <summary>
/// Fixes the typical mistakes of OCR: misplaced spaces around punctuation, missing accents and letters
/// the engine confuses (l, I and 1; 0 and O; rn and m).
/// </summary>
/// <remarks>
/// It is deliberately cautious. A spell checker flags every word it does not know, including names and
/// technical terms, so a suggestion is only taken when it looks like an OCR slip of the same word, never
/// when it is a different word.
/// </remarks>
public static partial class TextFixer
{
    /// <summary>Pairs of characters the OCR engine mistakes for each other.</summary>
    private static readonly (char A, char B)[] Confusables =
    [
        ('l', 'I'), ('l', '1'), ('I', '1'), ('l', 'i'), ('0', 'O'), ('0', 'o'), ('5', 'S'), ('8', 'B'),
        ('c', 'e'), ('u', 'v'), ('n', 'h'),
    ];

    /// <summary>Letter groups the OCR engine reads as other groups.</summary>
    private static readonly (string A, string B)[] ConfusableGroups = [("rn", "m"), ("vv", "w"), ("cl", "d"), ("ii", "ü")];

    /// <summary>Fixes the spacing around punctuation, line by line (line breaks are kept).</summary>
    public static string FixPunctuation(string text)
    {
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            line = SpaceBeforeClosing().Replace(line, "$1");
            line = SpaceAfterOpening().Replace(line, "$1");
            line = MissingSpaceAfterComma().Replace(line, "$1 ");
            line = MissingSpaceAfterSentence().Replace(line, "$1 ");
            lines[i] = line;
        }

        return string.Join('\n', lines);
    }

    /// <summary>
    /// The suggestion to use for a word the spell checker flagged, or null to leave the word alone.
    /// Only a suggestion that is the same word with its accents restored, or with letters the OCR confuses, is taken.
    /// </summary>
    public static string? ChooseCorrection(string word, IEnumerable<string> suggestions)
    {
        if (word.Length < 2 || !word.Any(char.IsLetter))
        {
            return null;
        }

        foreach (var suggestion in suggestions.Take(5))
        {
            if (suggestion == word || suggestion.Contains(' '))
            {
                continue;
            }

            var candidate = MatchCase(word, suggestion);
            if (candidate == word)
            {
                continue;
            }

            if (SameIgnoringAccents(word, candidate) || IsOcrSlip(word, candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// The words the OCR may have meant: <paramref name="word"/> with one confused character or letter group
    /// swapped (vvindow -> window, heIlo -> hello, c0mputer -> computer). A dictionary then says which are real words.
    /// </summary>
    public static IEnumerable<string> OcrVariants(string word)
    {
        if (word.Length < 4)
        {
            // Short words are only tried with I and l swapped: in most screen fonts they look exactly the same
            // (Ia -> la, Ios -> los), while other swaps in a short word too easily make a different word.
            if (word.Length >= 2 && word.Contains('I'))
            {
                yield return word.Replace('I', 'l');
            }

            yield break;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal) { word };
        foreach (var (a, b) in ConfusableGroups)
        {
            foreach (var variant in ReplaceOneOccurrence(word, a, b).Concat(ReplaceOneOccurrence(word, b, a)))
            {
                if (seen.Add(variant))
                {
                    yield return variant;
                }
            }
        }

        for (var i = 0; i < word.Length; i++)
        {
            foreach (var (a, b) in Confusables)
            {
                var other = word[i] == a ? b : word[i] == b ? a : '\0';
                if (other == '\0')
                {
                    continue;
                }

                var variant = string.Concat(word.AsSpan(0, i), other.ToString(), word.AsSpan(i + 1));
                if (seen.Add(variant))
                {
                    yield return variant;
                }
            }
        }

        // A digit inside a word is nearly always a letter (l0s, 5ystem): replace them all at once.
        if (word.Any(char.IsDigit) && word.Any(char.IsLetter))
        {
            var lettersOnly = new string(word.Select(c => c switch
            {
                '0' => 'o',
                '1' => 'l',
                '5' => 's',
                '8' => 'B',
                _ => c,
            }).ToArray());
            if (seen.Add(lettersOnly))
            {
                yield return lettersOnly;
            }
        }
    }

    /// <summary>Words that mix letters and digits (c0mputer). Spell checkers skip them, so they are looked at separately.</summary>
    public static IEnumerable<(int Start, int Length)> MixedWords(string text) =>
        MixedWord().Matches(text).Select(m => (m.Index, m.Length));

    /// <summary>Gives the suggestion the capitalization of the word (CANCION -> CANCIÓN, Cancion -> Canción).</summary>
    public static string MatchCase(string word, string suggestion)
    {
        var letters = word.Where(char.IsLetter).ToList();
        if (letters.Count > 1 && letters.All(char.IsUpper))
        {
            return suggestion.ToUpper(CultureInfo.InvariantCulture);
        }

        // A capital that is itself the misread letter (the I of "Ia") is not a real capital.
        if (char.IsUpper(word[0]) && char.IsLower(suggestion[0])
            && char.ToLowerInvariant(word[0]) == suggestion[0])
        {
            return char.ToUpper(suggestion[0], CultureInfo.InvariantCulture) + suggestion[1..];
        }

        return suggestion;
    }

    /// <summary>Applies the replacements (positions refer to the original text).</summary>
    public static string Apply(string text, IEnumerable<TextReplacement> replacements)
    {
        var result = new StringBuilder(text);
        foreach (var r in replacements.OrderByDescending(r => r.Start))
        {
            if (r.Start < 0 || r.Start + r.Length > text.Length)
            {
                continue;
            }

            result.Remove(r.Start, r.Length).Insert(r.Start, r.Replacement);
        }

        return result.ToString();
    }

    public static string RemoveAccents(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var result = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                result.Append(c);
            }
        }

        return result.ToString().Normalize(NormalizationForm.FormC);
    }

    private static bool SameIgnoringAccents(string word, string suggestion) =>
        string.Equals(RemoveAccents(word), RemoveAccents(suggestion), StringComparison.Ordinal);

    /// <summary>True when the two differ only by one or two characters the OCR confuses, or by one confused group.</summary>
    private static bool IsOcrSlip(string word, string suggestion)
    {
        if (word.Length == suggestion.Length)
        {
            var differences = 0;
            for (var i = 0; i < word.Length; i++)
            {
                if (word[i] == suggestion[i])
                {
                    continue;
                }

                if (!AreConfusable(word[i], suggestion[i]) || ++differences > 2)
                {
                    return false;
                }
            }

            // A one-letter difference in a short word is too often a different word ("cat" and "eat").
            return differences > 0 && (differences == 1 ? word.Length >= 4 : word.Length >= 6);
        }

        foreach (var (a, b) in ConfusableGroups)
        {
            if (ReplaceOneOccurrence(word, a, b).Contains(suggestion) || ReplaceOneOccurrence(word, b, a).Contains(suggestion))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Every word made by replacing one occurrence of <paramref name="from"/> (rnodern -> modern, rnoderm).</summary>
    private static IEnumerable<string> ReplaceOneOccurrence(string word, string from, string to)
    {
        for (var index = word.IndexOf(from, StringComparison.Ordinal);
             index >= 0;
             index = word.IndexOf(from, index + 1, StringComparison.Ordinal))
        {
            yield return string.Concat(word.AsSpan(0, index), to, word.AsSpan(index + from.Length));
        }
    }

    private static bool AreConfusable(char x, char y)
    {
        // Accents count as confusable too: the engine often drops or swaps them.
        if (RemoveAccents(x.ToString()) == RemoveAccents(y.ToString()))
        {
            return true;
        }

        foreach (var (a, b) in Confusables)
        {
            if ((x == a && y == b) || (x == b && y == a))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A word of 4 or more characters with at least one letter and one digit inside it.</summary>
    [GeneratedRegex(@"\b(?=\w*\p{L})(?=\w*\d)[\p{L}\d]{4,}\b")]
    private static partial Regex MixedWord();

    /// <summary>"hola , amigo" -> "hola, amigo"; also before . ; : ! ? and closing brackets (not before "...").</summary>
    [GeneratedRegex(@"(?<=\S)[ \t]+([,;:!?)\]}»”]|\.(?!\.))")]
    private static partial Regex SpaceBeforeClosing();

    /// <summary>"( hola" -> "(hola", "¿ qué" -> "¿qué".</summary>
    [GeneratedRegex(@"([(\[{«“¿¡])[ \t]+")]
    private static partial Regex SpaceAfterOpening();

    /// <summary>"hola,amigo" -> "hola, amigo" (numbers such as 1,5 are left alone).</summary>
    [GeneratedRegex(@"(?<=\p{L})([,;])(?=\p{L})")]
    private static partial Regex MissingSpaceAfterComma();

    /// <summary>"fin.Luego" -> "fin. Luego" (abbreviations such as U.S.A or e.g. are left alone).</summary>
    [GeneratedRegex(@"(?<=\p{Ll}{2})([.!?])(?=\p{Lu}\p{Ll})")]
    private static partial Regex MissingSpaceAfterSentence();
}
