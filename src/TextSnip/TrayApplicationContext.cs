using TextSnip.Core;
using Windows.Media.Ocr;

namespace TextSnip;

/// <summary>
/// The whole app lives in the system tray: a hotkey (or the menu) starts a capture, the selected area is
/// read with OCR and the text is copied to the clipboard. A second hotkey translates it instead.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly Settings _settings = Settings.Load();
    private readonly NotifyIcon _tray;
    private readonly HotkeyWindow _hotkeys = new();
    private readonly Icon _icon = AppIcon.Load();
    private readonly ToolStripMenuItem _copyItem = new();
    private readonly ToolStripMenuItem _translateItem = new();
    private OcrEngine? _engine;
    private string? _engineLanguageTag;
    private bool _busy;

    /// <summary>Open translation windows. They stay until closed, so several can be kept side by side.</summary>
    private readonly List<TranslationForm> _translationWindows = [];

    /// <param name="startedWithWindows">True when Windows launched the app at sign-in; it then starts silently.</param>
    public TrayApplicationContext(bool startedWithWindows)
    {
        _tray = new NotifyIcon
        {
            Icon = _icon,
            Visible = true,
            ContextMenuStrip = BuildMenu(),
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _ = CaptureAsync(translate: false);
            }
        };

        // Create the OCR engine now so the first capture does not pay for it.
        _ = GetEngine();

        var taken = RegisterHotkeys(CopyHotkey, TranslateHotkey);
        UpdateHotkeyTexts();
        if (taken.Count > 0)
        {
            Notify(
                "Hotkey not available",
                $"{string.Join(" and ", taken)} is used by another program. Choose another one in the tray menu (Change hotkeys).");
        }
        else if (!startedWithWindows)
        {
            Notify(
                "TextSnip is running",
                $"Press {CopyHotkey} to copy text from the screen, or {TranslateHotkey} to translate it.");
        }
    }

    private Hotkey CopyHotkey => Hotkey.ParseOr(_settings.CopyHotkey, Hotkey.DefaultCopy);

    private Hotkey TranslateHotkey => Hotkey.ParseOr(_settings.TranslateHotkey, Hotkey.DefaultTranslate);

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();

        _copyItem.Click += (_, _) => _ = CaptureAsync(translate: false);
        _translateItem.Click += (_, _) => _ = CaptureAsync(translate: true);
        menu.Items.Add(_copyItem);
        menu.Items.Add(_translateItem);
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(Toggle(
            "Fix spelling and punctuation",
            "Restores missing accents and fixes letters the OCR confuses, with the Windows spell checker (offline)",
            () => _settings.FixText,
            value => _settings.FixText = value));
        menu.Items.Add(Toggle(
            "Join lines into paragraphs",
            null,
            () => _settings.JoinLines,
            value => _settings.JoinLines = value));
        menu.Items.Add(BuildLanguageMenu());
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(BuildTranslateMenu());
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add("Change hotkeys...", null, (_, _) => ChangeHotkeys());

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

    private ToolStripMenuItem Toggle(string text, string? tooltip, Func<bool> get, Action<bool> set)
    {
        var item = new ToolStripMenuItem(text) { CheckOnClick = true, Checked = get(), ToolTipText = tooltip };
        item.CheckedChanged += (_, _) =>
        {
            set(item.Checked);
            _settings.Save();
        };
        return item;
    }

    /// <summary>A submenu of options where exactly one is checked.</summary>
    private static ToolStripMenuItem Choice<T>(string text, IEnumerable<(string Text, T Value)> options, T current, Action<T> choose)
    {
        var parent = new ToolStripMenuItem(text);
        var items = new List<ToolStripMenuItem>();
        foreach (var (optionText, value) in options)
        {
            var item = new ToolStripMenuItem(optionText) { Checked = EqualityComparer<T>.Default.Equals(value, current) };
            item.Click += (_, _) =>
            {
                choose(value);
                foreach (var other in items)
                {
                    other.Checked = other == item;
                }
            };
            items.Add(item);
            parent.DropDownItems.Add(item);
        }

        return parent;
    }

    private ToolStripMenuItem BuildLanguageMenu()
    {
        var options = new List<(string, string?)> { ("Automatic (my Windows languages)", null) };
        options.AddRange(OcrService.AvailableLanguages.Select(l => (l.DisplayName, (string?)l.LanguageTag)));

        var current = OcrService.AvailableLanguages
            .FirstOrDefault(l => string.Equals(l.LanguageTag, _settings.OcrLanguageTag, StringComparison.OrdinalIgnoreCase))
            ?.LanguageTag;
        var parent = Choice("Recognition language", options, current, tag =>
        {
            _settings.OcrLanguageTag = tag;
            _settings.Save();
        });

        parent.DropDownItems.Add(new ToolStripSeparator());
        parent.DropDownItems.Add("Add more languages...", null, (_, _) => OpenLanguageSettings());
        return parent;
    }

    private ToolStripMenuItem BuildTranslateMenu() =>
        Choice(
            "Translate to",
            TranslationService.Languages.Select(l => (l.Name, l.Code)),
            _settings.TranslateTo ?? TranslationService.DefaultTarget,
            code =>
            {
                _settings.TranslateTo = code;
                _settings.Save();
            });

    /// <summary>Registers both hotkeys. Returns the ones that another program already owns.</summary>
    private List<Hotkey> RegisterHotkeys(Hotkey copy, Hotkey translate)
    {
        var taken = new List<Hotkey>();
        if (!_hotkeys.Register(copy, () => _ = CaptureAsync(translate: false)))
        {
            taken.Add(copy);
        }

        if (!_hotkeys.Register(translate, () => _ = CaptureAsync(translate: true)))
        {
            taken.Add(translate);
        }

        return taken;
    }

    private void UpdateHotkeyTexts()
    {
        _copyItem.Text = $"Copy text from screen ({CopyHotkey})";
        _translateItem.Text = $"Translate text from screen ({TranslateHotkey})";
        _tray.Text = $"TextSnip ({CopyHotkey})";
    }

    private void ChangeHotkeys()
    {
        // The current hotkeys are released while the dialog is open, so pressing them records them instead of capturing.
        _hotkeys.UnregisterAll();
        try
        {
            using var dialog = new HotkeySettingsForm(CopyHotkey, TranslateHotkey);
            if (dialog.ShowDialog() == DialogResult.OK)
            {
                var taken = RegisterHotkeys(dialog.Copy, dialog.Translate);
                if (taken.Count == 0)
                {
                    _settings.CopyHotkey = dialog.Copy.ToString();
                    _settings.TranslateHotkey = dialog.Translate.ToString();
                    _settings.Save();
                    UpdateHotkeyTexts();
                    Notify("Hotkeys changed", $"Copy: {dialog.Copy}. Translate: {dialog.Translate}.");
                    return;
                }

                _hotkeys.UnregisterAll();
                Notify(
                    "Hotkey not available",
                    $"{string.Join(" and ", taken)} is used by another program. The previous hotkeys are kept.");
            }
        }
        catch (Exception ex)
        {
            Notify("Could not change the hotkeys", ex.Message);
        }

        RegisterHotkeys(CopyHotkey, TranslateHotkey);
    }

    /// <summary>
    /// Translation sends the text to Google, while everything else stays on this PC, so ask once before the first one.
    /// </summary>
    private bool ConfirmTranslation()
    {
        if (_settings.TranslationAllowed)
        {
            return true;
        }

        var answer = MessageBox.Show(
            "To translate, TextSnip sends the recognized text to Google Translate over the internet.\n\n" +
            $"Text recognition still happens on your PC, and plain copying ({CopyHotkey}) never sends anything.\n\n" +
            "Allow translation with Google Translate?",
            "TextSnip translation",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Information,
            MessageBoxDefaultButton.Button1,
            MessageBoxOptions.DefaultDesktopOnly);

        if (answer != DialogResult.Yes)
        {
            return false;
        }

        _settings.TranslationAllowed = true;
        _settings.Save();
        return true;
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

    private async Task CaptureAsync(bool translate)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        try
        {
            if (translate && !ConfirmTranslation())
            {
                return;
            }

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

            var lines = await OcrService.RecognizeAsync(crop, engine);

            // Titles, paragraphs and lists keep their structure. Wrapped lines are always joined for translation:
            // a sentence cut in two by the layout translates badly.
            var blocks = TextLayout.Blocks(lines, translate || _settings.JoinLines);
            if (_settings.FixText)
            {
                var language = engine.RecognizerLanguage.LanguageTag;
                blocks = blocks.Select(b => SpellingService.Fix(b, language)).ToList();
            }

            var text = TextLayout.Join(blocks);
            if (text.Length == 0)
            {
                Notify("No text found", "Try selecting a larger area or a different recognition language.");
                return;
            }

            if (translate)
            {
                var onScreen = new Rectangle(screenBounds.X + area.X, screenBounds.Y + area.Y, area.Width, area.Height);
                await TranslateAndShowAsync(text, onScreen);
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

    private async Task TranslateAndShowAsync(string text, Rectangle onScreen)
    {
        var target = _settings.TranslateTo ?? TranslationService.DefaultTarget;
        TranslationResult result;
        try
        {
            result = await TranslationService.TranslateAsync(text, target);
        }
        catch (TranslationException ex)
        {
            Notify("Could not translate", ex.Message);
            return;
        }

        if (result.Text.Length == 0)
        {
            Notify("Nothing to translate", "Google Translate returned an empty result.");
            return;
        }

        // The translation is copied right away, like a plain capture.
        try
        {
            Clipboard.SetDataObject(result.Text, copy: true, retryTimes: 5, retryDelay: 100);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // The window still shows the translation and has a copy button.
        }

        var header = $"{TranslationService.NameOf(result.SourceLanguage)} → {TranslationService.NameOf(target)} · Google Translate · copied";
        var window = new TranslationForm(text, result.Text, header, onScreen);
        window.FormClosed += (_, _) =>
        {
            _translationWindows.Remove(window);
            window.Dispose();
        };
        _translationWindows.Add(window);
        window.Show();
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
            foreach (var window in _translationWindows.ToList())
            {
                window.Close();
            }

            _hotkeys.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
            _icon.Dispose();
        }

        base.Dispose(disposing);
    }
}
