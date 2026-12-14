using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Licensing;
using SafeOpen.Core.Tests.Fakes;

namespace SafeOpen.Core.Tests;

public sealed class LicenseServiceTests
{
    [Fact]
    public async Task Evaluate_writes_cache_on_active_and_clears_on_expired()
    {
        var clock = new FakeClock();
        var cache = new MemoryLicenseCache();
        var source = new ScriptedEntitlementSource();
        var service = new LicenseService(
            licensingRequired: true,
            source,
            cache,
            clock,
            offlineGrace: TimeSpan.FromHours(72));

        source.Next = new LicenseEntitlement(
            LicenseKind.Subscription,
            IsActive: true,
            ExpirationUtc: clock.UtcNow.AddDays(30),
            SkuStoreId: "sku",
            QueriedAtUtc: clock.UtcNow,
            QuerySucceeded: true);

        var active = await service.EvaluateAsync();
        Assert.Equal(LicenseAccessState.Active, active.State);
        Assert.NotNull(await cache.ReadAsync());

        source.Next = LicenseEntitlement.None(clock.UtcNow);
        var expired = await service.EvaluateAsync();
        Assert.Equal(LicenseAccessState.Expired, expired.State);
        Assert.Null(await cache.ReadAsync());
    }

    [Fact]
    public async Task Evaluate_uses_offline_grace_when_source_throws()
    {
        var clock = new FakeClock();
        var cache = new MemoryLicenseCache();
        await cache.WriteAsync(new CachedLicenseStatus(
            LicenseKind.Trial,
            ExpirationUtc: clock.UtcNow.AddDays(5),
            SkuStoreId: "trial",
            CachedAtUtc: clock.UtcNow));

        var source = new ScriptedEntitlementSource { ThrowOnGet = true };
        var service = new LicenseService(true, source, cache, clock);

        var result = await service.EvaluateAsync();
        Assert.Equal(LicenseAccessState.OfflineGrace, result.State);
        Assert.True(result.AllowsFeatures);
    }

    [Fact]
    public async Task Evaluate_returns_active_even_when_cache_write_throws()
    {
        var clock = new FakeClock();
        var cache = new ThrowingLicenseCache();
        var source = new ScriptedEntitlementSource
        {
            Next = new LicenseEntitlement(
                LicenseKind.Subscription,
                IsActive: true,
                ExpirationUtc: clock.UtcNow.AddDays(30),
                SkuStoreId: "sku",
                QueriedAtUtc: clock.UtcNow,
                QuerySucceeded: true)
        };
        var service = new LicenseService(true, source, cache, clock);

        var result = await service.EvaluateAsync();
        Assert.Equal(LicenseAccessState.Active, result.State);
        Assert.True(result.AllowsFeatures);
    }

    [Fact]
    public async Task GetPlanOffers_uses_injected_catalog_and_purchase_passes_store_id()
    {
        var clock = new FakeClock();
        var cache = new MemoryLicenseCache();
        var source = new ScriptedEntitlementSource
        {
            Next = LicenseEntitlement.None(clock.UtcNow)
        };

        string? purchasedId = null;
        var offers = SubscriptionPlanCatalog.FallbackOffers("monthly-id", "yearly-id");
        var service = new LicenseService(
            licensingRequired: true,
            source,
            cache,
            clock,
            planOffers: _ => Task.FromResult(offers),
            purchase: (_, storeId, _) =>
            {
                purchasedId = storeId;
                return Task.FromResult(new LicensePurchaseResult(true, false, false, "ok"));
            });

        var loaded = await service.GetPlanOffersAsync();
        Assert.Equal(2, loaded.Count);
        Assert.Contains(loaded, o => o.StoreId == "yearly-id" && o.IsYearly);

        var purchase = await service.RequestPurchaseAsync(new IntPtr(1), "yearly-id");
        Assert.True(purchase.Succeeded);
        Assert.Equal("yearly-id", purchasedId);
    }

    [Fact]
    public async Task JsonLicenseCache_round_trips()
    {
        var path = Path.Combine(Path.GetTempPath(), "SafeOpenTests", Guid.NewGuid().ToString("N"), "license-cache.json");
        try
        {
            var cache = new JsonLicenseCache(path);
            var status = new CachedLicenseStatus(
                LicenseKind.Subscription,
                ExpirationUtc: new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero),
                SkuStoreId: "abc",
                CachedAtUtc: new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

            await cache.WriteAsync(status);
            var read = await cache.ReadAsync();
            Assert.Equal(status, read);

            await cache.ClearAsync();
            Assert.Null(await cache.ReadAsync());
        }
        finally
        {
            var dir = Path.GetDirectoryName(path);
            if (dir is not null && Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    private sealed class MemoryLicenseCache : ILicenseCache
    {
        private CachedLicenseStatus? _status;

        public Task<CachedLicenseStatus?> ReadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_status);

        public Task WriteAsync(CachedLicenseStatus status, CancellationToken cancellationToken = default)
        {
            _status = status;
            return Task.CompletedTask;
        }

        public Task ClearAsync(CancellationToken cancellationToken = default)
        {
            _status = null;
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingLicenseCache : ILicenseCache
    {
        public Task<CachedLicenseStatus?> ReadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CachedLicenseStatus?>(null);

        public Task WriteAsync(CachedLicenseStatus status, CancellationToken cancellationToken = default) =>
            throw new IOException("simulated lock conflict");

        public Task ClearAsync(CancellationToken cancellationToken = default) =>
            throw new IOException("simulated lock conflict");
    }

    private sealed class ScriptedEntitlementSource : ILicenseEntitlementSource
    {
        public string SourceName => "Scripted";
        public LicenseEntitlement? Next { get; set; }
        public bool ThrowOnGet { get; set; }

        public Task<LicenseEntitlement> GetEntitlementAsync(CancellationToken cancellationToken = default)
        {
            if (ThrowOnGet)
            {
                throw new InvalidOperationException("simulated failure");
            }

            return Task.FromResult(Next ?? LicenseEntitlement.None(DateTimeOffset.UtcNow));
        }
    }
}
