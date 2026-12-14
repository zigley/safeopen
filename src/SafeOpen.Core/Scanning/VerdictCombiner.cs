using SafeOpen.Core.Models;

namespace SafeOpen.Core.Scanning;

/// <summary>
/// Pure function: combine Defender and detection signals into Clean / Warn / Block.
/// </summary>
public static class VerdictCombiner
{
    public static VerdictDecision Combine(
        DefenderScanStatus defenderStatus,
        bool isHighRiskMismatch)
    {
        var reasons = new List<string>();
        var block = false;
        var warn = false;

        if (defenderStatus == DefenderScanStatus.ThreatDetected)
        {
            block = true;
            reasons.Add("Microsoft Defender reported a threat.");
        }

        if (defenderStatus is DefenderScanStatus.Failed or DefenderScanStatus.Unavailable)
        {
            warn = true;
            reasons.Add(
                defenderStatus == DefenderScanStatus.Unavailable
                    ? "Microsoft Defender could not be found (could not scan)."
                    : "Microsoft Defender could not scan the file.");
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
}
