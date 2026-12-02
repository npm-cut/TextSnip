using TextSnip.Core;

namespace TextSnip;

/// <summary>
/// A small dialog to choose the hotkeys: click a box and press the combination you want.
/// </summary>
internal sealed class HotkeySettingsForm : Form
{
    private readonly HotkeyBox _copy;
    private readonly HotkeyBox _translate;
    private readonly Label _error;

    public HotkeySettingsForm(Hotkey copy, Hotkey translate)
    {
        Text = "TextSnip hotkeys";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.5f);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Icon = AppIcon.Load();

        _copy = new HotkeyBox(copy);
        _translate = new HotkeyBox(translate);
        _error = new Label { AutoSize = true, ForeColor = Color.Firebrick, MaximumSize = new Size(360, 0) };

        var layout = new TableLayoutPanel
        {
            ColumnCount = 2,
            AutoSize = true,
            Padding = new Padding(12),
            Dock = DockStyle.Fill,
        };
        layout.Controls.Add(new Label
        {
            Text = "Click a box and press the combination you want. It needs Ctrl, Alt or Win.",
            AutoSize = true,
            MaximumSize = new Size(360, 0),
            Margin = new Padding(3, 3, 3, 12),
        }, 0, 0);
        layout.SetColumnSpan(layout.GetControlFromPosition(0, 0)!, 2);

        layout.Controls.Add(new Label { Text = "Copy text:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        layout.Controls.Add(_copy, 1, 1);
        layout.Controls.Add(new Label { Text = "Translate text:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        layout.Controls.Add(_translate, 1, 2);
        layout.Controls.Add(_error, 0, 3);
        layout.SetColumnSpan(_error, 2);

        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        var ok = new Button { Text = "Save", AutoSize = true };
        ok.Click += (_, _) => Save();
        var defaults = new Button { Text = "Defaults", AutoSize = true };
        defaults.Click += (_, _) =>
        {
            _copy.Hotkey = Hotkey.DefaultCopy;
            _translate.Hotkey = Hotkey.DefaultTranslate;
            _error.Text = string.Empty;
        };
        buttons.Controls.AddRange([cancel, ok, defaults]);
        layout.Controls.Add(buttons, 0, 4);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        AcceptButton = null; // Enter is a key the boxes may want to capture
        CancelButton = cancel;
    }

    public Hotkey Copy => _copy.Hotkey;

    public Hotkey Translate => _translate.Hotkey;

    private void Save()
    {
        if (!_copy.Hotkey.IsValid || !_translate.Hotkey.IsValid)
        {
            _error.Text = "Each hotkey needs Ctrl, Alt or Win plus another key.";
            return;
        }

        if (_copy.Hotkey == _translate.Hotkey)
        {
            _error.Text = "The two hotkeys must be different.";
            return;
        }

        DialogResult = DialogResult.OK;
    }

    /// <summary>A read-only box that shows the combination pressed while it has the focus.</summary>
    private sealed class HotkeyBox : TextBox
    {
        private Hotkey _hotkey;

        public HotkeyBox(Hotkey hotkey)
        {
            ReadOnly = true;
            BackColor = SystemColors.Window;
            Width = 200;
            TextAlign = HorizontalAlignment.Center;
            ShortcutsEnabled = false;
            Hotkey = hotkey;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Hotkey Hotkey
        {
            get => _hotkey;
            set
            {
                _hotkey = value;
                Text = value.ToString();
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Text = "Press a combination...";
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Text = _hotkey.ToString();
        }

        /// <summary>Takes every key while focused, including Alt and Tab combinations the form would otherwise handle.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            if (key == Keys.Tab && (keyData & Keys.Modifiers) == Keys.None)
            {
                return base.ProcessCmdKey(ref msg, keyData); // plain Tab still moves to the next box
            }

            if (HotkeyKeys.IsModifier(key) || key == Keys.None)
            {
                return true;
            }

            var modifiers = HotkeyModifiers.None;
            if (keyData.HasFlag(Keys.Control))
            {
                modifiers |= HotkeyModifiers.Control;
            }

            if (keyData.HasFlag(Keys.Alt))
            {
                modifiers |= HotkeyModifiers.Alt;
            }

            if (keyData.HasFlag(Keys.Shift))
            {
                modifiers |= HotkeyModifiers.Shift;
            }

            var pressed = new Hotkey(modifiers, HotkeyKeys.NameOf(key));
            if (pressed.IsValid)
            {
                Hotkey = pressed;
                Parent?.SelectNextControl(this, forward: true, tabStopOnly: true, nested: true, wrap: true);
            }
            else
            {
                Text = $"{pressed} needs Ctrl or Alt";
            }

            return true;
        }
    }
}
