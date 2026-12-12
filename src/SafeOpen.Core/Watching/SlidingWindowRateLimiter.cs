using SafeOpen.Core.Abstractions;

namespace SafeOpen.Core.Watching;

/// <summary>
/// Queues callers so at most <see cref="MaxPerWindow"/> acquisitions occur per sliding window.
/// Never drops work — waiters block until a slot is free.
/// </summary>
public sealed class SlidingWindowRateLimiter
{
    private readonly int _maxPerWindow;
    private readonly TimeSpan _window;
    private readonly IClock _clock;
    private readonly Queue<DateTimeOffset> _timestamps = new();
    private readonly object _gate = new();

    public SlidingWindowRateLimiter(int maxPerWindow, TimeSpan window, IClock? clock = null)
    {
        if (maxPerWindow < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPerWindow), "Max per window must be at least 1.");
        }

        if (window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window), "Window must be positive.");
        }

        _maxPerWindow = maxPerWindow;
        _window = window;
        _clock = clock ?? Time.SystemClock.Instance;
    }

    /// <summary>VirusTotal free public API: 4 lookups per minute.</summary>
    public static SlidingWindowRateLimiter ForVirusTotalFreeTier(IClock? clock = null) =>
        new(maxPerWindow: 4, window: TimeSpan.FromMinutes(1), clock);

    public int MaxPerWindow => _maxPerWindow;

    public TimeSpan Window => _window;

    /// <summary>
    /// Waits until a rate-limit slot is available, then records the acquisition.
    /// </summary>
    public async Task WaitTurnAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            TimeSpan waitFor;
            lock (_gate)
            {
                var now = _clock.UtcNow;
                Prune(now);

                if (_timestamps.Count < _maxPerWindow)
                {
                    _timestamps.Enqueue(now);
                    return;
                }

                waitFor = _timestamps.Peek() + _window - now;
                if (waitFor < TimeSpan.FromMilliseconds(1))
                {
                    // Keep fake clocks and real timers moving forward; avoid a tight spin.
                    waitFor = TimeSpan.FromMilliseconds(1);
                }
            }

            await _clock.Delay(waitFor, cancellationToken).ConfigureAwait(false);
        }
    }

    private void Prune(DateTimeOffset now)
    {
        while (_timestamps.Count > 0 && now - _timestamps.Peek() >= _window)
        {
            _timestamps.Dequeue();
        }
    }
}
