using SafeOpen.Core.Models;

namespace SafeOpen.App.Watching;

/// <summary>
/// Shared balloon-tip text for Downloads watcher notifications (never auto-opens).
/// </summary>
internal static class TrayBalloon
{
    public static void ShowScanResult(NotifyIcon tray, string filePath, OpenVerdict verdict)
    {
        ArgumentNullException.ThrowIfNull(tray);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var name = Path.GetFileName(filePath);
        tray.BalloonTipTitle = $"SafeOpen — {verdict}";
        tray.BalloonTipText = $"{verdict}: {name}\nClick to open with SafeOpen (never auto-opens).";
        tray.BalloonTipIcon = verdict switch
        {
            OpenVerdict.Clean => ToolTipIcon.Info,
            OpenVerdict.Warn => ToolTipIcon.Warning,
            OpenVerdict.Block => ToolTipIcon.Error,
            _ => ToolTipIcon.None
        };
        tray.ShowBalloonTip(8000);
    }
}
