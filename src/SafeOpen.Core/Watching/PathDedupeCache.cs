namespace SafeOpen.Core.Watching;

/// <summary>
/// Capped FIFO set of full paths so the Downloads watcher does not scan the same file twice.
/// </summary>
public sealed class PathDedupeCache
{
    private readonly int _capacity;
    private readonly Dictionary<string, LinkedListNode<string>> _map;
    private readonly LinkedList<string> _order;
    private readonly object _gate = new();

    public PathDedupeCache(int capacity = 256)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be at least 1.");
        }

        _capacity = capacity;
        _map = new Dictionary<string, LinkedListNode<string>>(StringComparer.OrdinalIgnoreCase);
        _order = new LinkedList<string>();
    }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _map.Count;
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
            if (_map.ContainsKey(key))
            {
                return false;
            }

            var node = _order.AddLast(key);
            _map[key] = node;

            while (_map.Count > _capacity && _order.First is not null)
            {
                var oldest = _order.First;
                _order.RemoveFirst();
                _map.Remove(oldest.Value);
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
            return _map.ContainsKey(key);
        }
    }

    /// <summary>
    /// Removes a path so it can be offered again (e.g. readiness timed out before scan).
    /// Also removes it from the FIFO order so eviction cannot treat a stale slot as live.
    /// </summary>
    public bool Remove(string fullPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);
        var key = Path.GetFullPath(fullPath.Trim());

        lock (_gate)
        {
            if (!_map.Remove(key, out var node))
            {
                return false;
            }

            _order.Remove(node);
            return true;
        }
    }
}
