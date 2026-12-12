using SafeOpen.Core.Models;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Runs Windows Defender against a single file (MpCmdRun.exe -ScanType 3).
/// </summary>
public interface IDefenderScanner
{
    Task<DefenderScanStatus> ScanFileAsync(string filePath, CancellationToken cancellationToken = default);
}
