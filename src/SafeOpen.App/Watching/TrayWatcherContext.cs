using SafeOpen.App.Pipeline;
using SafeOpen.Core.Models;

namespace SafeOpen.App.Watching;

/// <summary>
/// Tray-hosted Downloads watcher: balloon notifications, never auto-opens.
/// </summary>
internal sealed class TrayWatcherContext : ApplicationContext
{
    private readonly WatcherSingleInstance _instance;
    private readonly DownloadsWatchService _watchService;
    private readonly SafeOpenFileProcessor _openProcessor = new();
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _pauseItem;
    private MainForm? _mainForm;
    private string? _lastNotifiedPath;
    private bool _exiting;

    public TrayWatcherContext(WatcherSingleInstance instance, bool showMainWindow)
    {
        _instance = instance ?? throw new ArgumentNullException(nameof(instance));
        _watchService = new DownloadsWatchService();
        _watchService.ScanCompleted += OnScanCompleted;

        _pauseItem = new ToolStripMenuItem("Pause watching", null, OnPauseToggle);

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Open SafeOpen", null, OnOpenSafeOpen));
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit", null, OnExit));

        _tray = new NotifyIcon
        {
            Text = "SafeOpen — watching Downloads",
            Icon = SystemIcons.Shield,
            Visible = true,
            ContextMenuStrip = menu
        };
        _tray.BalloonTipClicked += OnBalloonTipClicked;
        _tray.DoubleClick += OnOpenSafeOpen;

        _watchService.Start();
        _tray.Text = $"SafeOpen — watching {_watchService.DownloadsPath}";

        if (showMainWindow)
        {
            ShowMainForm(startWatchingCheckbox: true);
        }
    }

    private void OnScanCompleted(object? sender, DownloadScanCompletedEventArgs e)
    {
        var verdict = e.Verdict ?? OpenVerdict.Warn;
        var name = Path.GetFileName(e.FilePath);
        var title = verdict switch
        {
            OpenVerdict.Clean => "SafeOpen — Clean",
            OpenVerdict.Warn => "SafeOpen — Warn",
            OpenVerdict.Block => "SafeOpen — Block",
            _ => "SafeOpen"
        };

        var message = $"{verdict}: {name}\nClick to open with SafeOpen (never auto-opens).";

        void ShowTip()
        {
            _lastNotifiedPath = e.FilePath;
            _tray.BalloonTipTitle = title;
            _tray.BalloonTipText = message;
            _tray.BalloonTipIcon = verdict switch
            {
                OpenVerdict.Clean => ToolTipIcon.Info,
                OpenVerdict.Warn => ToolTipIcon.Warning,
                OpenVerdict.Block => ToolTipIcon.Error,
                _ => ToolTipIcon.None
            };
            _tray.ShowBalloonTip(8000);
        }

        if (_tray.ContextMenuStrip?.InvokeRequired == true)
        {
            _tray.ContextMenuStrip.BeginInvoke(ShowTip);
        }
        else
        {
            ShowTip();
        }
    }

    private async void OnBalloonTipClicked(object? sender, EventArgs e)
    {
        var path = _lastNotifiedPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            await _openProcessor.ProcessAsync(path, owner: _mainForm).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not open {path}:{Environment.NewLine}{ex.Message}",
                "SafeOpen",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void OnOpenSafeOpen(object? sender, EventArgs e) =>
        ShowMainForm(startWatchingCheckbox: true);

    private void ShowMainForm(bool startWatchingCheckbox)
    {
        if (_mainForm is null || _mainForm.IsDisposed)
        {
            _mainForm = new MainForm(embeddedWatcher: this, watchDownloadsInitially: startWatchingCheckbox);
            _mainForm.FormClosed += (_, _) =>
            {
                _mainForm = null;
                // Tray keeps running when the window closes.
            };
        }

        _mainForm.Show();
        _mainForm.BringToFront();
        if (_mainForm.WindowState == FormWindowState.Minimized)
        {
            _mainForm.WindowState = FormWindowState.Normal;
        }
    }

    private void OnPauseToggle(object? sender, EventArgs e)
    {
        if (_watchService.IsPaused)
        {
            _watchService.Resume();
            _pauseItem.Text = "Pause watching";
            _tray.Text = $"SafeOpen — watching {_watchService.DownloadsPath}";
        }
        else
        {
            _watchService.Pause();
            _pauseItem.Text = "Resume watching";
            _tray.Text = "SafeOpen — watching paused";
        }
    }

    private void OnExit(object? sender, EventArgs e)
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        _watchService.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _instance.Dispose();
        ExitThread();
    }

    /// <summary>Used by MainForm's Watch Downloads checkbox when hosted inside the tray context.</summary>
    internal void SetWatchingFromUi(bool enabled)
    {
        if (enabled)
        {
            if (_watchService.IsPaused)
            {
                _watchService.Resume();
            }
            else if (!_watchService.IsRunning)
            {
                _watchService.Start();
            }

            _pauseItem.Text = "Pause watching";
            _tray.Text = $"SafeOpen — watching {_watchService.DownloadsPath}";
        }
        else
        {
            _watchService.Pause();
            _pauseItem.Text = "Resume watching";
            _tray.Text = "SafeOpen — watching paused";
        }
    }

    internal bool IsWatchingActive => _watchService.IsRunning && !_watchService.IsPaused;

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_exiting)
        {
            _watchService.Dispose();
            _tray.Dispose();
            _instance.Dispose();
        }

        base.Dispose(disposing);
    }
}
