namespace SafeOpen.Core.Models;

/// <summary>
/// Result of comparing a file's magic bytes to its extension (milestone 2).
/// </summary>
public sealed class FileSignatureResult
{
    public required string FilePath { get; init; }
    public required string Extension { get; init; }
    public string? DetectedType { get; init; }
    public bool IsMismatch { get; init; }
    public string? WarningMessage { get; init; }
}
