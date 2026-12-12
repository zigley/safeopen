namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Watches the Downloads folder for new files and raises notifications (never auto-opens).
/// </summary>
public interface IDownloadsWatcher
{
    event EventHandler<DownloadsWatcherEventArgs>? NewDownloadDetected;

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);
}

public sealed class DownloadsWatcherEventArgs : EventArgs
{
    public required string FilePath { get; init; }
}

/// <summary>
/// Shows a Windows toast/notification for a scanned download.
/// </summary>
public interface IUserNotifier
{
    Task NotifyAsync(string title, string message, CancellationToken cancellationToken = default);
}
