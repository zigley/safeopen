using SafeOpen.Core.Models;
using SafeOpen.Core.Scanning;

namespace SafeOpen.Core.Tests;

public sealed class DefenderExitCodeMapperTests
{
    [Theory]
    [InlineData(0, DefenderScanStatus.Clean)]
    [InlineData(2, DefenderScanStatus.ThreatDetected)]
    [InlineData(1, DefenderScanStatus.Failed)]
    [InlineData(3, DefenderScanStatus.Failed)]
    [InlineData(-1, DefenderScanStatus.Failed)]
    [InlineData(259, DefenderScanStatus.Failed)]
    public void Maps_known_exit_codes(int exitCode, DefenderScanStatus expected)
    {
        Assert.Equal(expected, DefenderExitCodeMapper.FromExitCode(exitCode));
    }
}
