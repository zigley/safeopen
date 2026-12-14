using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Licensing;
using SafeOpen.Core.Packaging;
using SafeOpen.Core.Paths;
using SafeOpen.Core.Time;

namespace SafeOpen.App.Licensing;

/// <summary>
/// Builds the process-wide <see cref="ILicenseService"/> (Store or fake).
/// </summary>
internal static class LicenseServices
{
    private static readonly object Gate = new();
    private static ILicenseService? _instance;

    public static ILicenseService Current
    {
        get
        {
            lock (Gate)
            {
                return _instance ??= CreateDefault();
            }
        }
    }

    /// <summary>Test hook to replace the process singleton.</summary>
    internal static void SetCurrent(ILicenseService? service)
    {
        lock (Gate)
        {
            _instance = service;
        }
    }

    public static ILicenseService CreateDefault(
        IRuntimeEnvironment? environment = null,
        IClock? clock = null,
        string? appDataDirectory = null)
    {
        environment ??= PackageEnvironment.Instance;
        clock ??= SystemClock.Instance;

        var dataDir = appDataDirectory
                      ?? System.IO.Path.Combine(
                          Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                          SafeOpenPaths.AppFolderName);
        var cachePath = System.IO.Path.Combine(dataDir, SafeOpenPaths.LicenseCacheFileName);
        ILicenseCache cache = new JsonLicenseCache(cachePath);

        var fakeMode = FakeLicenseEntitlementSource.ReadConfiguredMode();
        if (fakeMode is not null)
        {
            ILicenseEntitlementSource fake = new FakeLicenseEntitlementSource(fakeMode, clock);
            return new LicenseService(
                licensingRequired: environment.IsPackaged,
                source: fake,
                cache: cache,
                clock: clock,
                planOffers: _ => Task.FromResult(SubscriptionPlanCatalog.FallbackOffers(
                    StoreSubscriptionIds.MonthlySubscriptionStoreId,
                    StoreSubscriptionIds.YearlySubscriptionStoreId)));
        }

        var store = new StoreLicenseEntitlementSource(clock);
        return new LicenseService(
            licensingRequired: environment.IsPackaged,
            source: store,
            cache: cache,
            clock: clock,
            planOffers: ct => store.GetPlanOffersAsync(ct),
            purchase: (hwnd, storeId, ct) => store.RequestPurchaseAsync(hwnd, storeId, ct));
    }

    public static string FormatStatusLine(LicenseEvaluation evaluation, ILicenseService service)
    {
        var required = service.LicensingRequired ? "required" : "not-required";
        var source = service is LicenseService concrete ? concrete.SourceName : "unknown";
        var expires = evaluation.ExpirationUtc is null
            ? "n/a"
            : evaluation.ExpirationUtc.Value.ToString("u");

        return string.Join(
            Environment.NewLine,
            $"state:      {evaluation.State}",
            $"allows:     {evaluation.AllowsFeatures}",
            $"enforced:   {required}",
            $"source:     {source}",
            $"expires:    {expires}",
            $"sku:        {evaluation.SkuStoreId ?? "(none)"}",
            $"offline:    {evaluation.UsedOfflineCache}",
            $"summary:    {evaluation.Summary}",
            $"grace:      {LicensePolicy.OfflineGracePeriod.TotalHours:0}h cached Active/Trial",
            $"monthlyId:  {StoreSubscriptionIds.MonthlySubscriptionStoreId}",
            $"yearlyId:   {StoreSubscriptionIds.YearlySubscriptionStoreId}");
    }
}
