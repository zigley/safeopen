using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Models;

namespace SafeOpen.Core.Scanning;

/// <summary>
/// Orchestrates Microsoft Defender scanning into a combined <see cref="ScanResult"/>.
/// </summary>
public sealed class FileScanner
{
    private readonly IFileHasher _hasher;
    private readonly IDefenderScanner _defender;

    public FileScanner(
        IFileHasher hasher,
        IDefenderScanner defender)
    {
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _defender = defender ?? throw new ArgumentNullException(nameof(defender));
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

        var decision = VerdictCombiner.Combine(defenderStatus, isHighRiskMismatch);

        return new ScanResult
        {
            FilePath = filePath,
            Sha256 = sha256,
            DefenderStatus = defenderStatus,
            Verdict = decision.Verdict,
            Reasons = decision.Reasons,
            Summary = decision.Summary
        };
    }
}
