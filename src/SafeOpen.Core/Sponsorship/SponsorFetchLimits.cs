namespace SafeOpen.Core.Sponsorship;

public static class SponsorFetchLimits
{
    public static readonly TimeSpan JsonTimeout = TimeSpan.FromSeconds(5);
    public const int MaxJsonBytes = 256 * 1024;
    public const int MaxImageBytes = 1 * 1024 * 1024;

    public const string DefaultRemoteUrl =
        "https://raw.githubusercontent.com/zigley/safeopen/main/sponsor/spot.json";
}
