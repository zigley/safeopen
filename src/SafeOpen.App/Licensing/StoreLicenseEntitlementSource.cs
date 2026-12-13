using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Licensing;
using Windows.Services.Store;

namespace SafeOpen.App.Licensing;

/// <summary>
/// Reads subscription add-on status via <see cref="StoreContext.GetAppLicenseAsync"/>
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
    private readonly string _subscriptionStoreId;
    private readonly Func<StoreContext> _contextFactory;

    public StoreLicenseEntitlementSource(
        IClock clock,
        string? subscriptionStoreId = null,
        Func<StoreContext>? contextFactory = null)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _subscriptionStoreId = string.IsNullOrWhiteSpace(subscriptionStoreId)
            ? StoreSubscriptionIds.MonthlySubscriptionStoreId
            : subscriptionStoreId;
        _contextFactory = contextFactory ?? StoreContext.GetDefault;
    }

    public string SourceName => "StoreContext";

    public async Task<LicenseEntitlement> GetEntitlementAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = _clock.UtcNow;

        if (_subscriptionStoreId.StartsWith("PLACEHOLDER_", StringComparison.Ordinal))
        {
            // No real Partner Center add-on yet — treat as no entitlement (not a Store error)
            // so developers see the Subscribe gate without a confusing ExtendedError.
            return LicenseEntitlement.None(now);
        }

        try
        {
            var context = _contextFactory();
            var appLicense = await context.GetAppLicenseAsync().AsTask(cancellationToken)
                .ConfigureAwait(false);

            foreach (var pair in appLicense.AddOnLicenses)
            {
                var license = pair.Value;
                if (!license.SkuStoreId.StartsWith(_subscriptionStoreId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!license.IsActive)
                {
                    return new LicenseEntitlement(
                        Kind: LicenseKind.None,
                        IsActive: false,
                        ExpirationUtc: ToUtc(license.ExpirationDate),
                        SkuStoreId: license.SkuStoreId,
                        QueriedAtUtc: now,
                        QuerySucceeded: true);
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

            return LicenseEntitlement.None(now);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return LicenseEntitlement.Failed(now, ex.Message);
        }
    }

    public async Task<LicensePurchaseResult> RequestPurchaseAsync(
        IntPtr ownerWindowHandle,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_subscriptionStoreId.StartsWith("PLACEHOLDER_", StringComparison.Ordinal))
        {
            return new LicensePurchaseResult(
                Succeeded: false,
                AlreadyOwned: false,
                CancelledByUser: false,
                Message:
                "Subscription Store ID is still a PLACEHOLDER. Create the add-on in Partner Center "
                + "and paste the Store ID into StoreSubscriptionIds / StoreIdentity.placeholders.md.");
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

            var result = await context.RequestPurchaseAsync(_subscriptionStoreId)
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
                if (!string.Equals(product.StoreId, _subscriptionStoreId, StringComparison.OrdinalIgnoreCase)
                    && !skuStoreId.StartsWith(product.StoreId, StringComparison.OrdinalIgnoreCase))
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
                    return sku.IsTrial ? LicenseKind.Trial : LicenseKind.Subscription;                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Classification is best-effort; an active license still unlocks features.
        }

        return LicenseKind.Subscription;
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
