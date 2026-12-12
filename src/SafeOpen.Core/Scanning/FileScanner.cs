using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Models;

namespace SafeOpen.Core.Scanning;

/// <summary>
/// Orchestrates Defender + optional VirusTotal hash lookup into a combined <see cref="ScanResult"/>.
/// </summary>
public sealed class FileScanner
{
    private readonly IFileHasher _hasher;
    private readonly IDefenderScanner _defender;
    private readonly IVirusTotalClient _virusTotal;

    public FileScanner(
        IFileHasher hasher,
        IDefenderScanner defender,
        IVirusTotalClient virusTotal)
    {
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _defender = defender ?? throw new ArgumentNullException(nameof(defender));
        _virusTotal = virusTotal ?? throw new ArgumentNullException(nameof(virusTotal));
    }

    public async Task<ScanResult> ScanAsync(
        string filePath,
        bool isHighRiskMismatch,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("File not found.", filePath);
        }

        filePath = Path.GetFullPath(filePath);

        var sha256 = await _hasher.ComputeSha256Async(filePath, cancellationToken)
            .ConfigureAwait(false);

        var defenderStatus = await _defender.ScanFileAsync(filePath, cancellationToken)
            .ConfigureAwait(false);

        VirusTotalLookupResult vtResult;
        try
        {
            vtResult = await _virusTotal.LookupHashAsync(sha256, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            vtResult = new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Failed,
                ErrorMessage = "VirusTotal lookup failed unexpectedly."
            };
        }

        var decision = VerdictCombiner.Combine(defenderStatus, vtResult, isHighRiskMismatch);

        return new ScanResult
        {
            FilePath = filePath,
            Sha256 = sha256,
            DefenderStatus = defenderStatus,
            VirusTotalStatus = vtResult.Status,
            VirusTotalMalicious = vtResult.Malicious,
            VirusTotalSuspicious = vtResult.Suspicious,
            Verdict = decision.Verdict,
            Reasons = decision.Reasons,
            Summary = decision.Summary
        };
    }
}
