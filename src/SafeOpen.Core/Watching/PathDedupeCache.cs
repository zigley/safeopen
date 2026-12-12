namespace SafeOpen.Core.Watching;

/// <summary>
/// Capped FIFO set of full paths so the Downloads watcher does not scan the same file twice.
/// </summary>
public sealed class PathDedupeCache
{
    private readonly int _capacity;
    private readonly HashSet<string> _set;
    private readonly Queue<string> _order;
    private readonly object _gate = new();

    public PathDedupeCache(int capacity = 256)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be at least 1.");
        }

        _capacity = capacity;
        _set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _order = new Queue<string>(capacity);
    }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _set.Count;
            }
        }
    }

    public int Capacity => _capacity;

    /// <summary>
    /// Returns true when <paramref name="fullPath"/> was not already present and was added.
    /// When over capacity, evicts the oldest entries until within capacity.
    /// </summary>
    public bool TryAdd(string fullPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);
        var key = Path.GetFullPath(fullPath.Trim());

        lock (_gate)
        {
            if (!_set.Add(key))
            {
                return false;
            }

            _order.Enqueue(key);
            while (_set.Count > _capacity && _order.Count > 0)
            {
                var oldest = _order.Dequeue();
                _set.Remove(oldest);
            }

            return true;
        }
    }

    public bool Contains(string fullPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);
        var key = Path.GetFullPath(fullPath.Trim());

        lock (_gate)
        {
            return _set.Contains(key);
        }
    }

    /// <summary>
    /// Removes a path so it can be offered again (e.g. readiness timed out before scan).
    /// </summary>
    public bool Remove(string fullPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);
        var key = Path.GetFullPath(fullPath.Trim());

        lock (_gate)
        {
            return _set.Remove(key);
        }
    }
}
