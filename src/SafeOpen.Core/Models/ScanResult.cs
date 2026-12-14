namespace SafeOpen.Core.Models;

/// <summary>
/// Defender scan outcome plus type-mismatch signals, combined into an open verdict.
/// </summary>
public sealed class ScanResult
{
    public required string FilePath { get; init; }
    public required string Sha256 { get; init; }
    public DefenderScanStatus DefenderStatus { get; init; }
    public required OpenVerdict Verdict { get; init; }
    public required IReadOnlyList<string> Reasons { get; init; }
    public string? Summary { get; init; }

    public bool IsFlagged => Verdict is OpenVerdict.Warn or OpenVerdict.Block;
}

public enum DefenderScanStatus
{
    NotRun,
    Clean,
    ThreatDetected,
    Failed,
    Unavailable
}

/// <summary>
/// Combined open decision after Defender and detection signals.
/// </summary>
public enum OpenVerdict
{
    Clean,
    Warn,
    Block
}

/// <summary>
/// Pure combiner output: verdict plus human-readable reasons.
/// </summary>
public sealed class VerdictDecision
{
    public required OpenVerdict Verdict { get; init; }
    public required IReadOnlyList<string> Reasons { get; init; }

    public string Summary =>
        Reasons.Count == 0
            ? Verdict.ToString()
            : string.Join("; ", Reasons);
}
