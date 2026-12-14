using System.Security.Cryptography;
using SafeOpen.Core.Abstractions;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// TOCTOU-safe snapshot: hash at scan time, copy under FileShare.Read, re-verify hash, convert from copy.
/// </summary>
public sealed class ConversionSnapshot : IAsyncDisposable
{
    private readonly string _tempDirectory;
    private bool _disposed;

    private ConversionSnapshot(string tempDirectory, IReadOnlyList<SnapshotFile> files)
    {
        _tempDirectory = tempDirectory;
        Files = files;
    }

    public IReadOnlyList<SnapshotFile> Files { get; }

    public sealed record SnapshotFile(string OriginalPath, string SnapshotPath, string Sha256);

    public static async Task<ConversionSnapshot> CreateAsync(
        IReadOnlyList<string> sourcePaths,
        IReadOnlyList<string> expectedSha256,
        IFileHasher hasher,
        long maxInputBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourcePaths);
        ArgumentNullException.ThrowIfNull(expectedSha256);
        ArgumentNullException.ThrowIfNull(hasher);

        if (sourcePaths.Count == 0)
        {
            throw new ArgumentException("No source files.", nameof(sourcePaths));
        }

        if (sourcePaths.Count != expectedSha256.Count)
        {
            throw new ArgumentException("Hash count must match source count.");
        }

        var tempRoot = Path.Combine(Path.GetTempPath(), "SafeOpenConvert", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var files = new List<SnapshotFile>(sourcePaths.Count);
            for (var i = 0; i < sourcePaths.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var source = Path.GetFullPath(sourcePaths[i]);
                var expected = expectedSha256[i];

                var info = new FileInfo(source);
                if (!info.Exists)
                {
                    throw new FileNotFoundException("Source disappeared before snapshot.", source);
                }

                if (info.Length > maxInputBytes)
                {
                    throw new InvalidOperationException(
                        $"File exceeds the {maxInputBytes} byte input limit: {Path.GetFileName(source)}");
                }

                // Re-hash with shared read before copy; refuse on mismatch (TOCTOU).
                var liveHash = await hasher.ComputeSha256Async(source, cancellationToken)
                    .ConfigureAwait(false);
                if (!string.Equals(liveHash, expected, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"File changed after scan (hash mismatch): {Path.GetFileName(source)}");
                }

                var safeName = OutputPathSafety.SanitizeFileName(
                    Path.GetFileName(source),
                    fallbackStem: $"file{i}");
                var dest = Path.Combine(tempRoot, $"{i:D4}_{safeName}");
                await CopyWithShareReadAsync(source, dest, cancellationToken).ConfigureAwait(false);

                var snapHash = await hasher.ComputeSha256Async(dest, cancellationToken)
                    .ConfigureAwait(false);
                if (!string.Equals(snapHash, expected, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Snapshot hash mismatch for {Path.GetFileName(source)}.");
                }

                files.Add(new SnapshotFile(source, dest, expected.ToLowerInvariant()));
            }

            return new ConversionSnapshot(tempRoot, files);
        }
        catch
        {
            TryDeleteDirectory(tempRoot);
            throw;
        }
    }

    /// <summary>
    /// Hashes a file opened with <see cref="FileShare.Read"/> (scan-time helper).
    /// </summary>
    public static async Task<string> HashWithShareReadAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 1024 * 64,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static async Task CopyWithShareReadAsync(
        string source,
        string destination,
        CancellationToken cancellationToken)
    {
        await using var input = new FileStream(
            source,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 1024 * 64,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using var output = new FileStream(
            destination,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 1024 * 64,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);
        await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return ValueTask.CompletedTask;
        }

        _disposed = true;
        TryDeleteDirectory(_tempDirectory);
        return ValueTask.CompletedTask;
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup of temp snapshots.
        }
    }
}
