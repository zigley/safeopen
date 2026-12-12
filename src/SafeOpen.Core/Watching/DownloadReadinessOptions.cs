namespace SafeOpen.Core.Watching;

/// <summary>
/// Debounce / size-stability policy for waiting until a download finished writing.
/// </summary>
public sealed class DownloadReadinessOptions
{
    public static DownloadReadinessOptions Default { get; } = new();

    /// <summary>Initial quiet period after a Created/Renamed event.</summary>
    public TimeSpan Debounce { get; init; } = TimeSpan.FromMilliseconds(750);

    /// <summary>How long the size must stay unchanged while exclusively readable.</summary>
    public TimeSpan SizeStableWindow { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>Delay between exclusive-open / size probes.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Give up waiting after this duration.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(10);
}
