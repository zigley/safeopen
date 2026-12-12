namespace SafeOpen.Core.Paths;

/// <summary>
/// Well-known relative names used under the per-user SafeOpen data directory.
/// Absolute paths are resolved by the Windows app layer (%AppData%\SafeOpen).
/// </summary>
public static class SafeOpenPaths
{
    public const string AppFolderName = "SafeOpen";
    public const string RulesFileName = "rules.json";
    public const string MoveLogFileName = "move-log.json";
    public const string ApiKeyFileName = "virustotal.key";

    /// <summary>
    /// Default Bambu Studio install path on Windows (configurable later via rules).
    /// </summary>
    public const string DefaultBambuStudioPath =
        @"C:\Program Files\Bambu Studio\bambu-studio.exe";
}
