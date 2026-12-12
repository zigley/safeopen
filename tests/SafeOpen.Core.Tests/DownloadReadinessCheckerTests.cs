using SafeOpen.Core.Tests.Fakes;
using SafeOpen.Core.Watching;

namespace SafeOpen.Core.Tests;

public sealed class DownloadReadinessCheckerTests
{
    [Fact]
    public async Task WaitUntilReady_rejects_partial_extension()
    {
        var clock = new FakeClock();
        var checker = new DownloadReadinessChecker(
            clock,
            _ => true,
            _ => 10,
            _ => true);

        var ready = await checker.WaitUntilReadyAsync(
            @"C:\Downloads\x.crdownload",
            new DownloadReadinessOptions { Debounce = TimeSpan.Zero });

        Assert.False(ready);
    }

    [Fact]
    public async Task WaitUntilReady_true_when_exclusive_and_size_stable()
    {
        var clock = new FakeClock();
        var length = 100L;
        var exclusiveOk = true;

        var checker = new DownloadReadinessChecker(
            clock,
            _ => true,
            _ => length,
            _ => exclusiveOk);

        var options = new DownloadReadinessOptions
        {
            Debounce = TimeSpan.FromMilliseconds(100),
            PollInterval = TimeSpan.FromMilliseconds(50),
            SizeStableWindow = TimeSpan.FromMilliseconds(100),
            Timeout = TimeSpan.FromSeconds(5)
        };

        var task = checker.WaitUntilReadyAsync(@"C:\Downloads\done.pdf", options);
        await PumpUntilComplete(clock, task, TimeSpan.FromSeconds(2));

        Assert.True(await task);
    }

    [Fact]
    public async Task WaitUntilReady_false_when_file_disappears()
    {
        var clock = new FakeClock();
        var exists = true;

        var checker = new DownloadReadinessChecker(
            clock,
            _ => exists,
            _ => 10,
            _ => true);

        var options = new DownloadReadinessOptions
        {
            Debounce = TimeSpan.Zero,
            PollInterval = TimeSpan.FromMilliseconds(50),
            SizeStableWindow = TimeSpan.FromMilliseconds(200),
            Timeout = TimeSpan.FromSeconds(5)
        };

        var task = checker.WaitUntilReadyAsync(@"C:\Downloads\gone.pdf", options);

        // After debounce/first poll setup, remove the file.
        clock.Advance(TimeSpan.FromMilliseconds(10));
        exists = false;
        await PumpUntilComplete(clock, task, TimeSpan.FromSeconds(1));

        Assert.False(await task);
    }

    [Fact]
    public async Task WaitUntilReady_waits_while_locked_then_succeeds()
    {
        var clock = new FakeClock();
        var exclusiveOk = false;
        var length = 50L;

        var checker = new DownloadReadinessChecker(
            clock,
            _ => true,
            _ => length,
            _ => exclusiveOk);

        var options = new DownloadReadinessOptions
        {
            Debounce = TimeSpan.Zero,
            PollInterval = TimeSpan.FromMilliseconds(50),
            SizeStableWindow = TimeSpan.FromMilliseconds(50),
            Timeout = TimeSpan.FromSeconds(5)
        };

        var task = checker.WaitUntilReadyAsync(@"C:\Downloads\locked.pdf", options);

        // Locked for a few polls.
        clock.Advance(TimeSpan.FromMilliseconds(150));
        exclusiveOk = true;
        await PumpUntilComplete(clock, task, TimeSpan.FromSeconds(2));

        Assert.True(await task);
    }

    [Fact]
    public async Task WaitUntilReady_uses_temp_dir_with_real_file_io()
    {
        var root = Path.Combine(Path.GetTempPath(), "safeopen-ready-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "file.bin");

        try
        {
            await File.WriteAllBytesAsync(path, new byte[32]);

            var checker = new DownloadReadinessChecker(new FakeClock());
            // Use SystemClock path via real delays would be slow; use tiny options with SystemClock.
            var systemChecker = new DownloadReadinessChecker();
            var ready = await systemChecker.WaitUntilReadyAsync(
                path,
                new DownloadReadinessOptions
                {
                    Debounce = TimeSpan.FromMilliseconds(20),
                    PollInterval = TimeSpan.FromMilliseconds(20),
                    SizeStableWindow = TimeSpan.FromMilliseconds(40),
                    Timeout = TimeSpan.FromSeconds(3)
                });

            Assert.True(ready);
        }
        finally
        {
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, recursive: true);
                }
            }
            catch (IOException)
            {
            }
        }
    }

    private static async Task PumpUntilComplete(FakeClock clock, Task task, TimeSpan maxAdvance)
    {
        var advanced = TimeSpan.Zero;
        var step = TimeSpan.FromMilliseconds(25);
        while (!task.IsCompleted && advanced < maxAdvance)
        {
            clock.Advance(step);
            advanced += step;
            await Task.Delay(5);
        }

        Assert.True(task.IsCompleted, $"Task did not complete after advancing {advanced}.");
    }
}
