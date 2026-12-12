using SafeOpen.App.Cli;

namespace SafeOpen.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // CLI path: SafeOpen.exe [--dry-run] [--scan] [--no-sort] <file>
        //           | --set-vt-key | --install | --uninstall | --undo [--list]
        // GUI (drag-drop) arrives in milestone 5; keep the shell window for no-arg launches.
        if (args.Length > 0)
        {
            WindowsConsole.EnsureAttached();
            return SafeOpenCli.RunAsync(args).GetAwaiter().GetResult();
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }
}
