using SafeOpen.Core.Models;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Orchestrates detect → scan → warn → route → sort for a single file.
/// </summary>
public interface ISafeOpenPipeline
{
    Task<SafeOpenPipelineResult> ProcessAsync(
        string filePath,
        SafeOpenPipelineOptions options,
        CancellationToken cancellationToken = default);
}

public sealed class SafeOpenPipelineOptions
{
    /// <summary>
    /// When true, open a flagged file after the user confirms "Open anyway".
    /// </summary>
    public bool OpenAnyway { get; init; }

    /// <summary>
    /// When true, attempt Downloads sorting after a successful open decision.
    /// </summary>
    public bool SortIfInDownloads { get; init; } = true;
}

public sealed class SafeOpenPipelineResult
{
    public required string FilePath { get; init; }
    public FileSignatureResult? Signature { get; init; }
    public ScanResult? Scan { get; init; }
    public RouteDecision? Route { get; init; }
    public SortPlan? Sort { get; init; }
    public MoveRecord? Move { get; init; }
    public bool Opened { get; init; }
    public bool RequiresConfirmation { get; init; }
    public string? Message { get; init; }
}
