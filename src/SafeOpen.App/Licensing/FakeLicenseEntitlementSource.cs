using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Licensing;

namespace SafeOpen.App.Licensing;

/// <summary>
/// Test/dev entitlement source controlled by <see cref="LicensePolicy.FakeLicenseEnvironmentVariable"/>.
/// </summary>
internal sealed class FakeLicenseEntitlementSource : ILicenseEntitlementSource
{
    private readonly IClock _clock;
    private readonly string _mode;

    public FakeLicenseEntitlementSource(string mode, IClock clock)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mode);
        _mode = mode.Trim();
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public string SourceName => $"Fake({_mode})";

    public Task<LicenseEntitlement> GetEntitlementAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;

        if (_mode.Equals("active", StringComparison.OrdinalIgnoreCase)
            || _mode.Equals("subscription", StringComparison.OrdinalIgnoreCase)
            || _mode.Equals("monthly", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new LicenseEntitlement(
                Kind: LicenseKind.Subscription,
                IsActive: true,
                ExpirationUtc: now.AddDays(30),
                SkuStoreId: StoreSubscriptionIds.MonthlySubscriptionStoreId + ".subscription",
                QueriedAtUtc: now,
                QuerySucceeded: true));
        }

        if (_mode.Equals("yearly", StringComparison.OrdinalIgnoreCase)
            || _mode.Equals("active-yearly", StringComparison.OrdinalIgnoreCase)
            || _mode.Equals("annual", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new LicenseEntitlement(
                Kind: LicenseKind.Subscription,
                IsActive: true,
                ExpirationUtc: now.AddDays(365),
                SkuStoreId: StoreSubscriptionIds.YearlySubscriptionStoreId + ".subscription",
                QueriedAtUtc: now,
                QuerySucceeded: true));
        }

        if (_mode.Equals("trial", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new LicenseEntitlement(
                Kind: LicenseKind.Trial,
                IsActive: true,
                ExpirationUtc: now.AddDays(14),
                SkuStoreId: StoreSubscriptionIds.MonthlySubscriptionStoreId + ".trial",
                QueriedAtUtc: now,
                QuerySucceeded: true));
        }

        if (_mode.Equals("expired", StringComparison.OrdinalIgnoreCase)
            || _mode.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(LicenseEntitlement.None(now));
        }

        if (_mode.Equals("offline", StringComparison.OrdinalIgnoreCase)
            || _mode.Equals("error", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(LicenseEntitlement.Failed(now, "Simulated Store offline/error."));
        }

        return Task.FromResult(LicenseEntitlement.Failed(
            now,
            $"Unknown {LicensePolicy.FakeLicenseEnvironmentVariable} value '{_mode}'. "
            + "Use active, yearly, trial, expired, or offline."));
    }

    /// <summary>
    /// Reads the fake-license env var. Returns null when unset (use real Store source).
    /// </summary>
    public static string? ReadConfiguredMode()
    {
        var value = Environment.GetEnvironmentVariable(LicensePolicy.FakeLicenseEnvironmentVariable);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
