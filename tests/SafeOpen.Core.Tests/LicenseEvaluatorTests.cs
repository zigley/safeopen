using SafeOpen.Core.Licensing;
using SafeOpen.Core.Tests.Fakes;

namespace SafeOpen.Core.Tests;

public sealed class LicenseEvaluatorTests
{
    private static readonly TimeSpan Grace = TimeSpan.FromHours(72);

    [Fact]
    public void Unpackaged_is_not_required_and_allows_features()
    {
        var clock = new FakeClock();
        var result = LicenseEvaluator.Evaluate(
            licensingRequired: false,
            live: null,
            cache: null,
            utcNow: clock.UtcNow,
            offlineGrace: Grace);

        Assert.Equal(LicenseAccessState.NotRequired, result.State);
        Assert.True(result.AllowsFeatures);
        Assert.False(result.UsedOfflineCache);
    }

    [Fact]
    public void Active_subscription_allows_features_and_is_cacheable()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var live = new LicenseEntitlement(
            Kind: LicenseKind.Subscription,
            IsActive: true,
            ExpirationUtc: now.AddDays(30),
            SkuStoreId: "store-id.sku",
            QueriedAtUtc: now,
            QuerySucceeded: true);

        var result = LicenseEvaluator.Evaluate(true, live, cache: null, now, Grace);

        Assert.Equal(LicenseAccessState.Active, result.State);
        Assert.True(result.AllowsFeatures);
        var cache = LicenseEvaluator.ToCacheEntry(live);
        Assert.NotNull(cache);
        Assert.Equal(LicenseKind.Subscription, cache!.Kind);
        Assert.False(LicenseEvaluator.ShouldClearCache(live));
    }

    [Fact]
    public void Active_trial_allows_features()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var live = new LicenseEntitlement(
            Kind: LicenseKind.Trial,
            IsActive: true,
            ExpirationUtc: now.AddDays(7),
            SkuStoreId: "store-id.trial",
            QueriedAtUtc: now,
            QuerySucceeded: true);

        var result = LicenseEvaluator.Evaluate(true, live, null, now, Grace);

        Assert.Equal(LicenseAccessState.Trial, result.State);
        Assert.True(result.AllowsFeatures);
    }

    [Fact]
    public void Expired_live_status_denies_and_clears_cache()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var live = LicenseEntitlement.None(now);
        var staleCache = new CachedLicenseStatus(
            LicenseKind.Subscription,
            ExpirationUtc: now.AddDays(-1),
            SkuStoreId: "old",
            CachedAtUtc: now.AddHours(-1));

        var result = LicenseEvaluator.Evaluate(true, live, staleCache, now, Grace);

        Assert.Equal(LicenseAccessState.Expired, result.State);
        Assert.False(result.AllowsFeatures);
        Assert.True(LicenseEvaluator.ShouldClearCache(live));
        Assert.Null(LicenseEvaluator.ToCacheEntry(live));
    }

    [Fact]
    public void Offline_with_fresh_cache_uses_grace()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var live = LicenseEntitlement.Failed(now, "network down");
        var cache = new CachedLicenseStatus(
            LicenseKind.Trial,
            ExpirationUtc: now.AddDays(3),
            SkuStoreId: "trial-sku",
            CachedAtUtc: now.AddHours(-24));

        var result = LicenseEvaluator.Evaluate(true, live, cache, now, Grace);

        Assert.Equal(LicenseAccessState.OfflineGrace, result.State);
        Assert.True(result.AllowsFeatures);
        Assert.True(result.UsedOfflineCache);
    }

    [Fact]
    public void Offline_with_stale_cache_denies()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var live = LicenseEntitlement.Failed(now, "network down");
        var cache = new CachedLicenseStatus(
            LicenseKind.Subscription,
            ExpirationUtc: now.AddDays(10),
            SkuStoreId: "sku",
            CachedAtUtc: now.AddHours(-73));

        var result = LicenseEvaluator.Evaluate(true, live, cache, now, Grace);

        Assert.Equal(LicenseAccessState.Expired, result.State);
        Assert.False(result.AllowsFeatures);
        Assert.False(result.UsedOfflineCache);
    }

    [Fact]
    public void Offline_without_cache_denies()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var live = LicenseEntitlement.Failed(now, "Store unavailable");

        var result = LicenseEvaluator.Evaluate(true, live, null, now, Grace);

        Assert.Equal(LicenseAccessState.Expired, result.State);
        Assert.False(result.AllowsFeatures);
        Assert.Contains("Store unavailable", result.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Grace_boundary_at_exactly_72_hours_still_allows()
    {
        var cachedAt = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var now = cachedAt + Grace;
        var live = LicenseEntitlement.Failed(now, "offline");
        var cache = new CachedLicenseStatus(
            LicenseKind.Subscription,
            ExpirationUtc: now.AddDays(5),
            SkuStoreId: "sku",
            CachedAtUtc: cachedAt);

        var result = LicenseEvaluator.Evaluate(true, live, cache, now, Grace);

        Assert.Equal(LicenseAccessState.OfflineGrace, result.State);
        Assert.True(result.AllowsFeatures);
    }

    [Fact]
    public void Inactive_kind_none_with_is_active_false_is_expired()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var live = new LicenseEntitlement(
            Kind: LicenseKind.Subscription,
            IsActive: false,
            ExpirationUtc: now.AddDays(-1),
            SkuStoreId: "sku",
            QueriedAtUtc: now,
            QuerySucceeded: true);

        var result = LicenseEvaluator.Evaluate(true, live, null, now, Grace);

        Assert.Equal(LicenseAccessState.Expired, result.State);
        Assert.False(result.AllowsFeatures);
    }
}
