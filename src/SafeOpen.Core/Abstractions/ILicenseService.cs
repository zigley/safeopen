using SafeOpen.Core.Licensing;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Evaluates whether gated SafeOpen features may run, and can refresh or purchase.
/// </summary>
public interface ILicenseService
{
    /// <summary>True when packaged Store builds enforce the subscription gate.</summary>
    bool LicensingRequired { get; }

    /// <summary>Evaluate current access (live query + offline cache).</summary>
    Task<LicenseEvaluation> EvaluateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists monthly/yearly plan offers (Store prices when available, else fallbacks).
    /// </summary>
    Task<IReadOnlyList<SubscriptionPlanOffer>> GetPlanOffersAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Request purchase / trial acquisition for a specific subscription add-on Store ID.
    /// Desktop hosts must initialize StoreContext with the owner HWND first.
    /// </summary>
    /// <param name="ownerWindowHandle">HWND for modal Store UI (WinForms Handle).</param>
    /// <param name="subscriptionStoreId">Monthly or yearly add-on Store ID.</param>
    Task<LicensePurchaseResult> RequestPurchaseAsync(
        IntPtr ownerWindowHandle,
        string subscriptionStoreId,
        CancellationToken cancellationToken = default);
}

/// <summary>Outcome of a Store purchase / restore attempt.</summary>
public sealed record LicensePurchaseResult(
    bool Succeeded,
    bool AlreadyOwned,
    bool CancelledByUser,
    string Message);
