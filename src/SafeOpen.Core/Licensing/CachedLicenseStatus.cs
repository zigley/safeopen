namespace SafeOpen.Core.Licensing;

/// <summary>
/// Persisted last-known good entitlement used for offline grace.
/// Only Active/Trial snapshots are written to the cache.
/// </summary>
public sealed record CachedLicenseStatus(
    LicenseKind Kind,
    DateTimeOffset? ExpirationUtc,
    string? SkuStoreId,
    DateTimeOffset CachedAtUtc);
