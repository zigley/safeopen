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

    /// <summary>
    /// Retired VirusTotal DPAPI key file. Deleted on startup when present; no longer read or written.
    /// </summary>
    public const string LegacyVirusTotalApiKeyFileName = "vt.key";

    /// <summary>
    /// Persisted donate-prompt cadence settings (dont-show-again, action counts).
    /// </summary>
    public const string DonateSettingsFileName = "donate-settings.json";

    /// <summary>
    /// Cached remote sponsor/spot.json payload for offline fallback.
    /// </summary>
    public const string SponsorConfigCacheFileName = "sponsor-spot-cache.json";

    /// <summary>
    /// Cached sponsor spot image bytes for offline display.
    /// </summary>
    public const string SponsorImageCacheFileName = "sponsor-spot-image.bin";

    /// <summary>
    /// Sidecar file storing the https image URL that <see cref="SponsorImageCacheFileName"/> belongs to.
    /// </summary>
    public const string SponsorImageCacheUrlFileName = "sponsor-spot-image.url";

    /// <summary>
    /// Relative HKCU path for the per-user "Safe Open" shell verb (no admin required).
    /// Full path: HKCU\Software\Classes\*\shell\SafeOpen
    /// </summary>
    public const string ContextMenuShellKey = @"Software\Classes\*\shell\SafeOpen";
    public const string ContextMenuCommandKey = @"Software\Classes\*\shell\SafeOpen\command";

    public const string ContextMenuVerbLabel = "Safe Open";

    /// <summary>
    /// Relative HKCU path for the per-user "Convert with SafeOpen…" shell verb.
    /// </summary>
    public const string ConvertContextMenuShellKey = @"Software\Classes\*\shell\SafeOpenConvert";

    public const string ConvertContextMenuCommandKey = @"Software\Classes\*\shell\SafeOpenConvert\command";

    public const string ConvertContextMenuVerbLabel = "Convert with SafeOpen…";

    /// <summary>
    /// HKCU Run key for optional start-with-Windows (SafeOpen --watch).
    /// Unpackaged installs only; packaged mode uses <see cref="StartupTaskId"/>.
    /// </summary>
    public const string AutostartRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public const string AutostartValueName = "SafeOpen";

    /// <summary>
    /// MSIX <c>windows.startupTask</c> TaskId (must match Package.appxmanifest).
    /// </summary>
    public const string StartupTaskId = "SafeOpenWatcher";

    /// <summary>
    /// CLSID for the packaged File Explorer <c>IExplorerCommand</c> handler
    /// (must match Package.appxmanifest com:Class / desktop5:Verb).
    /// </summary>
    public const string ExplorerCommandClsid = "7F3E9A2C-4B81-4D6E-9C15-8A0F2E6D1B47";

    /// <summary>
    /// CLSID for the packaged "Convert with SafeOpen…" Explorer command.
    /// </summary>
    public const string ConvertExplorerCommandClsid = "A1B2C3D4-E5F6-7890-ABCD-EF1234567890";

    /// <summary>
    /// App execution alias declared in the MSIX manifest (ends with .exe).
    /// </summary>
    public const string AppExecutionAlias = "SafeOpen.exe";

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
