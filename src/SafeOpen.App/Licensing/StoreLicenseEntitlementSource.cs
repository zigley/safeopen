using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Licensing;
using Windows.Services.Store;

namespace SafeOpen.App.Licensing;

/// <summary>
/// Reads monthly/yearly subscription add-on status via <see cref="StoreContext.GetAppLicenseAsync"/>
/// and optionally classifies trial vs paid using associated durable product SKUs.
/// </summary>
/// <remarks>
/// Docs:
/// https://learn.microsoft.com/en-us/windows/uwp/monetize/enable-subscription-add-ons-for-your-app
/// https://learn.microsoft.com/en-us/uwp/api/windows.services.store.storecontext.getapplicenseasync
/// </remarks>
internal sealed class StoreLicenseEntitlementSource : ILicenseEntitlementSource
{
    private readonly IClock _clock;
    private readonly IReadOnlyList<string> _subscriptionStoreIds;
    private readonly Func<StoreContext> _contextFactory;

    public StoreLicenseEntitlementSource(
        IClock clock,
        IReadOnlyList<string>? subscriptionStoreIds = null,
        Func<StoreContext>? contextFactory = null)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _subscriptionStoreIds = subscriptionStoreIds ?? StoreSubscriptionIds.AllSubscriptionStoreIds;
        _contextFactory = contextFactory ?? StoreContext.GetDefault;
    }

    public string SourceName => "StoreContext";

    public async Task<LicenseEntitlement> GetEntitlementAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;

        if (_subscriptionStoreIds.All(LicensePolicy.IsPlaceholderStoreId))
        {
            // No real Partner Center add-ons yet — treat as no entitlement (not a Store error)
            // so developers see the Subscribe gate without a confusing ExtendedError.
            return LicenseEntitlement.None(now);
        }

        try
        {
            var context = _contextFactory();
            var appLicense = await context.GetAppLicenseAsync().AsTask(cancellationToken)
                .ConfigureAwait(false);

            LicenseEntitlement? inactiveMatch = null;

            foreach (var pair in appLicense.AddOnLicenses)
            {
                var license = pair.Value;
                if (!MatchesConfiguredAddOn(license.SkuStoreId))
                {
                    continue;
                }

                if (!license.IsActive)
                {
                    inactiveMatch ??= new LicenseEntitlement(
                        Kind: LicenseKind.None,
                        IsActive: false,
                        ExpirationUtc: ToUtc(license.ExpirationDate),
                        SkuStoreId: license.SkuStoreId,
                        QueriedAtUtc: now,
                        QuerySucceeded: true);
                    continue;
                }

                var kind = await ClassifyKindAsync(context, license.SkuStoreId, cancellationToken)
                    .ConfigureAwait(false);

                return new LicenseEntitlement(
                    Kind: kind,
                    IsActive: true,
                    ExpirationUtc: ToUtc(license.ExpirationDate),
                    SkuStoreId: license.SkuStoreId,
                    QueriedAtUtc: now,
                    QuerySucceeded: true);
            }

            return inactiveMatch ?? LicenseEntitlement.None(now);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return LicenseEntitlement.Failed(now, ex.Message);
        }
    }

    public async Task<IReadOnlyList<SubscriptionPlanOffer>> GetPlanOffersAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var fallback = SubscriptionPlanCatalog.FallbackOffers(
            StoreSubscriptionIds.MonthlySubscriptionStoreId,
            StoreSubscriptionIds.YearlySubscriptionStoreId);

        if (_subscriptionStoreIds.All(LicensePolicy.IsPlaceholderStoreId))
        {
            return fallback;
        }

        try
        {
            var context = _contextFactory();
            var query = await context.GetAssociatedStoreProductsAsync(new[] { "Durable" })
                .AsTask(cancellationToken)
                .ConfigureAwait(false);

            if (query.ExtendedError is not null || query.Products is null || query.Products.Count == 0)
            {
                return fallback;
            }

            var offers = new List<SubscriptionPlanOffer>(fallback.Count);
            foreach (var plan in fallback)
            {
                var price = FindFormattedPrice(query.Products, plan.StoreId);
                offers.Add(plan with
                {
                    PriceLabel = string.IsNullOrWhiteSpace(price) ? plan.PriceLabel : price!
                });
            }

            return offers;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return fallback;
        }
    }

    public async Task<LicensePurchaseResult> RequestPurchaseAsync(
        IntPtr ownerWindowHandle,
        string subscriptionStoreId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(subscriptionStoreId);

        if (LicensePolicy.IsPlaceholderStoreId(subscriptionStoreId))
        {
            return new LicensePurchaseResult(
                Succeeded: false,
                AlreadyOwned: false,
                CancelledByUser: false,
                Message:
                "Subscription Store ID is still a PLACEHOLDER. Create the monthly and yearly add-ons in Partner Center "
                + "and paste the Store IDs into StoreSubscriptionIds / StoreIdentity.placeholders.md.");
        }

        if (!_subscriptionStoreIds.Any(id =>
                string.Equals(id, subscriptionStoreId, StringComparison.OrdinalIgnoreCase)))
        {
            return new LicensePurchaseResult(
                Succeeded: false,
                AlreadyOwned: false,
                CancelledByUser: false,
                Message: $"Unknown subscription Store ID: {subscriptionStoreId}");
        }

        if (ownerWindowHandle == IntPtr.Zero)
        {
            return new LicensePurchaseResult(
                Succeeded: false,
                AlreadyOwned: false,
                CancelledByUser: false,
                Message: "A window handle is required for Store purchase UI (InitializeWithWindow).");
        }

        try
        {
            var context = _contextFactory();
            // Desktop Bridge / WinForms: associate modal Store dialogs with this HWND.
            // https://learn.microsoft.com/en-us/windows/uwp/monetize/in-app-purchases-and-trials#using-the-storecontext-class-with-the-desktop-bridge
            // https://learn.microsoft.com/en-us/windows/apps/develop/ui/display-ui-objects
            WinRT.Interop.InitializeWithWindow.Initialize(context, ownerWindowHandle);

            var result = await context.RequestPurchaseAsync(subscriptionStoreId)
                .AsTask(cancellationToken)
                .ConfigureAwait(false);

            return result.Status switch
            {
                StorePurchaseStatus.Succeeded => new LicensePurchaseResult(
                    Succeeded: true,
                    AlreadyOwned: false,
                    CancelledByUser: false,
                    Message: "Purchase succeeded."),
                StorePurchaseStatus.AlreadyPurchased => new LicensePurchaseResult(
                    Succeeded: true,
                    AlreadyOwned: true,
                    CancelledByUser: false,
                    Message: "Subscription already owned."),
                StorePurchaseStatus.NotPurchased => new LicensePurchaseResult(
                    Succeeded: false,
                    AlreadyOwned: false,
                    CancelledByUser: true,
                    Message: "Purchase was cancelled or not completed."),
                StorePurchaseStatus.NetworkError => new LicensePurchaseResult(
                    Succeeded: false,
                    AlreadyOwned: false,
                    CancelledByUser: false,
                    Message: FormatPurchaseError("Network error", result.ExtendedError)),
                StorePurchaseStatus.ServerError => new LicensePurchaseResult(
                    Succeeded: false,
                    AlreadyOwned: false,
                    CancelledByUser: false,
                    Message: FormatPurchaseError("Server error", result.ExtendedError)),
                _ => new LicensePurchaseResult(
                    Succeeded: false,
                    AlreadyOwned: false,
                    CancelledByUser: false,
                    Message: FormatPurchaseError(result.Status.ToString(), result.ExtendedError))
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new LicensePurchaseResult(
                Succeeded: false,
                AlreadyOwned: false,
                CancelledByUser: false,
                Message: ex.Message);
        }
    }

    private bool MatchesConfiguredAddOn(string skuStoreId) =>
        _subscriptionStoreIds.Any(id =>
            !LicensePolicy.IsPlaceholderStoreId(id)
            && skuStoreId.StartsWith(id, StringComparison.OrdinalIgnoreCase));

    private async Task<LicenseKind> ClassifyKindAsync(
        StoreContext context,
        string skuStoreId,
        CancellationToken cancellationToken)
    {
        try
        {
            // Subscription add-ons are Durable products.
            // https://learn.microsoft.com/en-us/windows/uwp/monetize/enable-subscription-add-ons-for-your-app
            var query = await context.GetAssociatedStoreProductsAsync(new[] { "Durable" })
                .AsTask(cancellationToken)
                .ConfigureAwait(false);

            if (query.ExtendedError is not null || query.Products is null)
            {
                return LicenseKind.Subscription;
            }

            foreach (var item in query.Products)
            {
                var product = item.Value;
                if (!_subscriptionStoreIds.Any(id =>
                        string.Equals(product.StoreId, id, StringComparison.OrdinalIgnoreCase)
                        || skuStoreId.StartsWith(product.StoreId, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                foreach (var sku in product.Skus)
                {
                    if (!skuStoreId.StartsWith(sku.StoreId, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(sku.StoreId, skuStoreId, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    // StoreSku.IsTrial identifies the free-trial SKU when present.
                    return sku.IsTrial ? LicenseKind.Trial : LicenseKind.Subscription;
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Classification is best-effort; an active license still unlocks features.
        }

        return LicenseKind.Subscription;
    }

    private static string? FindFormattedPrice(
        IReadOnlyDictionary<string, StoreProduct> products,
        string storeId)
    {
        foreach (var item in products)
        {
            var product = item.Value;
            if (!string.Equals(product.StoreId, storeId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var price = product.Price?.FormattedPrice;
            return string.IsNullOrWhiteSpace(price) ? null : price.Trim();
        }

        return null;
    }

    private static DateTimeOffset? ToUtc(DateTimeOffset value)
    {
        // StoreLicense.ExpirationDate uses DateTimeOffset; treat default as unknown.
        if (value == default)
        {
            return null;
        }

        return value.ToUniversalTime();
    }

    private static string FormatPurchaseError(string status, Exception? extended) =>
        extended is null ? status : $"{status}: {extended.Message}";
}
