using SafeOpen.Core.Abstractions;

namespace SafeOpen.Core.Tests.Fakes;

/// <summary>
/// Controllable clock for readiness and rate-limiter tests.
/// </summary>
internal sealed class FakeClock : IClock
{
    private readonly object _gate = new();
    private DateTimeOffset _utcNow;
    private readonly List<(DateTimeOffset Due, TaskCompletionSource Tcs, CancellationTokenRegistration Reg)> _waits = new();

    public FakeClock(DateTimeOffset? start = null)
    {
        _utcNow = start ?? new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }

    public DateTimeOffset UtcNow
    {
        get
        {
            lock (_gate)
            {
                return _utcNow;
            }
        }
    }

    public Task Delay(TimeSpan delay, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (delay <= TimeSpan.Zero)
        {
            return Task.CompletedTask;
        }

        TaskCompletionSource tcs;
        lock (_gate)
        {
            var due = _utcNow + delay;
            tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationTokenRegistration reg = default;
            if (cancellationToken.CanBeCanceled)
            {
                reg = cancellationToken.Register(() =>
                {
                    tcs.TrySetCanceled(cancellationToken);
                    RemoveWait(tcs);
                });
            }

            _waits.Add((due, tcs, reg));
        }

        return tcs.Task;
    }

    /// <summary>Advances time and completes any due delays.</summary>
    public void Advance(TimeSpan delta)
    {
        if (delta < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(delta));
        }

        List<TaskCompletionSource> due;
        lock (_gate)
        {
            _utcNow += delta;
            due = ReleaseDue_NoLock();
        }

        foreach (var tcs in due)
        {
            tcs.TrySetResult();
        }
    }

    public void SetUtcNow(DateTimeOffset value)
    {
        List<TaskCompletionSource> due;
        lock (_gate)
        {
            if (value < _utcNow)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Clock cannot go backwards.");
            }

            _utcNow = value;
            due = ReleaseDue_NoLock();
        }

        foreach (var tcs in due)
        {
            tcs.TrySetResult();
        }
    }

    private List<TaskCompletionSource> ReleaseDue_NoLock()
    {
        var due = new List<TaskCompletionSource>();
        for (var i = _waits.Count - 1; i >= 0; i--)
        {
            var wait = _waits[i];
            if (wait.Due <= _utcNow)
            {
                due.Add(wait.Tcs);
                wait.Reg.Dispose();
                _waits.RemoveAt(i);
            }
        }

        return due;
    }

    private void RemoveWait(TaskCompletionSource tcs)
    {
        lock (_gate)
        {
            for (var i = _waits.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(_waits[i].Tcs, tcs))
                {
                    _waits[i].Reg.Dispose();
                    _waits.RemoveAt(i);
                    break;
                }
            }
        }
    }
}
