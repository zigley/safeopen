using SafeOpen.Core.Models;

namespace SafeOpen.Core.Scanning;

/// <summary>
/// Pure function: combine Defender, VirusTotal, and detection signals into Clean / Warn / Block.
/// </summary>
public static class VerdictCombiner
{
    public static VerdictDecision Combine(
        DefenderScanStatus defenderStatus,
        VirusTotalLookupResult? virusTotal,
        bool isHighRiskMismatch)
    {
        virusTotal ??= VirusTotalLookupResult.NotRun();

        var reasons = new List<string>();
        var block = false;
        var warn = false;

        if (defenderStatus == DefenderScanStatus.ThreatDetected)
        {
            block = true;
            reasons.Add("Windows Defender reported a threat.");
        }

        if (virusTotal.Malicious >= 1
            || virusTotal.Status == VirusTotalLookupStatus.Malicious)
        {
            block = true;
            var count = Math.Max(virusTotal.Malicious, 1);
            reasons.Add($"VirusTotal reported {count} malicious detection(s).");
        }

        if (defenderStatus is DefenderScanStatus.Failed or DefenderScanStatus.Unavailable)
        {
            warn = true;
            reasons.Add(
                defenderStatus == DefenderScanStatus.Unavailable
                    ? "Windows Defender could not be found (could not scan)."
                    : "Windows Defender could not scan the file.");
        }

        if (HasSuspiciousVirusTotal(virusTotal))
        {
            warn = true;
            var count = Math.Max(virusTotal.Suspicious, 1);
            reasons.Add($"VirusTotal reported {count} suspicious detection(s).");
        }

        if (isHighRiskMismatch)
        {
            warn = true;
            reasons.Add("High-risk type mismatch between file extension and content.");
        }

        if (block)
        {
            return new VerdictDecision
            {
                Verdict = OpenVerdict.Block,
                Reasons = reasons
            };
        }

        if (warn)
        {
            return new VerdictDecision
            {
                Verdict = OpenVerdict.Warn,
                Reasons = reasons
            };
        }

        return new VerdictDecision
        {
            Verdict = OpenVerdict.Clean,
            Reasons = Array.Empty<string>()
        };
    }

    private static bool HasSuspiciousVirusTotal(VirusTotalLookupResult virusTotal)
    {
        if (virusTotal.Malicious >= 1
            || virusTotal.Status == VirusTotalLookupStatus.Malicious)
        {
            return false;
        }

        return virusTotal.Status == VirusTotalLookupStatus.Suspicious
               || virusTotal.Suspicious >= 1;
    }
}
