namespace TextSnip.Core;

/// <summary>
/// Builds and recognizes the command line that Windows runs at sign-in.
/// </summary>
public static class StartupCommand
{
    /// <summary>The argument added to the startup entry, so the app knows it was not started by the user.</summary>
    public const string Argument = "--startup";

    /// <summary>The value stored in the Run registry key: the quoted path plus the startup argument.</summary>
    public static string Build(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        return $"\"{executablePath}\" {Argument}";
    }

    /// <summary>True when the app was launched by the startup entry.</summary>
    public static bool IsStartupLaunch(IEnumerable<string> args) =>
        args.Any(arg => string.Equals(arg, Argument, StringComparison.OrdinalIgnoreCase));
}
