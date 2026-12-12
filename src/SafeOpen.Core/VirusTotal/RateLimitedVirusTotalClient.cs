using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Models;
using SafeOpen.Core.Watching;

namespace SafeOpen.Core.VirusTotal;

/// <summary>
/// Wraps an <see cref="IVirusTotalClient"/> so lookups queue behind a sliding-window rate limit.
/// Defender (and other work) stays outside this wrapper and can run immediately.
/// </summary>
public sealed class RateLimitedVirusTotalClient : IVirusTotalClient
{
    private readonly IVirusTotalClient _inner;
    private readonly SlidingWindowRateLimiter _limiter;

    public RateLimitedVirusTotalClient(IVirusTotalClient inner, SlidingWindowRateLimiter limiter)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _limiter = limiter ?? throw new ArgumentNullException(nameof(limiter));
    }

    public async Task<VirusTotalLookupResult> LookupHashAsync(
        string sha256,
        CancellationToken cancellationToken = default)
    {
        await _limiter.WaitTurnAsync(cancellationToken).ConfigureAwait(false);
        return await _inner.LookupHashAsync(sha256, cancellationToken).ConfigureAwait(false);
    }
}
