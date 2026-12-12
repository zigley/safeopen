using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Models;
using SafeOpen.Core.Tests.Fakes;
using SafeOpen.Core.VirusTotal;
using SafeOpen.Core.Watching;

namespace SafeOpen.Core.Tests;

public sealed class RateLimitedVirusTotalClientTests
{
    [Fact]
    public async Task Lookup_waits_for_rate_limit_before_calling_inner()
    {
        var clock = new FakeClock();
        var limiter = new SlidingWindowRateLimiter(1, TimeSpan.FromSeconds(5), clock);
        var inner = new RecordingVtClient();
        var client = new RateLimitedVirusTotalClient(inner, limiter);

        await client.LookupHashAsync(ValidHash);

        var second = client.LookupHashAsync(ValidHash);
        await Task.Delay(50);
        Assert.Equal(1, inner.CallCount);
        Assert.False(second.IsCompleted);

        var advanced = TimeSpan.Zero;
        while (!second.IsCompleted && advanced < TimeSpan.FromSeconds(30))
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            advanced += TimeSpan.FromSeconds(1);
            await Task.Delay(10);
        }

        Assert.True(second.IsCompletedSuccessfully);
        Assert.Equal(2, inner.CallCount);
    }

    private const string ValidHash =
        "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private sealed class RecordingVtClient : IVirusTotalClient
    {
        public int CallCount { get; private set; }

        public Task<VirusTotalLookupResult> LookupHashAsync(
            string sha256,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.NotFound
            });
        }
    }
}
