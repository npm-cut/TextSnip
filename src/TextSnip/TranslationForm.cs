namespace TextSnip;

/// <summary>
/// A small borderless window shown right under the selected area, with the translation and buttons to copy
/// it or the original text. Drag it by its top bar, resize it from any edge, and close it with Esc or the ✕.
/// </summary>
internal sealed class TranslationForm : Form
{
    private static readonly Color Background = Color.FromArgb(32, 32, 36);
    private static readonly Color Foreground = Color.FromArgb(240, 240, 240);
    private static readonly Color Muted = Color.FromArgb(160, 160, 170);
    private static readonly Color Accent = Color.DeepSkyBlue;

    private readonly string _original;
    private readonly string _translation;
    private readonly Rectangle _anchor;
    private readonly Label _status;

    /// <param name="anchor">The selected area, in screen pixels; the window opens below it (or above, if there is no room).</param>
    public TranslationForm(string original, string translation, string header, Rectangle anchor)
    {
        _original = original;
        _translation = translation;
        _anchor = anchor;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Background;
        ForeColor = Foreground;
        Font = new Font("Segoe UI", 10f);
        MinimumSize = new Size(LogicalToDeviceUnits(260), LogicalToDeviceUnits(110));

        // The edges belong to the form itself, not to a child control, so they can be grabbed to resize.
        Padding = new Padding(LogicalToDeviceUnits(ResizeBorder));

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(10, 6, 10, 8),
            BackColor = Background,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Header: languages on the left, close button on the right.
        var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true, Margin = Padding.Empty };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var title = new Label
        {
            Text = header,
            ForeColor = Muted,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Font = new Font("Segoe UI", 9f),
        };
        top.Controls.Add(title, 0, 0);

        // The top bar works like a title bar: drag it to move the window.
        top.Cursor = title.Cursor = Cursors.SizeAll;
        top.MouseDown += StartMove;
        title.MouseDown += StartMove;
        var close = FlatButton("✕");
        close.Click += (_, _) => Close();
        top.Controls.Add(close, 1, 0);
        layout.Controls.Add(top, 0, 0);

        var text = new TextBox
        {
            Text = translation.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            Multiline = true,
            ReadOnly = true,
            WordWrap = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = Background,
            ForeColor = Foreground,
            Font = new Font("Segoe UI", 11f),
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 6, 0, 6),
        };
        layout.Controls.Add(text, 0, 1);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty, WrapContents = false };
        var copy = FlatButton("Copy translation");
        copy.Click += (_, _) => CopyToClipboard(_translation, "Translation copied");
        var copyOriginal = FlatButton("Copy original");
        copyOriginal.Click += (_, _) => CopyToClipboard(_original, "Original copied");
        _status = new Label { AutoSize = true, ForeColor = Muted, Anchor = AnchorStyles.Left, Margin = new Padding(8, 8, 0, 0) };
        buttons.Controls.AddRange([copy, copyOriginal, _status]);
        layout.Controls.Add(buttons, 0, 2);

        Controls.Add(layout);

        // Size: as wide as the selection (within limits), tall enough for the text.
        var width = Math.Clamp(anchor.Width, LogicalToDeviceUnits(360), LogicalToDeviceUnits(720));
        var textHeight = TextRenderer.MeasureText(
            text.Text,
            text.Font,
            new Size(width - LogicalToDeviceUnits(40), int.MaxValue),
            TextFormatFlags.WordBreak).Height;
        var height = Math.Clamp(textHeight + LogicalToDeviceUnits(100), LogicalToDeviceUnits(120), LogicalToDeviceUnits(480));
        Size = new Size(width, height);
        Location = PlaceNear(anchor, Size);

        Shown += (_, _) =>
        {
            Activate();
            copy.Focus();
        };
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            Close();
        }

        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Accent);
        e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Invalidate(); // repaint the border at the new size
    }

    /// <summary>Tells Windows which edge or corner is under the mouse, so a borderless window can still be resized.</summary>
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != WmNcHitTest || (int)m.Result != HtClient)
        {
            return;
        }

        var point = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
        var border = LogicalToDeviceUnits(ResizeBorder);
        var left = point.X < border;
        var right = point.X >= ClientSize.Width - border;
        var top = point.Y < border;
        var bottom = point.Y >= ClientSize.Height - border;

        m.Result = (top, bottom, left, right) switch
        {
            (true, _, true, _) => HtTopLeft,
            (true, _, _, true) => HtTopRight,
            (_, true, true, _) => HtBottomLeft,
            (_, true, _, true) => HtBottomRight,
            (true, _, _, _) => HtTop,
            (_, true, _, _) => HtBottom,
            (_, _, true, _) => HtLeft,
            (_, _, _, true) => HtRight,
            _ => m.Result,
        };
    }

    /// <summary>Hands the drag to Windows as if the mouse were on a real title bar.</summary>
    private void StartMove(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        ReleaseCapture();
        SendMessage(Handle, WmNcLButtonDown, (IntPtr)HtCaption, IntPtr.Zero);
    }

    private const int ResizeBorder = 5;
    private const int WmNcHitTest = 0x0084;
    private const int WmNcLButtonDown = 0x00A1;
    private const int HtClient = 1;
    private const int HtCaption = 2;
    private static readonly IntPtr HtLeft = 10, HtRight = 11, HtTop = 12, HtTopLeft = 13, HtTopRight = 14,
        HtBottom = 15, HtBottomLeft = 16, HtBottomRight = 17;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private void CopyToClipboard(string value, string message)
    {
        try
        {
            Clipboard.SetDataObject(value, copy: true, retryTimes: 5, retryDelay: 100);
            _status.Text = message;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            _status.Text = "Clipboard busy, try again";
        }
    }

    /// <summary>Below the selection if it fits on that screen, otherwise above it, always inside the screen.</summary>
    private static Point PlaceNear(Rectangle anchor, Size size)
    {
        const int gap = 6;
        var area = Screen.FromRectangle(anchor).WorkingArea;

        var y = anchor.Bottom + gap;
        if (y + size.Height > area.Bottom)
        {
            y = anchor.Top - gap - size.Height;
        }

        var x = Math.Clamp(anchor.Left, area.Left, Math.Max(area.Left, area.Right - size.Width));
        y = Math.Clamp(y, area.Top, Math.Max(area.Top, area.Bottom - size.Height));
        return new Point(x, y);
    }

    private static Button FlatButton(string text)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            ForeColor = Foreground,
            BackColor = Color.FromArgb(50, 50, 56),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 6, 0),
        };
        button.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 90);
        return button;
    }
}
