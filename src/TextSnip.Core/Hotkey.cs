namespace TextSnip.Core;

/// <summary>Modifier keys of a hotkey. The values are the MOD_ flags of the Windows RegisterHotKey function.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 0x1,
    Control = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

/// <summary>A key combination such as Ctrl+Alt+T. <see cref="Key"/> is the key's name, for example "T" or "F8".</summary>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, string Key)
{
    public static readonly Hotkey DefaultCopy = new(HotkeyModifiers.Control | HotkeyModifiers.Alt, "T");
    public static readonly Hotkey DefaultTranslate = new(HotkeyModifiers.Control | HotkeyModifiers.Alt, "Y");

    /// <summary>
    /// A hotkey needs Ctrl, Alt or Win: with no modifier or only Shift, it would take over normal typing.
    /// </summary>
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(Key)
        && (Modifiers & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Win)) != 0;

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Win))
        {
            parts.Add("Win");
        }

        parts.Add(Key);
        return string.Join("+", parts);
    }

    /// <summary>Reads text such as "Ctrl+Alt+T" or "ctrl + shift + f8". Returns false when it is not a valid hotkey.</summary>
    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var modifiers = HotkeyModifiers.None;
        string? key = null;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control":
                    modifiers |= HotkeyModifiers.Control;
                    break;
                case "alt":
                    modifiers |= HotkeyModifiers.Alt;
                    break;
                case "shift":
                    modifiers |= HotkeyModifiers.Shift;
                    break;
                case "win" or "windows":
                    modifiers |= HotkeyModifiers.Win;
                    break;
                case "":
                    return false;
                default:
                    if (key is not null)
                    {
                        return false; // two non-modifier keys
                    }

                    key = part.Length == 1 ? part.ToUpperInvariant() : char.ToUpperInvariant(part[0]) + part[1..];
                    break;
            }
        }

        hotkey = new Hotkey(modifiers, key ?? string.Empty);
        return hotkey.IsValid;
    }

    /// <summary>The parsed hotkey, or <paramref name="fallback"/> when the text is missing or invalid.</summary>
    public static Hotkey ParseOr(string? text, Hotkey fallback) => TryParse(text, out var hotkey) ? hotkey : fallback;
}
