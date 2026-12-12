namespace SafeOpen.Core.Extensions;

/// <summary>
/// Normalizes file extensions for rule lookup and comparisons.
/// </summary>
public static class ExtensionNormalizer
{
    /// <summary>
    /// Returns a lowercase extension without a leading dot.
    /// Empty or whitespace input yields an empty string.
    /// </summary>
    public static string Normalize(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return string.Empty;
        }

        var trimmed = extension.Trim();
        if (trimmed.StartsWith('.'))
        {
            trimmed = trimmed[1..];
        }

        return trimmed.ToLowerInvariant();
    }
}
