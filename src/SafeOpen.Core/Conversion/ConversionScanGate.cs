using SafeOpen.Core.Models;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// Conversion is refused when the existing scan pipeline flags the file (Warn or Block).
/// </summary>
public static class ConversionScanGate
{
    public static bool ShouldRefuse(ScanResult scan) => scan.IsFlagged;

    public static string RefusalMessage(ScanResult scan) =>
        $"Conversion refused: scan flagged {Path.GetFileName(scan.FilePath)} ({scan.Verdict}). {scan.Summary}";
}
