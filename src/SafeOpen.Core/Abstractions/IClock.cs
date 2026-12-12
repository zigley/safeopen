namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Time source for readiness polling and rate limiting (fakeable in tests).
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }

    Task Delay(TimeSpan delay, CancellationToken cancellationToken = default);
}
