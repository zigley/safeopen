namespace SafeOpen.Core.Conversion;

/// <summary>
/// Validates that conversion inputs exist as files (not directories) and resolves full paths.
/// </summary>
public static class ConversionPathValidator
{
    public static bool TryValidateSources(
        IReadOnlyList<string> sources,
        out IReadOnlyList<string> fullPaths,
        out string? error)
    {
        fullPaths = Array.Empty<string>();
        error = null;

        if (sources is null || sources.Count == 0)
        {
            error = "No source file specified.";
            return false;
        }

        var resolved = new List<string>(sources.Count);
        foreach (var source in sources)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                error = "Source path is empty.";
                return false;
            }

            string full;
            try
            {
                full = Path.GetFullPath(source.Trim());
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                error = $"Invalid source path: {ex.Message}";
                return false;
            }

            if (Directory.Exists(full))
            {
                error = $"Source is a directory (not supported): {full}";
                return false;
            }

            if (!File.Exists(full))
            {
                error = $"File not found: {full}";
                return false;
            }

            resolved.Add(full);
        }

        fullPaths = resolved;
        return true;
    }

    public static bool TryValidateOutputDirectory(string? outputDirectory, string fallbackDirectory, out string directory, out string? error)
    {
        error = null;
        directory = fallbackDirectory;

        var raw = string.IsNullOrWhiteSpace(outputDirectory) ? fallbackDirectory : outputDirectory.Trim();
        try
        {
            directory = Path.GetFullPath(raw);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = $"Invalid output directory: {ex.Message}";
            return false;
        }

        return true;
    }
}
