using SafeOpen.App.Cli;
using SafeOpen.App.Packaging;
using SafeOpen.App.Watching;
using SafeOpen.Core.Legacy;
using SafeOpen.Core.Packaging;

namespace SafeOpen.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Safer than ignoring leftovers: delete our own retired VT key file if present.
        LegacyVirusTotalKeyCleanup.TryDeleteLegacyKeyFile();

        // Packaged startupTask launches SafeOpen.exe with no argv; route to the watcher.
        if (args.Length == 0
            && PackageEnvironment.Instance.IsPackaged
            && PackagedActivation.IsStartupTaskActivation())
        {
            return RunWatcher();
        }

        // CLI / watcher / autostart when args are present; otherwise the drag-drop window.
        if (args.Length > 0)
        {
            if (IsWatchOnly(args))
            {
                return RunWatcher();
            }

            WindowsConsole.EnsureAttached();
            return SafeOpenCli.RunAsync(args).GetAwaiter().GetResult();
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }

    private static bool IsWatchOnly(string[] args) =>
        args.Length == 1
        && string.Equals(args[0], "--watch", StringComparison.OrdinalIgnoreCase);

    private static int RunWatcher()
    {
        if (!WatcherSingleInstance.TryAcquire(out var instance) || instance is null)
        {
            // Second --watch exits cleanly.
            return 0;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayWatcherContext(instance, showMainWindow: false));
        return 0;
    }
}
