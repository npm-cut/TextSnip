using System.Runtime.InteropServices;

namespace TextSnip;

/// <summary>
/// An invisible window that receives system-wide hotkeys (RegisterHotKey).
/// </summary>
internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    private const int WmHotkey = 0x0312;

    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    private const uint ModNoRepeat = 0x4000;

    private readonly Dictionary<int, Action> _actions = [];

    public HotkeyWindow()
    {
        CreateHandle(new CreateParams());
    }

    /// <summary>Runs the action when the combination is pressed. Returns false when another program already owns it.</summary>
    public bool Register(Keys key, uint modifiers, Action action)
    {
        var id = _actions.Count + 1;
        if (!RegisterHotKey(Handle, id, modifiers | ModNoRepeat, (uint)key))
        {
            return false;
        }

        _actions[id] = action;
        return true;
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
            foreach (var id in _actions.Keys)
            {
                UnregisterHotKey(Handle, id);
            }

            _actions.Clear();
            DestroyHandle();
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
