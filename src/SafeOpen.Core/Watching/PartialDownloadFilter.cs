namespace SafeOpen.Core.Watching;

/// <summary>
/// Identifies incomplete browser/download temp files that must not be scanned yet.
/// </summary>
public static class PartialDownloadFilter
{
    private static readonly HashSet<string> IgnoredExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".crdownload",
        ".part",
        ".tmp",
        ".partial"
    };

    /// <summary>
    /// True when the path's extension is a known in-progress download suffix.
    /// </summary>
    public static bool IsPartialDownload(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return false;
        }

        var extension = Path.GetExtension(filePath);
        return !string.IsNullOrEmpty(extension) && IgnoredExtensions.Contains(extension);
    }
}
