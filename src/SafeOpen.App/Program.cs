namespace SafeOpen.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        // File arguments will be handled in later milestones (context menu / CLI).
        _ = args;

        Application.Run(new MainForm());
    }
}
