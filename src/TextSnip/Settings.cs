using System.Text.Json;

namespace TextSnip;

/// <summary>
/// User preferences, stored as JSON in %APPDATA%\TextSnip\settings.json.
/// </summary>
internal sealed class Settings
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>BCP-47 tag of the OCR language (for example "es-ES"). Null means "use my Windows languages".</summary>
    public string? OcrLanguageTag { get; set; }

    /// <summary>Join the lines of each paragraph instead of keeping the original line breaks.</summary>
    public bool JoinLines { get; set; }

    /// <summary>Google language code to translate into (for example "es"). Null means the default for this PC.</summary>
    public string? TranslateTo { get; set; }

    /// <summary>The user agreed that text to translate is sent to Google. Asked once, before the first translation.</summary>
    public bool TranslationAllowed { get; set; }

    /// <summary>Fix punctuation spacing, missing accents and OCR slips with the Windows spell checker.</summary>
    public bool FixText { get; set; } = true;

    /// <summary>Hotkey to copy text, such as "Ctrl+Alt+T". Null or invalid means the default.</summary>
    public string? CopyHotkey { get; set; }

    /// <summary>Hotkey to translate text, such as "Ctrl+Alt+Y". Null or invalid means the default.</summary>
    public string? TranslateHotkey { get; set; }

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TextSnip",
        "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // A broken settings file must never stop the app: fall back to the defaults.
        }

        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not being able to save a preference is not worth interrupting the user.
        }
    }
}
