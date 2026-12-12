using System.Runtime.InteropServices;

namespace SafeOpen.App.Cli;

/// <summary>
/// Attaches a console for CLI output when the app is built as WinExe.
/// </summary>
internal static class WindowsConsole
{
    private const int AttachParentProcess = -1;

    public static void EnsureAttached()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        if (!AttachConsole(AttachParentProcess))
        {
            AllocConsole();
        }

        // Rebind standard streams so Console.WriteLine reaches the attached console.
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
        Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
        Console.SetIn(new StreamReader(Console.OpenStandardInput()));
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AllocConsole();
}
