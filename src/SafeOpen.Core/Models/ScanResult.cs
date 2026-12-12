namespace SafeOpen.Core.Models;

/// <summary>
/// Combined Defender + optional VirusTotal scan outcome (milestone 3).
/// </summary>
public sealed class ScanResult
{
    public required string FilePath { get; init; }
    public required string Sha256 { get; init; }
    public DefenderScanStatus DefenderStatus { get; init; }
    public VirusTotalLookupStatus VirusTotalStatus { get; init; }
    public bool IsFlagged { get; init; }
    public string? Summary { get; init; }
}

public enum DefenderScanStatus
{
    NotRun,
    Clean,
    ThreatDetected,
    Failed,
    Unavailable
}

public enum VirusTotalLookupStatus
{
    NotRun,
    Clean,
    Flagged,
    NotFound,
    RateLimited,
    MissingApiKey,
    Failed
}
