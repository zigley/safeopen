using SafeOpen.Core.Models;

namespace SafeOpen.Core.Scanning;

/// <summary>
/// Maps MpCmdRun.exe exit codes to <see cref="DefenderScanStatus"/>.
/// </summary>
public static class DefenderExitCodeMapper
{
    /// <summary>
    /// 0 = clean, 2 = threat found, anything else = could not scan.
    /// </summary>
    public static DefenderScanStatus FromExitCode(int exitCode) =>
        exitCode switch
        {
            0 => DefenderScanStatus.Clean,
            2 => DefenderScanStatus.ThreatDetected,
            _ => DefenderScanStatus.Failed
        };
}
