using SafeOpen.Core.Abstractions;

namespace SafeOpen.Core.Watching;

/// <summary>
/// Waits until a file can be opened for exclusive read and its length is stable.
/// </summary>
public sealed class DownloadReadinessChecker
{
    private readonly IClock _clock;
    private readonly Func<string, bool> _fileExists;
    private readonly Func<string, long> _getLength;
    private readonly Func<string, bool> _tryExclusiveRead;

    public DownloadReadinessChecker(IClock? clock = null)
        : this(
            clock ?? Time.SystemClock.Instance,
            File.Exists,
            static path => new FileInfo(path).Length,
            TryOpenExclusiveRead)
    {
    }

    internal DownloadReadinessChecker(
        IClock clock,
        Func<string, bool> fileExists,
        Func<string, long> getLength,
        Func<string, bool> tryExclusiveRead)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _fileExists = fileExists ?? throw new ArgumentNullException(nameof(fileExists));
        _getLength = getLength ?? throw new ArgumentNullException(nameof(getLength));
        _tryExclusiveRead = tryExclusiveRead ?? throw new ArgumentNullException(nameof(tryExclusiveRead));
    }

    /// <summary>
    /// Returns true when the file is ready to scan, false when it disappears or times out.
    /// Partial-download names are rejected immediately.
    /// </summary>
    public async Task<bool> WaitUntilReadyAsync(
        string filePath,
        DownloadReadinessOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        options ??= DownloadReadinessOptions.Default;

        if (PartialDownloadFilter.IsPartialDownload(filePath))
        {
            return false;
        }

        filePath = Path.GetFullPath(filePath);

        if (options.Debounce > TimeSpan.Zero)
        {
            await _clock.Delay(options.Debounce, cancellationToken).ConfigureAwait(false);
        }

        var deadline = _clock.UtcNow + options.Timeout;
        long? lastLength = null;
        var stableSince = (DateTimeOffset?)null;

        while (_clock.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!_fileExists(filePath))
            {
                return false;
            }

            if (!_tryExclusiveRead(filePath))
            {
                lastLength = null;
                stableSince = null;
                await _clock.Delay(options.PollInterval, cancellationToken).ConfigureAwait(false);
                continue;
            }

            long length;
            try
            {
                length = _getLength(filePath);
            }
            catch (IOException)
            {
                lastLength = null;
                stableSince = null;
                await _clock.Delay(options.PollInterval, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (lastLength is null || lastLength.Value != length)
            {
                lastLength = length;
                stableSince = _clock.UtcNow;
                await _clock.Delay(options.PollInterval, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (stableSince is not null
                && _clock.UtcNow - stableSince.Value >= options.SizeStableWindow)
            {
                return true;
            }

            await _clock.Delay(options.PollInterval, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    private static bool TryOpenExclusiveRead(string path)
    {
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.None);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
