namespace SafeOpen.Core.Licensing;

/// <summary>
/// A Store subscription plan shown on the Subscribe screen.
/// </summary>
public sealed record SubscriptionPlanOffer(
    string StoreId,
    string DisplayName,
    string PriceLabel,
    bool IsYearly,
    string? SavingsNote = null);
