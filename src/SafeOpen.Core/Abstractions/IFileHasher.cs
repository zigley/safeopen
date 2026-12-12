namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Computes content hashes for VirusTotal lookups.
/// </summary>
public interface IFileHasher
{
    Task<string> ComputeSha256Async(string filePath, CancellationToken cancellationToken = default);
}
