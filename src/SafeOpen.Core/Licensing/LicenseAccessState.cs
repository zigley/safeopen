namespace SafeOpen.Core.Licensing;

/// <summary>
/// Effective access state after combining a live Store query with the offline cache.
/// </summary>
public enum LicenseAccessState
{
    /// <summary>Paid subscription is active (live Store result).</summary>
    Active = 0,

    /// <summary>Free trial period is active (live Store result).</summary>
    Trial = 1,

    /// <summary>No active entitlement (expired, never purchased, or canceled).</summary>
    Expired = 2,

    /// <summary>
    /// Store query failed/unavailable, but a recent cached Active/Trial status is still
    /// within the offline grace window.
    /// </summary>
    OfflineGrace = 3,

    /// <summary>
    /// Licensing is not enforced (unpackaged / zip / local-dev build).
    /// </summary>
    NotRequired = 4
}
