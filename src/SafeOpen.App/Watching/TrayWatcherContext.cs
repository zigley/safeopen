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
    private readonly SynchronizationContext _uiContext;
    private MainForm? _mainForm;
    private string? _lastNotifiedPath;
    private bool _exiting;

    public TrayWatcherContext(WatcherSingleInstance instance, bool showMainWindow)
    {
        _instance = instance ?? throw new ArgumentNullException(nameof(instance));
        // Captured on the UI thread that constructs the ApplicationContext.
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _watchService = new DownloadsWatchService();
        _watchService.ScanCompleted += OnScanCompleted;

        _pauseItem = new ToolStripMenuItem("Pause watching", null, OnPauseToggle);

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Open SafeOpen", null, OnOpenSafeOpen));
        menu.Items.Add(new ToolStripMenuItem("Subscribe / Restore…", null, OnSubscribe));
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
        ApplyWatchingUi(watching: true);

        if (showMainWindow)
        {
            ShowMainForm(startWatchingCheckbox: true);
        }
    }

    private void OnScanCompleted(object? sender, DownloadScanCompletedEventArgs e)
    {
        void ShowTip()
        {
            if (e.Result.ExitCode == Pipeline.SafeOpenFileProcessor.LicenseDeniedExitCode)
            {
                // Never auto-open; also do not treat license-denied as a scan result to click-open.
                _lastNotifiedPath = null;
                TrayBalloon.ShowLicenseRequired(_tray, e.Result.Message);
                return;
            }

            var verdict = e.Verdict ?? OpenVerdict.Warn;
            _lastNotifiedPath = e.FilePath;
            TrayBalloon.ShowScanResult(_tray, e.FilePath, verdict);
        }

        _uiContext.Post(_ => ShowTip(), state: null);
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

    private async void OnSubscribe(object? sender, EventArgs e)
    {
        try
        {
            await Ui.SubscriptionRequiredForm.EnsureAccessAsync(owner: _mainForm).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not refresh subscription:{Environment.NewLine}{ex.Message}",
                "SafeOpen",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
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
            ApplyWatchingUi(watching: true);
        }
        else
        {
            _watchService.Pause();
            ApplyWatchingUi(watching: false);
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

            ApplyWatchingUi(watching: true);
        }
        else
        {
            _watchService.Pause();
            ApplyWatchingUi(watching: false);
        }
    }

    internal bool IsWatchingActive => _watchService.IsRunning && !_watchService.IsPaused;

    private void ApplyWatchingUi(bool watching)
    {
        if (watching)
        {
            _pauseItem.Text = "Pause watching";
            _tray.Text = $"SafeOpen — watching {_watchService.DownloadsPath}";
        }
        else
        {
            _pauseItem.Text = "Resume watching";
            _tray.Text = "SafeOpen — watching paused";
        }
    }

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
