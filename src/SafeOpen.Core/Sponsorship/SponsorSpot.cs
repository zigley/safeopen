namespace SafeOpen.Core.Sponsorship;

public sealed class SponsorSpot
{
    public string Text { get; init; } = "";
    public string? ImageUrl { get; init; }
    public string LinkUrl { get; init; } = "";
    public string Label { get; init; } = "Sponsored";
}
