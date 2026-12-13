using SafeOpen.Core.Licensing;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Persists the last known Active/Trial entitlement for offline grace.
/// </summary>
public interface ILicenseCache
{
    Task<CachedLicenseStatus?> ReadAsync(CancellationToken cancellationToken = default);

    Task WriteAsync(CachedLicenseStatus status, CancellationToken cancellationToken = default);

    Task ClearAsync(CancellationToken cancellationToken = default);
}
