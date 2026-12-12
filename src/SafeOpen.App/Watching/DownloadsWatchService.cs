using SafeOpen.App.Paths;
using SafeOpen.App.Pipeline;
using SafeOpen.Core.Models;
using SafeOpen.Core.Watching;

namespace SafeOpen.App.Watching;

/// <summary>
/// FileSystemWatcher over Downloads: readiness → detect+scan only (never auto-open / auto-move).
/// </summary>
internal sealed class DownloadsWatchService : IDisposable
{
    private readonly SafeOpenFileProcessor _processor;
    private readonly PathDedupeCache _dedupe = new(capacity: 256);
    private readonly DownloadReadinessChecker _readiness = new();
    private readonly object _gate = new();
    private FileSystemWatcher? _watcher;
    private CancellationTokenSource? _cts;
    private bool _paused;
    private bool _disposed;

    public DownloadsWatchService(SafeOpenFileProcessor? processor = null)
    {
        _processor = processor ?? SafeOpenFileProcessor.CreateForWatcher();
    }

    public string DownloadsPath { get; private set; } = string.Empty;

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _watcher is not null;
            }
        }
    }

    public bool IsPaused
    {
        get
        {
            lock (_gate)
            {
                return _paused;
            }
        }
    }

    /// <summary>Raised on a thread-pool thread after a scan completes (never auto-opens).</summary>
    public event EventHandler<DownloadScanCompletedEventArgs>? ScanCompleted;

    public void Start()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_watcher is not null)
            {
                _paused = false;
                return;
            }

            DownloadsPath = KnownFolders.GetDownloadsPath();
            Directory.CreateDirectory(DownloadsPath);

            _cts = new CancellationTokenSource();
            _paused = false;

            _watcher = new FileSystemWatcher(DownloadsPath)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
                Filter = "*.*"
            };
            _watcher.Created += OnCreated;
            _watcher.Changed += OnChanged;
            _watcher.Renamed += OnRenamed;
            _watcher.EnableRaisingEvents = true;
        }
    }

    public void Pause()
    {
        lock (_gate)
        {
            _paused = true;
        }
    }

    public void Resume()
    {
        lock (_gate)
        {
            _paused = false;
        }
    }

    public void Stop()
    {
        FileSystemWatcher? watcher;
        CancellationTokenSource? cts;
        lock (_gate)
        {
            watcher = _watcher;
            cts = _cts;
            _watcher = null;
            _cts = null;
            _paused = false;
        }

        if (watcher is not null)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Created -= OnCreated;
            watcher.Changed -= OnChanged;
            watcher.Renamed -= OnRenamed;
            watcher.Dispose();
        }

        cts?.Cancel();
        cts?.Dispose();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }

    private void OnRenamed(object sender, RenamedEventArgs e) =>
        QueueCandidate(e.FullPath);

    private void OnCreated(object sender, FileSystemEventArgs e) =>
        QueueCandidate(e.FullPath);

    private void OnChanged(object sender, FileSystemEventArgs e) =>
        QueueCandidate(e.FullPath);

    private void QueueCandidate(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        CancellationToken ct;
        lock (_gate)
        {
            if (_paused || _watcher is null || _cts is null)
            {
                return;
            }

            ct = _cts.Token;
        }

        if (PartialDownloadFilter.IsPartialDownload(path))
        {
            return;
        }

        // Directories are ignored (no recursion in this milestone).
        if (Directory.Exists(path))
        {
            return;
        }

        if (!_dedupe.TryAdd(path))
        {
            return;
        }

        _ = Task.Run(() => ProcessCandidateAsync(path, ct), ct);
    }

    private async Task ProcessCandidateAsync(string path, CancellationToken cancellationToken)
    {
        var keepDedupe = false;
        try
        {
            var ready = await _readiness.WaitUntilReadyAsync(path, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (!ready || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            lock (_gate)
            {
                if (_paused)
                {
                    return;
                }
            }

            var result = await _processor.ScanOnlyAsync(path, cancellationToken).ConfigureAwait(false);
            keepDedupe = true;
            ScanCompleted?.Invoke(this, new DownloadScanCompletedEventArgs(result));
        }
        catch (OperationCanceledException)
        {
            // Shutting down — leave the cache entry; process is exiting.
            keepDedupe = true;
        }
        catch (Exception)
        {
            // Keep the watcher alive; allow a later Changed event to retry.
        }
        finally
        {
            if (!keepDedupe)
            {
                _dedupe.Remove(path);
            }
        }
    }
}

internal sealed class DownloadScanCompletedEventArgs : EventArgs
{
    public DownloadScanCompletedEventArgs(FileProcessResult result)
    {
        Result = result ?? throw new ArgumentNullException(nameof(result));
    }

    public FileProcessResult Result { get; }

    public OpenVerdict? Verdict => Result.Verdict;

    public string FilePath => Result.FilePath;
}
