using SafeOpen.Core.Conversion;
using SafeOpen.Core.Models;

namespace SafeOpen.Core.Tests;

public sealed class ConversionScanGateTests
{
    [Theory]
    [InlineData(OpenVerdict.Warn)]
    [InlineData(OpenVerdict.Block)]
    public void Refuses_flagged_verdicts(OpenVerdict verdict)
    {
        var scan = new ScanResult
        {
            FilePath = @"C:\Downloads\bad.exe",
            Sha256 = "abc",
            Verdict = verdict,
            Reasons = ["flagged"],
            Summary = "flagged"
        };

        Assert.True(ConversionScanGate.ShouldRefuse(scan));
        Assert.Contains("Conversion refused", ConversionScanGate.RefusalMessage(scan));
        Assert.Contains(verdict.ToString(), ConversionScanGate.RefusalMessage(scan));
    }

    [Fact]
    public void Allows_clean_verdict()
    {
        var scan = new ScanResult
        {
            FilePath = @"C:\Downloads\ok.png",
            Sha256 = "abc",
            Verdict = OpenVerdict.Clean,
            Reasons = [],
            Summary = "clean"
        };

        Assert.False(ConversionScanGate.ShouldRefuse(scan));
    }
}
