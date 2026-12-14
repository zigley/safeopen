namespace SafeOpen.Core.Licensing;

/// <summary>
/// Shared monthly/yearly plan labels used when Store catalog prices are unavailable.
/// </summary>
public static class SubscriptionPlanCatalog
{
    public static IReadOnlyList<SubscriptionPlanOffer> FallbackOffers(
        string? monthlyStoreId = null,
        string? yearlyStoreId = null) =>
    [
        new SubscriptionPlanOffer(
            StoreId: monthlyStoreId ?? LicensePolicy.MonthlySubscriptionProductIdPlaceholder,
            DisplayName: "Monthly",
            PriceLabel: LicensePolicy.MonthlyFallbackPriceLabel,
            IsYearly: false),
        new SubscriptionPlanOffer(
            StoreId: yearlyStoreId ?? LicensePolicy.YearlySubscriptionProductIdPlaceholder,
            DisplayName: "Yearly",
            PriceLabel: LicensePolicy.YearlyFallbackPriceLabel,
            IsYearly: true,
            SavingsNote: LicensePolicy.YearlySavingsNote)
    ];
}
