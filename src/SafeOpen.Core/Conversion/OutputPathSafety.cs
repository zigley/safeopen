using System.Text;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// Sanitizes output file/folder names and ensures resolved paths stay under a target folder.
/// </summary>
public static class OutputPathSafety
{
    private static readonly char[] InvalidNameChars =
        Path.GetInvalidFileNameChars();

    public static string SanitizeFileName(string name, string fallbackStem = "output")
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return fallbackStem;
        }

        var trimmed = name.Trim().Replace('\\', '/');
        // Reject absolute / relative traversal before character scrubbing.
        if (trimmed.Contains("..", StringComparison.Ordinal)
            || trimmed.Contains('/')
            || trimmed.Contains(':'))
        {
            var slash = trimmed.LastIndexOf('/');
            trimmed = slash >= 0 ? trimmed[(slash + 1)..] : trimmed;
            trimmed = trimmed.Replace("..", "_", StringComparison.Ordinal);
        }

        var sb = new StringBuilder(trimmed.Length);
        foreach (var ch in trimmed)
        {
            if (Array.IndexOf(InvalidNameChars, ch) >= 0 || ch < 32 || ch is ':' or '*' or '?' or '"' or '<' or '>' or '|')
            {
                sb.Append('_');
            }
            else
            {
                sb.Append(ch);
            }
        }

        var cleaned = sb.ToString().Trim().TrimEnd('.');
        if (string.IsNullOrWhiteSpace(cleaned)
            || cleaned.All(c => c is '_' or '.')
            || cleaned is "." or ".."
            || cleaned.Equals("CON", StringComparison.OrdinalIgnoreCase)
            || cleaned.Equals("PRN", StringComparison.OrdinalIgnoreCase)
            || cleaned.Equals("AUX", StringComparison.OrdinalIgnoreCase)
            || cleaned.Equals("NUL", StringComparison.OrdinalIgnoreCase))
        {
            return fallbackStem;
        }

        return cleaned;
    }

    /// <summary>
    /// Returns true when <paramref name="candidatePath"/> resolves inside <paramref name="targetDirectory"/>.
    /// </summary>
    public static bool IsUnderDirectory(string targetDirectory, string candidatePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(candidatePath);

        var root = Path.GetFullPath(targetDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var full = Path.GetFullPath(candidatePath);
        var prefix = root + Path.DirectorySeparatorChar;
        return full.Equals(root, StringComparison.OrdinalIgnoreCase)
               || full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    public static string EnsureUnderDirectory(string targetDirectory, string candidatePath)
    {
        if (!IsUnderDirectory(targetDirectory, candidatePath))
        {
            throw new InvalidOperationException(
                $"Refusing to write outside the target folder: {candidatePath}");
        }

        return Path.GetFullPath(candidatePath);
    }
}
