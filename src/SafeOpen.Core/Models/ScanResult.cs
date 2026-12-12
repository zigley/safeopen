namespace SafeOpen.Core.Models;

/// <summary>
/// Combined Defender + optional VirusTotal scan outcome.
/// </summary>
public sealed class ScanResult
{
    public required string FilePath { get; init; }
    public required string Sha256 { get; init; }
    public DefenderScanStatus DefenderStatus { get; init; }
    public VirusTotalLookupStatus VirusTotalStatus { get; init; }
    public int VirusTotalMalicious { get; init; }
    public int VirusTotalSuspicious { get; init; }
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

public enum VirusTotalLookupStatus
{
    NotRun,
    Clean,
    Suspicious,
    Malicious,
    NotFound,
    RateLimited,
    Unauthorized,
    MissingApiKey,
    Failed
}

/// <summary>
/// Combined open decision after Defender, VirusTotal, and detection signals.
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

/// <summary>
/// VirusTotal hash lookup details (hash only; never uploads the file).
/// </summary>
public sealed class VirusTotalLookupResult
{
    public required VirusTotalLookupStatus Status { get; init; }
    public int Malicious { get; init; }
    public int Suspicious { get; init; }
    public string? ErrorMessage { get; init; }

    public static VirusTotalLookupResult MissingApiKey() => new()
    {
        Status = VirusTotalLookupStatus.MissingApiKey
    };

    public static VirusTotalLookupResult NotRun() => new()
    {
        Status = VirusTotalLookupStatus.NotRun
    };
}
