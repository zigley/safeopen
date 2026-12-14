namespace SafeOpen.Core.Sponsorship;

public sealed class SponsorRemoteConfig
{
    public string? DonateUrl { get; init; }
    public IReadOnlyList<SponsorSpot> Spots { get; init; } = Array.Empty<SponsorSpot>();
}
