using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using TextSnip.Core;

namespace TextSnip;

/// <summary>
/// A full-screen overlay that shows a frozen screenshot, dimmed, and lets the user drag a rectangle over it.
/// </summary>
/// <remarks>
/// Dragging has to feel instant, so the form never repaints the whole screen: the dimmed picture is prepared
/// once, and every mouse move redraws only the area that changed (the old and the new selection).
/// </remarks>
internal sealed class SelectionForm : Form
{
    private const int MinimumSelectionSize = 8;
    private const int BorderWidth = 2;
    private static readonly IntPtr HwndTopmost = new(-1);
    private const uint SwpShowWindow = 0x0040;

    private readonly Bitmap _screenshot;
    private readonly Bitmap _dimmed;
    private readonly Rectangle _screenBounds;
    private readonly Pen _borderPen = new(Color.DeepSkyBlue, BorderWidth);
    private Point _start;
    private Rectangle _selection = Rectangle.Empty;
    private bool _dragging;

    public SelectionForm(Bitmap screenshot, Rectangle screenBounds)
    {
        _screenshot = screenshot;
        _screenBounds = screenBounds;
        _dimmed = CreateDimmedCopy(screenshot);

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        Cursor = Cursors.Cross;
        KeyPreview = true;
        Bounds = screenBounds;

        // Paint everything ourselves, in one buffered pass, with no background erase (that is what flickers).
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer,
            true);
    }

    /// <summary>The selected area in screenshot pixels, or null when the user cancelled.</summary>
    public PixelRect? Selection { get; private set; }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);

        // With several monitors at different scaling, the form can end up with the wrong size.
        // Forcing the exact pixel bounds keeps the overlay aligned with the screenshot.
        SetWindowPos(Handle, HwndTopmost, _screenBounds.X, _screenBounds.Y, _screenBounds.Width, _screenBounds.Height, SwpShowWindow);
        Activate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            Cancel();
        }

        base.OnKeyDown(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            Cancel();
            return;
        }

        _start = e.Location;
        _selection = Rectangle.Empty;
        _dragging = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        var previous = _selection;
        var area = PixelRect.FromPoints(_start.X, _start.Y, e.X, e.Y);
        _selection = new Rectangle(area.X, area.Y, area.Width, area.Height);

        // Redraw only what changed: the union of the old and the new rectangle, plus the border.
        var dirty = Union(previous, _selection);
        dirty.Inflate(BorderWidth + 1, BorderWidth + 1);
        Invalidate(dirty);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!_dragging || e.Button != MouseButtons.Left)
        {
            return;
        }

        _dragging = false;
        var area = PixelRect.FromPoints(_start.X, _start.Y, e.X, e.Y);

        // Window coordinates -> screenshot coordinates (they differ when the window was scaled).
        var scaleX = _screenshot.Width / (double)Math.Max(1, ClientSize.Width);
        var scaleY = _screenshot.Height / (double)Math.Max(1, ClientSize.Height);
        var inImage = area.Scale(scaleX, scaleY).ClampTo(_screenshot.Width, _screenshot.Height);

        if (inImage.IsTooSmall(MinimumSelectionSize))
        {
            Cancel();
            return;
        }

        Selection = inImage;
        DialogResult = DialogResult.OK;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Intentionally empty: OnPaint covers the whole area, and erasing first would make it flicker.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;

        // Straight copies, no blending or smoothing: the fastest way to put pixels on screen.
        graphics.CompositingMode = CompositingMode.SourceCopy;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;

        DrawPart(graphics, _dimmed, e.ClipRectangle);

        if (_selection.Width > 0 && _selection.Height > 0)
        {
            var visible = Rectangle.Intersect(_selection, e.ClipRectangle);
            if (!visible.IsEmpty)
            {
                DrawPart(graphics, _screenshot, visible); // the selected area shows at full brightness
            }

            graphics.CompositingMode = CompositingMode.SourceOver;
            graphics.DrawRectangle(_borderPen, _selection);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _dimmed.Dispose();
            _borderPen.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>Draws the part of an image that corresponds to an area of the window.</summary>
    private void DrawPart(Graphics graphics, Bitmap image, Rectangle area)
    {
        var scaleX = image.Width / (double)Math.Max(1, ClientSize.Width);
        var scaleY = image.Height / (double)Math.Max(1, ClientSize.Height);
        graphics.DrawImage(
            image,
            area,
            (int)(area.X * scaleX),
            (int)(area.Y * scaleY),
            (int)Math.Ceiling(area.Width * scaleX),
            (int)Math.Ceiling(area.Height * scaleY),
            GraphicsUnit.Pixel);
    }

    /// <summary>A darkened copy of the screenshot, made once so that painting never has to blend.</summary>
    private static Bitmap CreateDimmedCopy(Bitmap source)
    {
        var dimmed = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
        using var graphics = Graphics.FromImage(dimmed);
        graphics.DrawImage(source, 0, 0, source.Width, source.Height);
        using var shade = new SolidBrush(Color.FromArgb(120, 0, 0, 0));
        graphics.FillRectangle(shade, 0, 0, dimmed.Width, dimmed.Height);
        return dimmed;
    }

    private static Rectangle Union(Rectangle a, Rectangle b)
    {
        if (a.Width == 0 || a.Height == 0)
        {
            return b;
        }

        return b.Width == 0 || b.Height == 0 ? a : Rectangle.Union(a, b);
    }

    private void Cancel()
    {
        Selection = null;
        DialogResult = DialogResult.Cancel;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
}
