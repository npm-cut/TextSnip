using TextSnip.Core;
using Windows.Media.Ocr;

namespace TextSnip;

/// <summary>
/// The whole app lives in the system tray: a hotkey (or the menu) starts a capture, the selected area is
/// read with OCR and the text is copied to the clipboard.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private const Keys HotkeyKey = Keys.T;
    private const uint HotkeyModifiers = HotkeyWindow.ModControl | HotkeyWindow.ModAlt;
    private const string HotkeyText = "Ctrl+Alt+T";

    private readonly Settings _settings = Settings.Load();
    private readonly NotifyIcon _tray;
    private readonly HotkeyWindow _hotkey = new();
    private readonly Icon _icon = AppIcon.Load();
    private OcrEngine? _engine;
    private string? _engineLanguageTag;
    private bool _busy;

    /// <param name="startedWithWindows">True when Windows launched the app at sign-in; it then starts silently.</param>
    public TrayApplicationContext(bool startedWithWindows)
    {
        _tray = new NotifyIcon
        {
            Icon = _icon,
            Text = $"TextSnip ({HotkeyText})",
            Visible = true,
            ContextMenuStrip = BuildMenu(),
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _ = CaptureAsync();
            }
        };

        // Create the OCR engine now so the first capture does not pay for it.
        _ = GetEngine();

        _hotkey.Pressed += () => _ = CaptureAsync();
        if (_hotkey.Register(HotkeyKey, HotkeyModifiers))
        {
            if (!startedWithWindows)
            {
                Notify("TextSnip is running", $"Press {HotkeyText} to copy text from the screen.");
            }
        }
        else
        {
            Notify(
                "Hotkey not available",
                $"{HotkeyText} is used by another program. You can still click the tray icon to capture.");
        }
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();

        menu.Items.Add($"Copy text from screen ({HotkeyText})", null, (_, _) => _ = CaptureAsync());
        menu.Items.Add(new ToolStripSeparator());

        var join = new ToolStripMenuItem("Join lines into paragraphs")
        {
            CheckOnClick = true,
            Checked = _settings.JoinLines,
        };
        join.CheckedChanged += (_, _) =>
        {
            _settings.JoinLines = join.Checked;
            _settings.Save();
        };
        menu.Items.Add(join);

        menu.Items.Add(BuildLanguageMenu());

        var startup = new ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true,
            Checked = StartupManager.IsEnabled(),
            Enabled = StartupManager.CanEnable,
            ToolTipText = StartupManager.CanEnable
                ? "Start TextSnip when you sign in to Windows"
                : "Available when running TextSnip.exe (not through dotnet run)",
        };
        startup.Click += (_, _) =>
        {
            try
            {
                StartupManager.SetEnabled(startup.Checked);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException)
            {
                startup.Checked = !startup.Checked;
                Notify("Could not change the startup setting", ex.Message);
            }
        };
        menu.Items.Add(startup);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        return menu;
    }

    private ToolStripMenuItem BuildLanguageMenu()
    {
        var parent = new ToolStripMenuItem("Recognition language");
        var items = new List<ToolStripMenuItem>();

        void Add(string text, string? tag)
        {
            var item = new ToolStripMenuItem(text)
            {
                Checked = string.Equals(_settings.OcrLanguageTag, tag, StringComparison.OrdinalIgnoreCase),
            };
            item.Click += (_, _) =>
            {
                _settings.OcrLanguageTag = tag;
                _settings.Save();
                foreach (var other in items)
                {
                    other.Checked = other == item;
                }
            };
            items.Add(item);
            parent.DropDownItems.Add(item);
        }

        Add("Automatic (my Windows languages)", null);
        foreach (var language in OcrService.AvailableLanguages)
        {
            Add(language.DisplayName, language.LanguageTag);
        }

        parent.DropDownItems.Add(new ToolStripSeparator());
        parent.DropDownItems.Add("Add more languages...", null, (_, _) => OpenLanguageSettings());

        return parent;
    }

    /// <summary>The OCR engine for the selected language. It is kept between captures and rebuilt only when the language changes.</summary>
    private OcrEngine? GetEngine()
    {
        if (_engine is null || !string.Equals(_engineLanguageTag, _settings.OcrLanguageTag, StringComparison.OrdinalIgnoreCase))
        {
            _engine = OcrService.CreateEngine(_settings.OcrLanguageTag);
            _engineLanguageTag = _settings.OcrLanguageTag;
        }

        return _engine;
    }

    private async Task CaptureAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        try
        {
            var engine = GetEngine();
            if (engine is null)
            {
                Notify(
                    "No OCR language installed",
                    "Add a language in Windows Settings > Time & language > Language & region, then try again.");
                return;
            }

            using var screenshot = CaptureScreen(out var screenBounds);
            using var overlay = new SelectionForm(screenshot, screenBounds);
            if (overlay.ShowDialog() != DialogResult.OK || overlay.Selection is not { } area)
            {
                return;
            }

            using var crop = screenshot.Clone(
                new Rectangle(area.X, area.Y, area.Width, area.Height),
                screenshot.PixelFormat);

            var raw = await OcrService.RecognizeAsync(crop, engine);
            var text = TextCleaner.Clean(raw, _settings.JoinLines);

            if (text.Length == 0)
            {
                Notify("No text found", "Try selecting a larger area or a different recognition language.");
                return;
            }

            // Retry for a moment: another program may be holding the clipboard.
            Clipboard.SetDataObject(text, copy: true, retryTimes: 5, retryDelay: 100);
            Notify($"Copied ({engine.RecognizerLanguage.DisplayName})", Preview(text));
        }
        catch (Exception ex)
        {
            Notify("TextSnip could not read the selection", ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    private static Bitmap CaptureScreen(out Rectangle bounds)
    {
        // The virtual screen spans every monitor, so a selection can cross screens.
        bounds = SystemInformation.VirtualScreen;
        var bitmap = new Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
        return bitmap;
    }

    private static void OpenLanguageSettings()
    {
        try
        {
            System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo("ms-settings:regionlanguage") { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Settings could not be opened; the user can open Language & region by hand.
        }
    }

    private static string Preview(string text)
    {
        var singleLine = text.Replace("\r", " ").Replace("\n", " ");
        return singleLine.Length <= 80 ? singleLine : singleLine[..80] + "…";
    }

    private void Notify(string title, string message) =>
        _tray.ShowBalloonTip(3000, title, message, ToolTipIcon.Info);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hotkey.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
            _icon.Dispose();
        }

        base.Dispose(disposing);
    }
}
