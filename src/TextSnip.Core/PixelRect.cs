namespace TextSnip.Core;

/// <summary>
/// A rectangle in whole pixels, independent of any UI framework.
/// </summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    /// <summary>Builds the rectangle spanned by two corners, in any drag direction.</summary>
    public static PixelRect FromPoints(int x1, int y1, int x2, int y2) =>
        new(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1));

    /// <summary>Scales the rectangle, for example from window coordinates to image coordinates.</summary>
    public PixelRect Scale(double factorX, double factorY) =>
        new(
            (int)Math.Round(X * factorX),
            (int)Math.Round(Y * factorY),
            (int)Math.Round(Width * factorX),
            (int)Math.Round(Height * factorY));

    /// <summary>Keeps the rectangle inside an area that starts at (0, 0).</summary>
    public PixelRect ClampTo(int areaWidth, int areaHeight)
    {
        var left = Math.Clamp(X, 0, areaWidth);
        var top = Math.Clamp(Y, 0, areaHeight);
        var right = Math.Clamp(Right, 0, areaWidth);
        var bottom = Math.Clamp(Bottom, 0, areaHeight);
        return new PixelRect(left, top, right - left, bottom - top);
    }

    /// <summary>True when the selection is too small to contain readable text (an accidental click).</summary>
    public bool IsTooSmall(int minimumSize) => Width < minimumSize || Height < minimumSize;
}
