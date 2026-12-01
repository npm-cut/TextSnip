namespace TextSnip;

/// <summary>
/// Loads the tray icon from the .ico file embedded in the executable.
/// </summary>
internal static class AppIcon
{
    public static Icon Load()
    {
        using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream("TextSnip.ico")
            ?? throw new InvalidOperationException("The embedded icon TextSnip.ico was not found.");

        // The .ico holds several sizes; ask for the one that fits the tray at the current DPI.
        return new Icon(stream, SystemInformation.SmallIconSize);
    }
}
