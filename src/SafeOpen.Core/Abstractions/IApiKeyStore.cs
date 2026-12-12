namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Persists the VirusTotal API key with Windows DPAPI (CurrentUser).
/// </summary>
public interface IApiKeyStore
{
    Task<string?> GetVirusTotalApiKeyAsync(CancellationToken cancellationToken = default);

    Task SetVirusTotalApiKeyAsync(string apiKey, CancellationToken cancellationToken = default);

    Task ClearVirusTotalApiKeyAsync(CancellationToken cancellationToken = default);
}
