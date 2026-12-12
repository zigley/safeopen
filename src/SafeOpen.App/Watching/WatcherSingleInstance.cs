using SafeOpen.Core.Paths;

namespace SafeOpen.App.Watching;

/// <summary>
/// Named mutex so only one Downloads watcher runs per user session.
/// </summary>
internal sealed class WatcherSingleInstance : IDisposable
{
    private readonly Mutex _mutex;

    private WatcherSingleInstance(Mutex mutex)
    {
        _mutex = mutex;
    }

    /// <summary>
    /// Tries to become the sole watcher. On failure, <paramref name="instance"/> is null
    /// and the caller should exit cleanly.
    /// </summary>
    public static bool TryAcquire(out WatcherSingleInstance? instance)
    {
        var mutex = new Mutex(initiallyOwned: true, SafeOpenPaths.WatcherMutexName, out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            instance = null;
            return false;
        }

        instance = new WatcherSingleInstance(mutex);
        return true;
    }

    public void Dispose()
    {
        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Already released.
        }

        _mutex.Dispose();
    }
}
