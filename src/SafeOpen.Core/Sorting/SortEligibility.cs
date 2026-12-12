using SafeOpen.Core.Models;

namespace SafeOpen.Core.Sorting;

/// <summary>
/// Pure checks for whether a file should be auto-sorted into its rule folder.
/// </summary>
public static class SortEligibility
{
    /// <summary>
    /// Returns a skip reason, or null when the file is eligible to move.
    /// </summary>
    public static string? GetSkipReason(
        string filePath,
        RouteDecision route,
        SafeOpenRules rules,
        bool sortEnabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(rules);

        if (!sortEnabled)
        {
            return "Sorting disabled for this run (--no-sort).";
        }

        if (!rules.AutoSortEnabled)
        {
            return "Sorting disabled in rules.json (autoSort=false).";
        }

        if (!route.AllowAutoSort)
        {
            return route.Reason
                   ?? "Executables, scripts, and blocked types are never auto-sorted.";
        }

        if (string.IsNullOrWhiteSpace(route.TargetFolder))
        {
            return "No sort folder configured for this file type.";
        }

        var sourceDir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (string.IsNullOrEmpty(sourceDir))
        {
            return "Could not resolve the source directory.";
        }

        var targetDir = Path.GetFullPath(route.TargetFolder);
        if (PathsEqual(sourceDir, targetDir))
        {
            return "File is already in its target folder.";
        }

        return null;
    }

    public static bool PathsEqual(string left, string right) =>
        string.Equals(
            TrimEndingSeparators(Path.GetFullPath(left)),
            TrimEndingSeparators(Path.GetFullPath(right)),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static string TrimEndingSeparators(string path) =>
        path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
