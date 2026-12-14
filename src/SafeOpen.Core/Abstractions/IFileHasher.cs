namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Computes content hashes for scan display and conversion TOCTOU checks.
/// </summary>
public interface IFileHasher
{
    Task<string> ComputeSha256Async(string filePath, CancellationToken cancellationToken = default);
}
