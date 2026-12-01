using Microsoft.Win32;
using TextSnip.Core;

namespace TextSnip;

/// <summary>
/// Turns "start with Windows" on and off through the current user's Run registry key.
/// It needs no administrator rights and does not affect other users.
/// </summary>
internal static class StartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "TextSnip";

    /// <summary>
    /// The executable to start at sign-in. It is null when the app is running through "dotnet run" or
    /// "dotnet TextSnip.dll", because then the process is dotnet.exe and not TextSnip.
    /// </summary>
    private static string? ExecutablePath
    {
        get
        {
            var path = Environment.ProcessPath;
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            return string.Equals(Path.GetFileNameWithoutExtension(path), "dotnet", StringComparison.OrdinalIgnoreCase)
                ? null
                : path;
        }
    }

    public static bool CanEnable => ExecutablePath is not null;

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(ValueName) is string;
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

        if (enabled)
        {
            var path = ExecutablePath
                ?? throw new InvalidOperationException("Start with Windows needs the TextSnip.exe file.");
            key.SetValue(ValueName, StartupCommand.Build(path));
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
