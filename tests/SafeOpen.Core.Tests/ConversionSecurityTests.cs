using SafeOpen.Core.Conversion;
using SafeOpen.Core.Hashing;

namespace SafeOpen.Core.Tests;

public sealed class ConversionSecurityTests
{
    [Fact]
    public void SanitizeFileName_strips_traversal_and_invalid_chars()
    {
        Assert.Equal("report.pdf", OutputPathSafety.SanitizeFileName(@"..\..\report.pdf"));
        Assert.Equal("a_b.txt", OutputPathSafety.SanitizeFileName("a:b.txt"));
        Assert.Equal("output", OutputPathSafety.SanitizeFileName("..."));
    }

    [Fact]
    public void EnsureUnderDirectory_rejects_escape()
    {
        var root = Path.Combine(Path.GetTempPath(), "safeopen-out-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var outside = Path.Combine(Path.GetTempPath(), "escape.txt");
            Assert.Throws<InvalidOperationException>(() =>
                OutputPathSafety.EnsureUnderDirectory(root, outside));
            var inside = Path.Combine(root, "ok.txt");
            Assert.Equal(Path.GetFullPath(inside), OutputPathSafety.EnsureUnderDirectory(root, inside));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Snapshot_refuses_when_hash_changed()
    {
        var dir = Path.Combine(Path.GetTempPath(), "safeopen-toctou-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "a.txt");
        await File.WriteAllTextAsync(path, "one");
        var hasher = new Sha256FileHasher();
        var hash = await hasher.ComputeSha256Async(path);
        await File.WriteAllTextAsync(path, "two");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ConversionSnapshot.CreateAsync(
                [path],
                [hash],
                hasher,
                maxInputBytes: 1024));

        Directory.Delete(dir, recursive: true);
    }

    [Fact]
    public async Task Snapshot_accepts_matching_hash()
    {
        var dir = Path.Combine(Path.GetTempPath(), "safeopen-snap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "a.txt");
        await File.WriteAllTextAsync(path, "stable");
        var hasher = new Sha256FileHasher();
        var hash = await hasher.ComputeSha256Async(path);

        await using var snap = await ConversionSnapshot.CreateAsync(
            [path],
            [hash],
            hasher,
            maxInputBytes: 1024);

        Assert.Single(snap.Files);
        Assert.True(File.Exists(snap.Files[0].SnapshotPath));
        Assert.Equal(hash, snap.Files[0].Sha256);

        Directory.Delete(dir, recursive: true);
    }

    [Fact]
    public async Task ConvertVerified_rejects_oversized_input()
    {
        var dir = Path.Combine(Path.GetTempPath(), "safeopen-big-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "big.bin");
        await File.WriteAllBytesAsync(path, new byte[2048]);
        var hasher = new Sha256FileHasher();
        var hash = await hasher.ComputeSha256Async(path);
        var service = new ConversionService();

        var result = await service.ConvertVerifiedAsync(
            [path],
            [hash],
            "png",
            dir,
            maxInputBytes: 100);

        Assert.False(result.Success);
        Assert.Contains("byte input limit", result.ErrorMessage);

        Directory.Delete(dir, recursive: true);
    }
}
