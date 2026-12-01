using System.Runtime.InteropServices;

namespace TextSnip;

/// <summary>
/// An invisible window that receives a system-wide hotkey (RegisterHotKey).
/// </summary>
internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 1;

    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    private const uint ModNoRepeat = 0x4000;

    public HotkeyWindow()
    {
        CreateHandle(new CreateParams());
    }

    public event Action? Pressed;

    /// <summary>Returns false when another program already owns the combination.</summary>
    public bool Register(Keys key, uint modifiers) =>
        RegisterHotKey(Handle, HotkeyId, modifiers | ModNoRepeat, (uint)key);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && (int)m.WParam == HotkeyId)
        {
            Pressed?.Invoke();
        }

        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero)
        {
            UnregisterHotKey(Handle, HotkeyId);
            DestroyHandle();
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
