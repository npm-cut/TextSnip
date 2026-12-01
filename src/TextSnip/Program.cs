using TextSnip.Core;

namespace TextSnip;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Only one copy at a time: a second launch would fight for the global hotkey.
        using var mutex = new Mutex(initiallyOwned: true, @"Local\TextSnip.SingleInstance", out var isFirst);
        if (!isFirst)
        {
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApplicationContext(StartupCommand.IsStartupLaunch(args)));
    }
}
