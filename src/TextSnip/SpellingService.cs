using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using TextSnip.Core;

namespace TextSnip;

/// <summary>
/// Fixes the recognized text with the spell checker built into Windows (the one Windows uses for typing).
/// It works offline, with the dictionaries of the languages installed in Windows. Only OCR slips are
/// corrected (see <see cref="TextFixer"/>); names and unknown words are left as they are.
/// </summary>
internal static class SpellingService
{
    private static readonly Dictionary<string, ISpellChecker?> Checkers = new(StringComparer.OrdinalIgnoreCase);
    private static ISpellCheckerFactory? _factory;
    private static bool _unavailable;

    /// <summary>Fixes punctuation spacing, then accents and OCR slips. Never throws: on any problem the text is returned as it was.</summary>
    public static string Fix(string text, string? languageTag)
    {
        var fixedText = TextFixer.FixPunctuation(text);
        try
        {
            var checker = GetChecker(languageTag);
            return checker is null ? fixedText : FixSpelling(fixedText, checker);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException)
        {
            return fixedText;
        }
    }

    private static string FixSpelling(string text, ISpellChecker checker)
    {
        var replacements = new List<TextReplacement>();
        var errors = checker.Check(text);
        while (errors.Next(out var error) == 0 && error is not null)
        {
            var start = (int)error.StartIndex;
            var length = (int)error.Length;
            if (start < 0 || length <= 0 || start + length > text.Length)
            {
                continue;
            }

            var word = text.Substring(start, length);
            var replacement = error.CorrectiveAction switch
            {
                // Windows' own autocorrect list ("teh" -> "the"): still checked, so it cannot change a different word.
                CorrectiveAction.Replace => TextFixer.ChooseCorrection(word, [error.Replacement]),
                CorrectiveAction.GetSuggestions => TextFixer.ChooseCorrection(word, Suggestions(checker, word)),
                _ => null,
            };

            replacement ??= FirstRealVariant(checker, word);
            if (replacement is not null)
            {
                replacements.Add(new TextReplacement(start, length, replacement));
            }
        }

        // The checker skips words with digits in them, which is exactly how OCR breaks some words (c0mputer).
        foreach (var (start, length) in TextFixer.MixedWords(text))
        {
            if (replacements.All(r => r.Start != start) && FirstRealVariant(checker, text.Substring(start, length)) is { } replacement)
            {
                replacements.Add(new TextReplacement(start, length, replacement));
            }
        }

        return TextFixer.Apply(text, replacements);
    }

    /// <summary>The first OCR variant of the word that the dictionary knows, or null.</summary>
    private static string? FirstRealVariant(ISpellChecker checker, string word)
    {
        foreach (var variant in TextFixer.OcrVariants(word).Take(80))
        {
            if (IsKnownWord(checker, variant))
            {
                return TextFixer.MatchCase(word, variant);
            }
        }

        return null;
    }

    private static bool IsKnownWord(ISpellChecker checker, string word) =>
        !word.Any(char.IsDigit) && checker.Check(word).Next(out _) != 0;

    private static List<string> Suggestions(ISpellChecker checker, string word)
    {
        var result = new List<string>();
        var suggestions = checker.Suggest(word);
        var buffer = new string[1];
        while (result.Count < 5 && suggestions.Next(1, buffer, IntPtr.Zero) == 0)
        {
            result.Add(buffer[0]);
        }

        return result;
    }

    /// <summary>The checker for the language, or for another variant of it (es-MX when only es-ES is installed).</summary>
    private static ISpellChecker? GetChecker(string? languageTag)
    {
        var tag = string.IsNullOrWhiteSpace(languageTag) ? System.Globalization.CultureInfo.CurrentUICulture.Name : languageTag;
        if (Checkers.TryGetValue(tag, out var cached))
        {
            return cached;
        }

        ISpellChecker? checker = null;
        var factory = GetFactory();
        if (factory is not null)
        {
            var supported = factory.IsSupported(tag) ? tag : FindVariant(factory, tag);
            if (supported is not null)
            {
                checker = factory.CreateSpellChecker(supported);
            }
        }

        Checkers[tag] = checker;
        return checker;
    }

    private static string? FindVariant(ISpellCheckerFactory factory, string tag)
    {
        var prefix = tag.Split('-')[0] + "-";
        var languages = factory.SupportedLanguages;
        var buffer = new string[1];
        while (languages.Next(1, buffer, IntPtr.Zero) == 0)
        {
            if (buffer[0].StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                || string.Equals(buffer[0], tag.Split('-')[0], StringComparison.OrdinalIgnoreCase))
            {
                return buffer[0];
            }
        }

        return null;
    }

    private static ISpellCheckerFactory? GetFactory()
    {
        if (_factory is not null || _unavailable)
        {
            return _factory;
        }

        try
        {
            var type = Type.GetTypeFromCLSID(new Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC"));
            _factory = type is null ? null : (ISpellCheckerFactory?)Activator.CreateInstance(type);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            _factory = null;
        }

        _unavailable = _factory is null;
        return _factory;
    }

    // The Windows Spell Checking API (spellcheck.h). Methods must stay in the order of the native interfaces.

    private enum CorrectiveAction
    {
        None = 0,
        GetSuggestions = 1,
        Replace = 2,
        Delete = 3,
    }

    [ComImport]
    [Guid("8E018A9D-2415-4677-BF08-794EA61F94BB")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellCheckerFactory
    {
        IEnumString SupportedLanguages { get; }

        [return: MarshalAs(UnmanagedType.Bool)]
        bool IsSupported([MarshalAs(UnmanagedType.LPWStr)] string languageTag);

        ISpellChecker CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string languageTag);
    }

    [ComImport]
    [Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellChecker
    {
        string LanguageTag { [return: MarshalAs(UnmanagedType.LPWStr)] get; }

        IEnumSpellingError Check([MarshalAs(UnmanagedType.LPWStr)] string text);

        IEnumString Suggest([MarshalAs(UnmanagedType.LPWStr)] string word);
    }

    [ComImport]
    [Guid("803E3BD4-2828-4410-8290-418D1D73C762")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumSpellingError
    {
        /// <summary>S_OK (0) with an error, or S_FALSE (1) when there are no more.</summary>
        [PreserveSig]
        int Next(out ISpellingError? error);
    }

    [ComImport]
    [Guid("B7C82D61-FBE8-4B47-9B27-6C0D2E0DE0A3")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellingError
    {
        uint StartIndex { get; }

        uint Length { get; }

        CorrectiveAction CorrectiveAction { get; }

        string Replacement { [return: MarshalAs(UnmanagedType.LPWStr)] get; }
    }
}
