using SafeOpen.Core.Licensing;

namespace SafeOpen.App.Licensing;

/// <summary>
/// Store IDs for SafeOpen subscription add-ons.
/// Replace placeholders after creating the add-ons in Partner Center.
/// </summary>
internal static class StoreSubscriptionIds
{
    /// <summary>
    /// PLACEHOLDER — paste the Partner Center monthly add-on Store ID here (and in
    /// packaging/StoreIdentity.placeholders.md). Not a real Store product until replaced.
    /// </summary>
    public const string MonthlySubscriptionStoreId = LicensePolicy.MonthlySubscriptionProductIdPlaceholder;

    /// <summary>
    /// PLACEHOLDER — paste the Partner Center yearly add-on Store ID here.
    /// </summary>
    public const string YearlySubscriptionStoreId = LicensePolicy.YearlySubscriptionProductIdPlaceholder;

    public static IReadOnlyList<string> AllSubscriptionStoreIds { get; } =
    [
        MonthlySubscriptionStoreId,
        YearlySubscriptionStoreId
    ];

    public static bool MatchesAnySubscription(string skuStoreId)
    {
        foreach (var id in AllSubscriptionStoreIds)
        {
            if (skuStoreId.StartsWith(id, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
