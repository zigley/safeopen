using SafeOpen.Core.Models;
using SafeOpen.Core.Scanning;

namespace SafeOpen.Core.Tests;

public sealed class VerdictCombinerTests
{
    [Fact]
    public void Clean_when_defender_clean_and_no_mismatch()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Clean,
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Clean, result.Verdict);
        Assert.Empty(result.Reasons);
    }

    [Fact]
    public void Warn_when_defender_unavailable()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Unavailable,
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Warn, result.Verdict);
        Assert.Contains(result.Reasons, r => r.Contains("could not be found", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Warn_when_defender_failed()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Failed,
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Warn, result.Verdict);
        Assert.Contains(result.Reasons, r => r.Contains("could not scan", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Warn_when_high_risk_mismatch()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Clean,
            isHighRiskMismatch: true);

        Assert.Equal(OpenVerdict.Warn, result.Verdict);
        Assert.Contains(result.Reasons, r => r.Contains("High-risk", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Block_when_defender_threat()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.ThreatDetected,
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Block, result.Verdict);
        Assert.Contains(result.Reasons, r => r.Contains("Defender", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Block_takes_precedence_over_warn_signals()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.ThreatDetected,
            isHighRiskMismatch: true);

        Assert.Equal(OpenVerdict.Block, result.Verdict);
        Assert.True(result.Reasons.Count >= 2);
    }

    [Fact]
    public void Combined_warn_reasons_include_mismatch_and_defender_failed()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Failed,
            isHighRiskMismatch: true);

        Assert.Equal(OpenVerdict.Warn, result.Verdict);
        Assert.Equal(2, result.Reasons.Count);
    }
}
