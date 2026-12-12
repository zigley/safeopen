using SafeOpen.Core.Models;

namespace SafeOpen.App.Pipeline;

/// <summary>
/// Outcome of processing one file through detect → scan → (optional) sort → open.
/// </summary>
public sealed class FileProcessResult
{
    public required string FilePath { get; init; }
    public string FileName => Path.GetFileName(FilePath);
    public string? DetectedType { get; init; }
    public string? ClaimedType { get; init; }
    public OpenVerdict? Verdict { get; init; }
    public string? DestinationPath { get; init; }
    public bool Opened { get; init; }
    public bool Canceled { get; init; }
    public bool Blocked { get; init; }
    public string? Message { get; init; }
    public ScanResult? Scan { get; init; }
    public FileSignatureResult? Signature { get; init; }
    public int ExitCode { get; init; }
}
