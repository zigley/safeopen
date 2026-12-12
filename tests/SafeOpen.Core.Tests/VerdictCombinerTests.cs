using SafeOpen.Core.Models;
using SafeOpen.Core.Scanning;

namespace SafeOpen.Core.Tests;

public sealed class VerdictCombinerTests
{
    [Fact]
    public void Clean_when_defender_clean_and_no_vt_and_no_mismatch()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Clean,
            VirusTotalLookupResult.MissingApiKey(),
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Clean, result.Verdict);
        Assert.Empty(result.Reasons);
    }

    [Fact]
    public void Clean_when_vt_not_found_is_treated_as_no_data()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Clean,
            new VirusTotalLookupResult { Status = VirusTotalLookupStatus.NotFound },
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Clean, result.Verdict);
        Assert.Empty(result.Reasons);
    }

    [Fact]
    public void Clean_when_vt_reports_clean_stats()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Clean,
            new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Clean,
                Malicious = 0,
                Suspicious = 0
            },
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Clean, result.Verdict);
    }

    [Fact]
    public void Warn_when_defender_unavailable()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Unavailable,
            VirusTotalLookupResult.NotRun(),
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Warn, result.Verdict);
        Assert.Contains(result.Reasons, r => r.Contains("could not be found", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Warn_when_defender_failed()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Failed,
            VirusTotalLookupResult.MissingApiKey(),
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Warn, result.Verdict);
        Assert.Contains(result.Reasons, r => r.Contains("could not scan", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Warn_when_vt_suspicious()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Clean,
            new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Suspicious,
                Malicious = 0,
                Suspicious = 3
            },
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Warn, result.Verdict);
        Assert.Contains(result.Reasons, r => r.Contains("suspicious", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Warn_when_high_risk_mismatch()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Clean,
            VirusTotalLookupResult.MissingApiKey(),
            isHighRiskMismatch: true);

        Assert.Equal(OpenVerdict.Warn, result.Verdict);
        Assert.Contains(result.Reasons, r => r.Contains("High-risk", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Block_when_defender_threat()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.ThreatDetected,
            VirusTotalLookupResult.MissingApiKey(),
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Block, result.Verdict);
        Assert.Contains(result.Reasons, r => r.Contains("Defender", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Block_when_vt_malicious_at_least_one()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Clean,
            new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Malicious,
                Malicious = 1,
                Suspicious = 0
            },
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Block, result.Verdict);
        Assert.Contains(result.Reasons, r => r.Contains("malicious", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Block_takes_precedence_over_warn_signals()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.ThreatDetected,
            new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Suspicious,
                Malicious = 0,
                Suspicious = 2
            },
            isHighRiskMismatch: true);

        Assert.Equal(OpenVerdict.Block, result.Verdict);
        Assert.True(result.Reasons.Count >= 2);
    }

    [Fact]
    public void Block_when_vt_malicious_even_if_defender_failed()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Failed,
            new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Malicious,
                Malicious = 5,
                Suspicious = 1
            },
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Block, result.Verdict);
    }

    [Theory]
    [InlineData(VirusTotalLookupStatus.RateLimited)]
    [InlineData(VirusTotalLookupStatus.Unauthorized)]
    [InlineData(VirusTotalLookupStatus.Failed)]
    [InlineData(VirusTotalLookupStatus.NotRun)]
    public void Vt_errors_do_not_force_warn_when_defender_clean(VirusTotalLookupStatus status)
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Clean,
            new VirusTotalLookupResult { Status = status },
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Clean, result.Verdict);
    }

    [Fact]
    public void Null_vt_is_treated_as_not_run()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Clean,
            virusTotal: null,
            isHighRiskMismatch: false);

        Assert.Equal(OpenVerdict.Clean, result.Verdict);
    }

    [Fact]
    public void Combined_warn_reasons_include_mismatch_and_suspicious()
    {
        var result = VerdictCombiner.Combine(
            DefenderScanStatus.Clean,
            new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Suspicious,
                Suspicious = 2
            },
            isHighRiskMismatch: true);

        Assert.Equal(OpenVerdict.Warn, result.Verdict);
        Assert.Equal(2, result.Reasons.Count);
    }
}
