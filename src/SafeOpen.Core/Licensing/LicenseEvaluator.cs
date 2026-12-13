namespace SafeOpen.Core.Licensing;

/// <summary>
/// Pure decision logic: live entitlement + optional offline cache → access state.
/// </summary>
public static class LicenseEvaluator
{
    /// <summary>
    /// Evaluates whether scanning / opening / sorting may proceed.
    /// </summary>
    /// <param name="licensingRequired">False for unpackaged zip / local-dev builds.</param>
    /// <param name="live">Fresh entitlement from Store or fake provider (null if not queried).</param>
    /// <param name="cache">Last cached Active/Trial status, if any.</param>
    /// <param name="utcNow">Current time.</param>
    /// <param name="offlineGrace">Maximum age of <paramref name="cache"/> when live query fails.</param>
    public static LicenseEvaluation Evaluate(
        bool licensingRequired,
        LicenseEntitlement? live,
        CachedLicenseStatus? cache,
        DateTimeOffset utcNow,
        TimeSpan offlineGrace)
    {
        if (!licensingRequired)
        {
            return LicenseEvaluation.NotRequired(utcNow);
        }

        if (live is not null && live.QuerySucceeded)
        {
            if (live.IsActive && live.Kind is LicenseKind.Trial or LicenseKind.Subscription)
            {
                var state = live.Kind == LicenseKind.Trial
                    ? LicenseAccessState.Trial
                    : LicenseAccessState.Active;
                return new LicenseEvaluation(
                    State: state,
                    AllowsFeatures: true,
                    ExpirationUtc: live.ExpirationUtc,
                    SkuStoreId: live.SkuStoreId,
                    EvaluatedAtUtc: utcNow,
                    UsedOfflineCache: false,
                    Summary: state == LicenseAccessState.Trial
                        ? FormatActive("Trial", live.ExpirationUtc)
                        : FormatActive("Subscription", live.ExpirationUtc));
            }

            return new LicenseEvaluation(
                State: LicenseAccessState.Expired,
                AllowsFeatures: false,
                ExpirationUtc: live.ExpirationUtc,
                SkuStoreId: live.SkuStoreId,
                EvaluatedAtUtc: utcNow,
                UsedOfflineCache: false,
                Summary: "Subscription required — no active Store license.");
        }

        // Live query missing or failed: consider offline grace from cache.
        if (cache is not null
            && cache.Kind is LicenseKind.Trial or LicenseKind.Subscription
            && IsWithinGrace(cache.CachedAtUtc, utcNow, offlineGrace))
        {
            var remaining = offlineGrace - (utcNow - cache.CachedAtUtc);
            return new LicenseEvaluation(
                State: LicenseAccessState.OfflineGrace,
                AllowsFeatures: true,
                ExpirationUtc: cache.ExpirationUtc,
                SkuStoreId: cache.SkuStoreId,
                EvaluatedAtUtc: utcNow,
                UsedOfflineCache: true,
                Summary:
                $"Offline grace — using cached {cache.Kind} status "
                + $"(grace remaining ~{FormatDuration(remaining)}).");
        }

        var error = live?.ErrorMessage;
        var detail = string.IsNullOrWhiteSpace(error)
            ? "Store license could not be verified and no usable offline cache was found."
            : $"Store license could not be verified ({error}) and no usable offline cache was found.";

        return new LicenseEvaluation(
            State: LicenseAccessState.Expired,
            AllowsFeatures: false,
            ExpirationUtc: cache?.ExpirationUtc,
            SkuStoreId: cache?.SkuStoreId,
            EvaluatedAtUtc: utcNow,
            UsedOfflineCache: false,
            Summary: detail);
    }

    /// <summary>
    /// Returns a cache entry to persist when the live query reports an active entitlement.
    /// </summary>
    public static CachedLicenseStatus? ToCacheEntry(LicenseEntitlement live)
    {
        if (!live.QuerySucceeded
            || !live.IsActive
            || live.Kind is not (LicenseKind.Trial or LicenseKind.Subscription))
        {
            return null;
        }

        return new CachedLicenseStatus(
            Kind: live.Kind,
            ExpirationUtc: live.ExpirationUtc,
            SkuStoreId: live.SkuStoreId,
            CachedAtUtc: live.QueriedAtUtc);
    }

    /// <summary>
    /// True when a successful live query that reports inactive should clear the offline cache.
    /// </summary>
    public static bool ShouldClearCache(LicenseEntitlement live) =>
        live.QuerySucceeded
        && !(live.IsActive && live.Kind is LicenseKind.Trial or LicenseKind.Subscription);

    private static bool IsWithinGrace(DateTimeOffset cachedAtUtc, DateTimeOffset utcNow, TimeSpan grace)
    {
        if (grace <= TimeSpan.Zero)
        {
            return false;
        }

        var age = utcNow - cachedAtUtc;
        return age >= TimeSpan.Zero && age <= grace;
    }

    private static string FormatActive(string label, DateTimeOffset? expirationUtc) =>
        expirationUtc is null
            ? $"{label} active."
            : $"{label} active until {expirationUtc:u}.";

    private static string FormatDuration(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
        {
            value = TimeSpan.Zero;
        }

        if (value.TotalHours >= 24)
        {
            return $"{value.TotalHours:0}h";
        }

        if (value.TotalHours >= 1)
        {
            return $"{value.TotalHours:0.#}h";
        }

        return $"{Math.Max(1, (int)value.TotalMinutes)}m";
    }
}
