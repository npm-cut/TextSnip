using TextSnip.Core;

namespace TextSnip.Core.Tests;

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+T", HotkeyModifiers.Control | HotkeyModifiers.Alt, "T")]
    [InlineData("ctrl + shift + f8", HotkeyModifiers.Control | HotkeyModifiers.Shift, "F8")]
    [InlineData("Win+Alt+Space", HotkeyModifiers.Win | HotkeyModifiers.Alt, "Space")]
    [InlineData("Alt+1", HotkeyModifiers.Alt, "1")]
    public void TryParse_reads_combinations(string text, HotkeyModifiers modifiers, string key)
    {
        Assert.True(Hotkey.TryParse(text, out var hotkey));
        Assert.Equal(new Hotkey(modifiers, key), hotkey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("T")] // no modifier
    [InlineData("Shift+T")] // Shift alone would take over typing
    [InlineData("Ctrl+Alt")] // no key
    [InlineData("Ctrl+A+B")] // two keys
    [InlineData("Ctrl++T")]
    public void TryParse_rejects_invalid_text(string? text)
    {
        Assert.False(Hotkey.TryParse(text, out _));
    }

    [Fact]
    public void ToString_writes_modifiers_in_a_fixed_order()
    {
        var hotkey = new Hotkey(HotkeyModifiers.Shift | HotkeyModifiers.Alt | HotkeyModifiers.Control, "F8");

        Assert.Equal("Ctrl+Alt+Shift+F8", hotkey.ToString());
        Assert.True(Hotkey.TryParse(hotkey.ToString(), out var again));
        Assert.Equal(hotkey, again);
    }

    [Fact]
    public void ParseOr_falls_back_on_invalid_text()
    {
        Assert.Equal(Hotkey.DefaultCopy, Hotkey.ParseOr("nonsense", Hotkey.DefaultCopy));
        Assert.Equal("Ctrl+Alt+Y", Hotkey.DefaultTranslate.ToString());
    }
}
