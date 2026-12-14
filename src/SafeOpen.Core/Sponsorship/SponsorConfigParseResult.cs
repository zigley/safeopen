namespace SafeOpen.Core.Sponsorship;

public sealed class SponsorConfigParseResult
{
    public required bool Success { get; init; }
    public SponsorRemoteConfig? Config { get; init; }
    public string? Error { get; init; }

    public static SponsorConfigParseResult Ok(SponsorRemoteConfig config) =>
        new()
        {
            Success = true,
            Config = config
        };

    public static SponsorConfigParseResult Fail(string error) =>
        new()
        {
            Success = false,
            Error = error
        };
}
