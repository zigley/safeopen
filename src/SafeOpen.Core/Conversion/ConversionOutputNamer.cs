using SafeOpen.Core.Sorting;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// Allocates non-destructive output paths that stay under the target directory.
/// Never returns the source path itself as a destination.
/// </summary>
public static class ConversionOutputNamer
{
    public static string AllocateFile(
        string outputDirectory,
        string preferredFileName,
        Func<string, bool>? pathExists = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(preferredFileName);

        var safeName = OutputPathSafety.SanitizeFileName(preferredFileName);
        var root = Path.GetFullPath(outputDirectory);
        Directory.CreateDirectory(root);

        var allocated = CollisionNamer.AllocatePath(root, safeName, pathExists);
        return OutputPathSafety.EnsureUnderDirectory(root, allocated);
    }

    /// <summary>
    /// Allocates a free directory path (for PDF→images page folders), using "name (n)" on collision.
    /// </summary>
    public static string AllocateDirectory(
        string parentDirectory,
        string preferredFolderName,
        Func<string, bool>? pathExists = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parentDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(preferredFolderName);

        var root = Path.GetFullPath(parentDirectory);
        Directory.CreateDirectory(root);
        var safeFolder = OutputPathSafety.SanitizeFileName(preferredFolderName, fallbackStem: "pages");
        var exists = pathExists ?? (p => Directory.Exists(p) || File.Exists(p));

        var preferred = Path.Combine(root, safeFolder);
        if (!exists(preferred))
        {
            var created = OutputPathSafety.EnsureUnderDirectory(root, preferred);
            Directory.CreateDirectory(created);
            return created;
        }

        for (var n = 1; n < 10_000; n++)
        {
            var candidate = Path.Combine(root, $"{safeFolder} ({n})");
            if (!exists(candidate))
            {
                var created = OutputPathSafety.EnsureUnderDirectory(root, candidate);
                Directory.CreateDirectory(created);
                return created;
            }
        }

        throw new InvalidOperationException(
            $"Could not allocate a free folder name for '{preferredFolderName}' in '{parentDirectory}'.");
    }
}
