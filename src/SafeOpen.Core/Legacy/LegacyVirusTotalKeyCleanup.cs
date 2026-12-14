using SafeOpen.Core.Paths;

namespace SafeOpen.Core.Legacy;

/// <summary>
/// Best-effort removal of the retired VirusTotal DPAPI key file (%AppData%\SafeOpen\vt.key).
/// Chosen over ignoring the file so leftover secrets are not left on disk.
/// </summary>
public static class LegacyVirusTotalKeyCleanup
{
    /// <summary>
    /// Deletes <see cref="SafeOpenPaths.LegacyVirusTotalApiKeyFileName"/> under the app data folder
    /// when present. Never throws; IO / ACL failures are ignored.
    /// </summary>
    public static void TryDeleteLegacyKeyFile(string? dataDirectory = null)
    {
        try
        {
            var root = string.IsNullOrWhiteSpace(dataDirectory)
                ? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    SafeOpenPaths.AppFolderName)
                : dataDirectory;

            var keyPath = Path.Combine(root, SafeOpenPaths.LegacyVirusTotalApiKeyFileName);
            if (File.Exists(keyPath))
            {
                File.Delete(keyPath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Best-effort cleanup only.
        }
    }
}
