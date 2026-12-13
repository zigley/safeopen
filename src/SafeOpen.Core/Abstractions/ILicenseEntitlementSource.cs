using SafeOpen.Core.Licensing;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Queries the current Store (or fake) entitlement for the subscription add-on.
/// </summary>
public interface ILicenseEntitlementSource
{
    /// <summary>Human-readable name for diagnostics (e.g. Store, Fake).</summary>
    string SourceName { get; }

    Task<LicenseEntitlement> GetEntitlementAsync(CancellationToken cancellationToken = default);
}
