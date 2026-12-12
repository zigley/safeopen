namespace SafeOpen.Core.Models;

/// <summary>
/// Result of comparing a file's magic bytes to its extension.
/// </summary>
public sealed class FileSignatureResult
{
    public required string FilePath { get; init; }

    /// <summary>Normalized extension without leading dot (claimed by the file name).</summary>
    public required string Extension { get; init; }

    /// <summary>Type implied by the extension (e.g. pdf, jpeg, stl).</summary>
    public required string ClaimedType { get; init; }

    /// <summary>Type identified from content / signatures.</summary>
    public string? DetectedType { get; init; }

    public bool IsMismatch { get; init; }

    /// <summary>
    /// True when an executable or script is hiding behind a document, image, or 3D extension.
    /// </summary>
    public bool IsHighRiskMismatch { get; init; }

    public string? WarningMessage { get; init; }
}
