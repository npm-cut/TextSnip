using System.Globalization;
using System.Net.Http;
using TextSnip.Core;

namespace TextSnip;

/// <summary>
/// Translates text with Google Translate's free public web endpoint. Unlike OCR, this needs the internet and
/// sends the text to Google, so the app asks for permission before the first translation.
/// </summary>
/// <remarks>
/// This is the endpoint the Google Translate web widgets use: it needs no account or API key, but it is not an
/// official API, so Google may limit or change it. If that happens, only this class has to change.
/// </remarks>
internal static class TranslationService
{
    private const string Endpoint = "https://translate.googleapis.com/translate_a/single";

    /// <summary>Above this length the text is cut, to keep the request reasonable.</summary>
    public const int MaxLength = 5000;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    /// <summary>Target languages offered in the menu (Google language codes).</summary>
    public static readonly IReadOnlyList<(string Code, string Name)> Languages =
    [
        ("es", "Spanish"),
        ("en", "English"),
        ("pt", "Portuguese"),
        ("fr", "French"),
        ("de", "German"),
        ("it", "Italian"),
        ("ja", "Japanese"),
        ("ko", "Korean"),
        ("zh-CN", "Chinese (Simplified)"),
        ("ru", "Russian"),
    ];

    /// <summary>The Windows display language when it is in the list, otherwise Spanish.</summary>
    public static string DefaultTarget
    {
        get
        {
            var windows = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return Languages.Any(l => l.Code == windows) ? windows : "es";
        }
    }

    public static string NameOf(string? code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return "unknown";
        }

        var known = Languages.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));
        if (known.Name is not null)
        {
            return known.Name;
        }

        try
        {
            return CultureInfo.GetCultureInfo(code).EnglishName;
        }
        catch (CultureNotFoundException)
        {
            return code;
        }
    }

    /// <summary>Translates the text to the target language; the source language is detected automatically.</summary>
    public static async Task<TranslationResult> TranslateAsync(string text, string targetLanguage)
    {
        if (text.Length > MaxLength)
        {
            text = text[..MaxLength];
        }

        // The text goes in the body (POST), so long selections do not hit URL length limits.
        var url = $"{Endpoint}?client=gtx&sl=auto&tl={Uri.EscapeDataString(targetLanguage)}&dt=t&ie=UTF-8&oe=UTF-8";
        using var body = new FormUrlEncodedContent([new KeyValuePair<string, string>("q", text)]);

        HttpResponseMessage response;
        try
        {
            response = await Http.PostAsync(url, body);
        }
        catch (TaskCanceledException ex)
        {
            throw new TranslationException("Google Translate did not answer in time. Check your connection.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new TranslationException("Could not reach Google Translate. Check your internet connection.", ex);
        }

        using (response)
        {
            if ((int)response.StatusCode == 429)
            {
                throw new TranslationException("Google Translate is limiting requests. Wait a few minutes and try again.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new TranslationException($"Google Translate answered with an error ({(int)response.StatusCode}).");
            }

            var json = await response.Content.ReadAsStringAsync();
            try
            {
                return GoogleTranslateResponse.Parse(json);
            }
            catch (FormatException ex)
            {
                throw new TranslationException(ex.Message, ex);
            }
        }
    }
}

internal sealed class TranslationException(string message, Exception? inner = null) : Exception(message, inner);
