namespace SafeOpen.Core.Licensing;

/// <summary>
/// Raw entitlement snapshot from a license source (Store, fake provider, etc.).
/// </summary>
public sealed record LicenseEntitlement(
    LicenseKind Kind,
    bool IsActive,
    DateTimeOffset? ExpirationUtc,
    string? SkuStoreId,
    DateTimeOffset QueriedAtUtc,
    bool QuerySucceeded,
    string? ErrorMessage = null)
{
    public static LicenseEntitlement None(DateTimeOffset queriedAtUtc) =>
        new(
            Kind: LicenseKind.None,
            IsActive: false,
            ExpirationUtc: null,
            SkuStoreId: null,
            QueriedAtUtc: queriedAtUtc,
            QuerySucceeded: true);

    public static LicenseEntitlement Failed(DateTimeOffset queriedAtUtc, string error) =>
        new(
            Kind: LicenseKind.None,
            IsActive: false,
            ExpirationUtc: null,
            SkuStoreId: null,
            QueriedAtUtc: queriedAtUtc,
            QuerySucceeded: false,
            ErrorMessage: error);
}
