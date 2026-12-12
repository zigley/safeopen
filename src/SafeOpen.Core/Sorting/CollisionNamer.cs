namespace SafeOpen.Core.Sorting;

/// <summary>
/// Pure collision naming: never overwrite; use "name (1).ext", "name (2).ext", ...
/// </summary>
public static class CollisionNamer
{
    /// <summary>
    /// Returns a free path under <paramref name="destinationDirectory"/> for
    /// <paramref name="fileName"/>. When the preferred name is free, returns that path;
    /// otherwise appends " (n)" before the extension.
    /// </summary>
    public static string AllocatePath(
        string destinationDirectory,
        string fileName,
        Func<string, bool>? pathExists = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var exists = pathExists ?? File.Exists;
        var preferred = Path.Combine(destinationDirectory, fileName);
        if (!exists(preferred))
        {
            return preferred;
        }

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName); // includes leading dot, or empty

        for (var n = 1; n < 10_000; n++)
        {
            var candidateName = $"{stem} ({n}){extension}";
            var candidate = Path.Combine(destinationDirectory, candidateName);
            if (!exists(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            $"Could not allocate a free file name for '{fileName}' in '{destinationDirectory}'.");
    }
}
