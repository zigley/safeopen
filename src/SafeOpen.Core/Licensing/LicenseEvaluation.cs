namespace SafeOpen.Core.Licensing;

/// <summary>
/// Result of <see cref="LicenseEvaluator"/>: whether gated features may run, and why.
/// </summary>
public sealed record LicenseEvaluation(
    LicenseAccessState State,
    bool AllowsFeatures,
    DateTimeOffset? ExpirationUtc,
    string? SkuStoreId,
    DateTimeOffset EvaluatedAtUtc,
    bool UsedOfflineCache,
    string Summary)
{
    public static LicenseEvaluation NotRequired(DateTimeOffset evaluatedAtUtc) =>
        new(
            State: LicenseAccessState.NotRequired,
            AllowsFeatures: true,
            ExpirationUtc: null,
            SkuStoreId: null,
            EvaluatedAtUtc: evaluatedAtUtc,
            UsedOfflineCache: false,
            Summary: "Unpackaged build — subscription gate is not enforced.");
}
