using SafeOpen.Core.Watching;

namespace SafeOpen.Core.Tests;

public sealed class PathDedupeCacheTests
{
    [Fact]
    public void TryAdd_returns_false_for_duplicate_path()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "a.pdf");
        File.WriteAllText(path, "x");

        var cache = new PathDedupeCache(capacity: 8);
        Assert.True(cache.TryAdd(path));
        Assert.False(cache.TryAdd(path));
        Assert.False(cache.TryAdd(Path.GetFullPath(path)));
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void TryAdd_evicts_oldest_when_at_capacity()
    {
        using var dir = new TempDir();
        var a = Path.Combine(dir.Path, "a.pdf");
        var b = Path.Combine(dir.Path, "b.pdf");
        var c = Path.Combine(dir.Path, "c.pdf");
        File.WriteAllText(a, "a");
        File.WriteAllText(b, "b");
        File.WriteAllText(c, "c");

        var cache = new PathDedupeCache(capacity: 2);
        Assert.True(cache.TryAdd(a));
        Assert.True(cache.TryAdd(b));
        Assert.True(cache.TryAdd(c));

        Assert.Equal(2, cache.Count);
        Assert.False(cache.Contains(a));
        Assert.True(cache.Contains(b));
        Assert.True(cache.Contains(c));
        Assert.True(cache.TryAdd(a));
    }

    [Fact]
    public void Constructor_rejects_non_positive_capacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PathDedupeCache(0));
    }

    [Fact]
    public void Remove_allows_path_to_be_added_again()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "retry.pdf");
        File.WriteAllText(path, "x");

        var cache = new PathDedupeCache(capacity: 8);
        Assert.True(cache.TryAdd(path));
        Assert.True(cache.Remove(path));
        Assert.False(cache.Contains(path));
        Assert.True(cache.TryAdd(path));
    }

    [Fact]
    public void Remove_then_readd_does_not_evict_live_path_via_stale_order()
    {
        using var dir = new TempDir();
        var a = Path.Combine(dir.Path, "a.pdf");
        var b = Path.Combine(dir.Path, "b.pdf");
        File.WriteAllText(a, "a");
        File.WriteAllText(b, "b");

        var cache = new PathDedupeCache(capacity: 1);
        Assert.True(cache.TryAdd(a));
        Assert.True(cache.Remove(a));
        Assert.True(cache.TryAdd(a));
        Assert.True(cache.TryAdd(b));

        // Capacity 1: b should remain; a must not be wiped by a stale order entry.
        Assert.False(cache.Contains(a));
        Assert.True(cache.Contains(b));
        Assert.Equal(1, cache.Count);
    }

    private sealed class TempDir : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "safeopen-dedupe-" + Guid.NewGuid().ToString("N"));

        public TempDir() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Path))
                {
                    Directory.Delete(Path, recursive: true);
                }
            }
            catch (IOException)
            {
            }
        }
    }
}
