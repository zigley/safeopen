namespace SafeOpen.Core.Paths;

/// <summary>
/// Well-known relative names used under the per-user SafeOpen data directory.
/// Absolute paths are resolved by the Windows app layer (%AppData%\SafeOpen).
/// </summary>
public static class SafeOpenPaths
{
    public const string AppFolderName = "SafeOpen";
    public const string RulesFileName = "rules.json";
    public const string MoveLogFileName = "moves.log";
    public const string ApiKeyFileName = "vt.key";

    /// <summary>
    /// Relative HKCU path for the per-user "Safe Open" shell verb (no admin required).
    /// Full path: HKCU\Software\Classes\*\shell\SafeOpen
    /// </summary>
    public const string ContextMenuShellKey = @"Software\Classes\*\shell\SafeOpen";

    public const string ContextMenuCommandKey = @"Software\Classes\*\shell\SafeOpen\command";

    public const string ContextMenuVerbLabel = "Safe Open";

    /// <summary>
    /// HKCU Run key for optional start-with-Windows (SafeOpen --watch).
    /// </summary>
    public const string AutostartRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public const string AutostartValueName = "SafeOpen";

    /// <summary>
    /// Named mutex for a single Downloads watcher instance (per user session).
    /// </summary>
    public const string WatcherMutexName = @"Local\SafeOpen_DownloadsWatcher";

    /// <summary>
    /// Default Bambu Studio install path on Windows (configurable later via rules).
    /// </summary>
    public const string DefaultBambuStudioPath =
        @"C:\Program Files\Bambu Studio\bambu-studio.exe";
}
