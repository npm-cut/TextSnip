using System.Runtime.InteropServices;
using TextSnip.Core;

namespace TextSnip;

/// <summary>
/// An invisible window that receives system-wide hotkeys (RegisterHotKey).
/// </summary>
internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;

    private readonly Dictionary<int, Action> _actions = [];
    private int _nextId = 1;

    public HotkeyWindow()
    {
        CreateHandle(new CreateParams());
    }

    /// <summary>Runs the action when the combination is pressed. Returns false when another program already owns it.</summary>
    public bool Register(Hotkey hotkey, Action action)
    {
        if (!HotkeyKeys.TryGetKey(hotkey.Key, out var key))
        {
            return false;
        }

        var id = _nextId++;
        if (!RegisterHotKey(Handle, id, (uint)hotkey.Modifiers | ModNoRepeat, (uint)key))
        {
            return false;
        }

        _actions[id] = action;
        return true;
    }

    /// <summary>Releases every hotkey, for example while the user is choosing new ones.</summary>
    public void UnregisterAll()
    {
        foreach (var id in _actions.Keys)
        {
            UnregisterHotKey(Handle, id);
        }

        _actions.Clear();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && _actions.TryGetValue((int)m.WParam, out var action))
        {
            action();
        }

        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero)
        {
            UnregisterAll();
            DestroyHandle();
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}

/// <summary>Converts between WinForms keys and the key names stored in <see cref="Hotkey"/>.</summary>
internal static class HotkeyKeys
{
    /// <summary>"T" -> Keys.T, "1" -> Keys.D1, "F8" -> Keys.F8, "Space" -> Keys.Space.</summary>
    public static bool TryGetKey(string name, out Keys key)
    {
        if (name.Length == 1 && char.IsDigit(name[0]))
        {
            key = Keys.D0 + (name[0] - '0');
            return true;
        }

        // Plain numbers would parse as raw key codes (Keys "1" is the left mouse button), so they never get here.
        return Enum.TryParse(name, ignoreCase: true, out key) && Enum.IsDefined(key) && !IsModifier(key);
    }

    /// <summary>The name stored for a key: digits without the "D" (D1 -> "1"), everything else as WinForms names it.</summary>
    public static string NameOf(Keys key) =>
        key is >= Keys.D0 and <= Keys.D9 ? ((char)('0' + (key - Keys.D0))).ToString() : key.ToString();

    public static bool IsModifier(Keys key) =>
        key is Keys.ControlKey or Keys.LControlKey or Keys.RControlKey
            or Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey
            or Keys.Menu or Keys.LMenu or Keys.RMenu
            or Keys.LWin or Keys.RWin;
}
