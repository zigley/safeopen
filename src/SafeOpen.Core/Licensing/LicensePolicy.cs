namespace SafeOpen.Core.Licensing;

/// <summary>
/// Fixed licensing policy for SafeOpen Store builds.
/// </summary>
public static class LicensePolicy
{
    /// <summary>
    /// How long a cached Active/Trial status may authorize features when the Store
    /// cannot be queried (offline / Store service error).
    /// </summary>
    /// <remarks>
    /// 72 hours balances travel/offline use against stale entitlement after cancel.
    /// Microsoft Store subscriptions themselves do not offer a billing grace period
    /// after a failed renewal charge
    /// (https://learn.microsoft.com/en-us/windows/uwp/monetize/enable-subscription-add-ons-for-your-app#subscription-renewals-and-grace-periods).
    /// This cache window is app-local only.
    /// </remarks>
    public static readonly TimeSpan OfflineGracePeriod = TimeSpan.FromHours(72);

    /// <summary>
    /// Environment variable that forces a fake entitlement source for testing.
    /// Values: <c>active</c>, <c>yearly</c>, <c>trial</c>, <c>expired</c>, <c>offline</c> (query failure).
    /// </summary>
    public const string FakeLicenseEnvironmentVariable = "SAFEOPEN_FAKE_LICENSE";

    /// <summary>
    /// Placeholder product ID for the monthly subscription add-on (Partner Center).
    /// Replace after creating the add-on; see packaging/StoreIdentity.placeholders.md.
    /// </summary>
    public const string MonthlySubscriptionProductIdPlaceholder = "PLACEHOLDER_SAFEOPEN_SUB_MONTHLY";

    /// <summary>
    /// Placeholder product ID for the yearly subscription add-on (Partner Center).
    /// </summary>
    public const string YearlySubscriptionProductIdPlaceholder = "PLACEHOLDER_SAFEOPEN_SUB_YEARLY";

    /// <summary>
    /// Fallback price label when Store catalog prices are unavailable.
    /// </summary>
    public const string MonthlyFallbackPriceLabel = "$2.49 / month";

    /// <summary>
    /// Fallback price label when Store catalog prices are unavailable.
    /// </summary>
    public const string YearlyFallbackPriceLabel = "$14.99 / year";

    /// <summary>
    /// Shown under the yearly plan (~50% vs 12 × $2.49).
    /// </summary>
    public const string YearlySavingsNote = "Saves about 50% vs paying monthly";

    /// <summary>
    /// Cache file name under %AppData%\SafeOpen.
    /// </summary>
    public const string CacheFileName = "license-cache.json";

    /// <summary>True when <paramref name="storeId"/> is still a Partner Center placeholder.</summary>
    public static bool IsPlaceholderStoreId(string? storeId) =>
        !string.IsNullOrWhiteSpace(storeId)
        && storeId.StartsWith("PLACEHOLDER_", StringComparison.Ordinal);
}
