using SafeOpen.Core.Models;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Looks up a file SHA-256 on the VirusTotal v3 API (hash only; never uploads the file).
/// </summary>
public interface IVirusTotalClient
{
    Task<VirusTotalLookupResult> LookupHashAsync(string sha256, CancellationToken cancellationToken = default);
}
