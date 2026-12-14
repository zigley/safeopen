using System.Text.Json;
using SafeOpen.Core.Abstractions;

namespace SafeOpen.Core.Licensing;

/// <summary>
/// Combines entitlement source + cache + evaluator. Purchase is optional (Store-backed only).
/// </summary>
public sealed class LicenseService : ILicenseService
{
    private readonly bool _licensingRequired;
    private readonly ILicenseEntitlementSource _source;
    private readonly ILicenseCache _cache;
    private readonly IClock _clock;
    private readonly TimeSpan _offlineGrace;
    private readonly Func<CancellationToken, Task<IReadOnlyList<SubscriptionPlanOffer>>>? _planOffers;
    private readonly Func<IntPtr, string, CancellationToken, Task<LicensePurchaseResult>>? _purchase;

    public LicenseService(
        bool licensingRequired,
        ILicenseEntitlementSource source,
        ILicenseCache cache,
        IClock clock,
        TimeSpan? offlineGrace = null,
        Func<CancellationToken, Task<IReadOnlyList<SubscriptionPlanOffer>>>? planOffers = null,
        Func<IntPtr, string, CancellationToken, Task<LicensePurchaseResult>>? purchase = null)
    {
        _licensingRequired = licensingRequired;
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _offlineGrace = offlineGrace ?? LicensePolicy.OfflineGracePeriod;
        _planOffers = planOffers;
        _purchase = purchase;
    }

    public bool LicensingRequired => _licensingRequired;

    public string SourceName => _source.SourceName;

    public async Task<LicenseEvaluation> EvaluateAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        if (!_licensingRequired)
        {
            return LicenseEvaluation.NotRequired(now);
        }

        var cache = await _cache.ReadAsync(cancellationToken).ConfigureAwait(false);
        LicenseEntitlement live;
        try
        {
            live = await _source.GetEntitlementAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            live = LicenseEntitlement.Failed(now, ex.Message);
        }

        var evaluation = LicenseEvaluator.Evaluate(
            licensingRequired: true,
            live,
            cache,
            now,
            _offlineGrace);

        // Cache persistence is best-effort. A lock conflict or disk error must not
        // discard an already-confirmed Active/Trial evaluation (watcher + UI can race).
        if (live.QuerySucceeded)
        {
            try
            {
                var toCache = LicenseEvaluator.ToCacheEntry(live);
                if (toCache is not null)
                {
                    await _cache.WriteAsync(toCache, cancellationToken).ConfigureAwait(false);
                }
                else if (LicenseEvaluator.ShouldClearCache(live))
                {
                    await _cache.ClearAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // Keep evaluation; offline grace may be weaker until the next successful write.
            }
            catch (Exception ex) when (ex is not OperationCanceledException and not ObjectDisposedException)
            {
                // Defensive: never let cache plumbing fail a successful Store entitlement.
            }
        }

        return evaluation;
    }

    public Task<IReadOnlyList<SubscriptionPlanOffer>> GetPlanOffersAsync(
        CancellationToken cancellationToken = default)
    {
        if (_planOffers is not null)
        {
            return _planOffers(cancellationToken);
        }

        return Task.FromResult(SubscriptionPlanCatalog.FallbackOffers());
    }

    public Task<LicensePurchaseResult> RequestPurchaseAsync(
        IntPtr ownerWindowHandle,
        string subscriptionStoreId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subscriptionStoreId);

        if (_purchase is null)
        {
            return Task.FromResult(new LicensePurchaseResult(
                Succeeded: false,
                AlreadyOwned: false,
                CancelledByUser: false,
                Message: "Purchase is not available from this license source."));
        }

        return _purchase(ownerWindowHandle, subscriptionStoreId, cancellationToken);
    }
}
