using SafeOpen.Core.Tests.Fakes;
using SafeOpen.Core.Watching;

namespace SafeOpen.Core.Tests;

public sealed class SlidingWindowRateLimiterTests
{
    [Fact]
    public async Task Allows_up_to_max_immediately_then_queues()
    {
        var clock = new FakeClock();
        var limiter = new SlidingWindowRateLimiter(maxPerWindow: 2, window: TimeSpan.FromMinutes(1), clock);

        await limiter.WaitTurnAsync();
        await limiter.WaitTurnAsync();

        var third = limiter.WaitTurnAsync();
        await Task.Delay(50);
        Assert.False(third.IsCompleted);

        await PumpUntilComplete(clock, third, TimeSpan.FromMinutes(2));
        Assert.True(third.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Does_not_drop_queued_callers()
    {
        var clock = new FakeClock();
        var limiter = new SlidingWindowRateLimiter(maxPerWindow: 1, window: TimeSpan.FromSeconds(10), clock);

        await limiter.WaitTurnAsync();

        var second = limiter.WaitTurnAsync();
        var third = limiter.WaitTurnAsync();
        await Task.Delay(50);
        Assert.False(second.IsCompleted);
        Assert.False(third.IsCompleted);

        await PumpUntilComplete(clock, second, TimeSpan.FromSeconds(60));
        await PumpUntilComplete(clock, third, TimeSpan.FromSeconds(60));

        Assert.True(second.IsCompletedSuccessfully);
        Assert.True(third.IsCompletedSuccessfully);
    }

    [Fact]
    public void ForVirusTotalFreeTier_is_4_per_minute()
    {
        var limiter = SlidingWindowRateLimiter.ForVirusTotalFreeTier();
        Assert.Equal(4, limiter.MaxPerWindow);
        Assert.Equal(TimeSpan.FromMinutes(1), limiter.Window);
    }

    [Fact]
    public void Constructor_validates_args()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SlidingWindowRateLimiter(0, TimeSpan.FromMinutes(1)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SlidingWindowRateLimiter(1, TimeSpan.Zero));
    }

    private static async Task PumpUntilComplete(FakeClock clock, Task task, TimeSpan maxAdvance)
    {
        var advanced = TimeSpan.Zero;
        var step = TimeSpan.FromSeconds(1);
        while (!task.IsCompleted && advanced < maxAdvance)
        {
            clock.Advance(step);
            advanced += step;
            await Task.Delay(10);
        }

        Assert.True(task.IsCompleted, $"Task did not complete after advancing {advanced}.");
        await task;
    }
}
