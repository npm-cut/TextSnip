using System.Text;
using System.Text.Json;

namespace TextSnip.Core;

/// <summary>The translated text and the language the service detected in the original.</summary>
public sealed record TranslationResult(string Text, string? SourceLanguage);

/// <summary>
/// Reads the answer of Google Translate's public web endpoint (translate.googleapis.com/translate_a/single).
/// </summary>
/// <remarks>
/// The answer is a JSON array, not an object. Its first element holds one entry per sentence, and each entry
/// starts with the translated sentence and the original one; the third element is the detected language:
/// <c>[[["Hola. ","Hello. ",...],["¿Qué tal?","How are you?",...]],null,"en",...]</c>
/// </remarks>
public static class GoogleTranslateResponse
{
    /// <exception cref="FormatException">The answer does not have the expected shape.</exception>
    public static TranslationResult Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
            {
                throw new FormatException("The translation service returned an unexpected answer.");
            }

            var text = new StringBuilder();
            var sentences = root[0];
            if (sentences.ValueKind == JsonValueKind.Array)
            {
                foreach (var sentence in sentences.EnumerateArray())
                {
                    if (sentence.ValueKind == JsonValueKind.Array
                        && sentence.GetArrayLength() > 0
                        && sentence[0].ValueKind == JsonValueKind.String)
                    {
                        text.Append(sentence[0].GetString());
                    }
                }
            }

            string? source = null;
            if (root.GetArrayLength() > 2 && root[2].ValueKind == JsonValueKind.String)
            {
                source = root[2].GetString();
            }

            return new TranslationResult(text.ToString().Trim(), source);
        }
        catch (JsonException ex)
        {
            throw new FormatException("The translation service returned an unexpected answer.", ex);
        }
    }
}
