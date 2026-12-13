using SafeOpen.Core.Licensing;

namespace SafeOpen.App.Licensing;

/// <summary>
/// Store IDs for the SafeOpen subscription add-on.
/// Replace <see cref="MonthlySubscriptionStoreId"/> after creating the add-on in Partner Center.
/// </summary>
internal static class StoreSubscriptionIds
{
    /// <summary>
    /// PLACEHOLDER — paste the Partner Center add-on Store ID here (and in
    /// packaging/StoreIdentity.placeholders.md). Not a real Store product until replaced.
    /// </summary>
    public const string MonthlySubscriptionStoreId = LicensePolicy.SubscriptionProductIdPlaceholder;
}
