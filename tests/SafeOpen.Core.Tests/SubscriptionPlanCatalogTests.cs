using SafeOpen.Core.Licensing;

namespace SafeOpen.Core.Tests;

public sealed class SubscriptionPlanCatalogTests
{
    [Fact]
    public void FallbackOffers_include_monthly_and_yearly_with_savings()
    {
        var offers = SubscriptionPlanCatalog.FallbackOffers();

        Assert.Equal(2, offers.Count);
        var monthly = Assert.Single(offers, o => !o.IsYearly);
        var yearly = Assert.Single(offers, o => o.IsYearly);

        Assert.Equal(LicensePolicy.MonthlySubscriptionProductIdPlaceholder, monthly.StoreId);
        Assert.Equal(LicensePolicy.MonthlyFallbackPriceLabel, monthly.PriceLabel);
        Assert.Equal(LicensePolicy.YearlySubscriptionProductIdPlaceholder, yearly.StoreId);
        Assert.Equal(LicensePolicy.YearlyFallbackPriceLabel, yearly.PriceLabel);
        Assert.Equal(LicensePolicy.YearlySavingsNote, yearly.SavingsNote);
    }

    [Fact]
    public void IsPlaceholderStoreId_detects_placeholders()
    {
        Assert.True(LicensePolicy.IsPlaceholderStoreId("PLACEHOLDER_SAFEOPEN_SUB_MONTHLY"));
        Assert.True(LicensePolicy.IsPlaceholderStoreId("PLACEHOLDER_SAFEOPEN_SUB_YEARLY"));
        Assert.False(LicensePolicy.IsPlaceholderStoreId("9NBLGGH4R315"));
        Assert.False(LicensePolicy.IsPlaceholderStoreId(null));
    }
}
