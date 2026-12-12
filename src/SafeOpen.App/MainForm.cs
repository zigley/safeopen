using SafeOpen.App.Pipeline;
using SafeOpen.App.Watching;
using SafeOpen.Core.Models;

namespace SafeOpen.App;

/// <summary>
/// Drag-and-drop window: each dropped file runs the same pipeline as right-click.
/// </summary>
public sealed class MainForm : Form
{
    private readonly ListView _list;
    private readonly Label _hint;
    private readonly Label _status;
    private readonly CheckBox _watchCheck;
    private readonly Button _undoButton;
    private readonly SafeOpenFileProcessor _processor = new();
    private readonly SemaphoreSlim _queue = new(1, 1);
    private readonly TrayWatcherContext? _embeddedWatcher;

    private DownloadsWatchService? _ownedWatchService;
    private WatcherSingleInstance? _ownedInstance;
    private NotifyIcon? _ownedTray;
    private string? _lastNotifiedPath;

    public MainForm()
        : this(embeddedWatcher: null, watchDownloadsInitially: false)
    {
    }

    internal MainForm(TrayWatcherContext? embeddedWatcher, bool watchDownloadsInitially)
    {
        _embeddedWatcher = embeddedWatcher;

        Text = "SafeOpen";
        Width = 720;
        Height = 460;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(560, 360);
        AllowDrop = true;

        _hint = new Label
        {
            Dock = DockStyle.Top,
            Height = 48,
            TextAlign = ContentAlignment.MiddleCenter,
            Text = "Drop files here to detect, scan, sort, and open (same as right-click). Folders are ignored."
        };

        _list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true
        };
        _list.Columns.Add("File", 200);
        _list.Columns.Add("Type", 100);
        _list.Columns.Add("Verdict", 80);
        _list.Columns.Add("Destination / note", 300);

        var bottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 72,
            Padding = new Padding(8)
        };

        _watchCheck = new CheckBox
        {
            Text = "Watch Downloads",
            AutoSize = true,
            Left = 8,
            Top = 10
        };
        _watchCheck.CheckedChanged += OnWatchCheckedChanged;

        _undoButton = new Button
        {
            Text = "Undo last move",
            AutoSize = true,
            Left = 8,
            Top = 38
        };
        _undoButton.Click += async (_, _) => await UndoLastAsync();

        _status = new Label
        {
            AutoSize = false,
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
            Left = 180,
            Top = 12,
            Height = 48,
            Width = 500,
            Text = "Ready."
        };

        bottom.Controls.Add(_watchCheck);
        bottom.Controls.Add(_undoButton);
        bottom.Controls.Add(_status);

        Controls.Add(_list);
        Controls.Add(_hint);
        Controls.Add(bottom);

        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
        FormClosed += OnFormClosed;

        if (watchDownloadsInitially || _embeddedWatcher is not null)
        {
            _watchCheck.Checked = _embeddedWatcher?.IsWatchingActive ?? watchDownloadsInitially;
        }
    }

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
        {
            e.Effect = DragDropEffects.Copy;
        }
    }

    private async void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
        {
            return;
        }

        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                AppendRow(Path.GetFileName(path), "(folder)", "—", "Ignored (folders are not processed).");
                SetStatus("Folders are ignored in this version (no recursion).");
                continue;
            }

            if (!File.Exists(path))
            {
                AppendRow(Path.GetFileName(path), "?", "—", "File not found.");
                continue;
            }

            await EnqueueFileAsync(path);
        }
    }

    private async Task EnqueueFileAsync(string path)
    {
        await _queue.WaitAsync().ConfigureAwait(true);
        try
        {
            SetStatus($"Processing {Path.GetFileName(path)}…");
            // ProcessAsync awaits IO off the UI; warn dialogs marshal back via owner.
            var result = await _processor.ProcessAsync(path, owner: this).ConfigureAwait(true);

            var destination = result.DestinationPath
                              ?? result.Message
                              ?? (result.Opened ? result.FilePath : "—");
            AppendRow(
                result.FileName,
                result.DetectedType ?? result.ClaimedType ?? "?",
                result.Verdict?.ToString() ?? "—",
                destination);
            SetStatus(result.Message ?? "Done.");
        }
        catch (Exception ex)
        {
            AppendRow(Path.GetFileName(path), "?", "—", ex.Message);
            SetStatus(ex.Message);
        }
        finally
        {
            _queue.Release();
        }
    }

    private async Task UndoLastAsync()
    {
        _undoButton.Enabled = false;
        try
        {
            var (success, message) = await _processor.UndoLastMoveAsync().ConfigureAwait(true);
            SetStatus(message);
            if (!success)
            {
                MessageBox.Show(this, message, "SafeOpen — undo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        finally
        {
            _undoButton.Enabled = true;
        }
    }

    private void OnWatchCheckedChanged(object? sender, EventArgs e)
    {
        if (_embeddedWatcher is not null)
        {
            _embeddedWatcher.SetWatchingFromUi(_watchCheck.Checked);
            SetStatus(_watchCheck.Checked
                ? "Watching Downloads (scan only — never auto-opens)."
                : "Downloads watching paused.");
            return;
        }

        if (_watchCheck.Checked)
        {
            StartOwnedWatcher();
        }
        else
        {
            StopOwnedWatcher();
            SetStatus("Downloads watching stopped.");
        }
    }

    private void StartOwnedWatcher()
    {
        if (_ownedWatchService is not null)
        {
            _ownedWatchService.Resume();
            SetStatus("Watching Downloads (scan only — never auto-opens).");
            return;
        }

        if (!WatcherSingleInstance.TryAcquire(out var instance) || instance is null)
        {
            _watchCheck.CheckedChanged -= OnWatchCheckedChanged;
            _watchCheck.Checked = false;
            _watchCheck.CheckedChanged += OnWatchCheckedChanged;
            MessageBox.Show(
                this,
                "Another SafeOpen Downloads watcher is already running.",
                "SafeOpen",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        _ownedInstance = instance;
        _ownedWatchService = new DownloadsWatchService();
        _ownedWatchService.ScanCompleted += OnOwnedScanCompleted;
        _ownedWatchService.Start();

        _ownedTray = new NotifyIcon
        {
            Text = $"SafeOpen — watching {_ownedWatchService.DownloadsPath}",
            Icon = SystemIcons.Shield,
            Visible = true
        };
        _ownedTray.BalloonTipClicked += async (_, _) =>
        {
            var path = _lastNotifiedPath;
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                await EnqueueFileAsync(path);
            }
        };

        SetStatus($"Watching {_ownedWatchService.DownloadsPath} (scan only — never auto-opens).");
    }

    private void StopOwnedWatcher()
    {
        if (_ownedWatchService is not null)
        {
            _ownedWatchService.ScanCompleted -= OnOwnedScanCompleted;
            _ownedWatchService.Dispose();
            _ownedWatchService = null;
        }

        if (_ownedTray is not null)
        {
            _ownedTray.Visible = false;
            _ownedTray.Dispose();
            _ownedTray = null;
        }

        _ownedInstance?.Dispose();
        _ownedInstance = null;
    }

    private void OnOwnedScanCompleted(object? sender, DownloadScanCompletedEventArgs e)
    {
        void Show()
        {
            _lastNotifiedPath = e.FilePath;
            var verdict = e.Verdict ?? OpenVerdict.Warn;
            var name = Path.GetFileName(e.FilePath);
            if (_ownedTray is not null)
            {
                _ownedTray.BalloonTipTitle = $"SafeOpen — {verdict}";
                _ownedTray.BalloonTipText = $"{verdict}: {name}\nClick to open with SafeOpen (never auto-opens).";
                _ownedTray.BalloonTipIcon = verdict switch
                {
                    OpenVerdict.Clean => ToolTipIcon.Info,
                    OpenVerdict.Warn => ToolTipIcon.Warning,
                    OpenVerdict.Block => ToolTipIcon.Error,
                    _ => ToolTipIcon.None
                };
                _ownedTray.ShowBalloonTip(8000);
            }

            AppendRow(name, e.Result.DetectedType ?? "?", verdict.ToString(), "Watched (not opened).");
            SetStatus($"Scanned download: {name} → {verdict}");
        }

        if (InvokeRequired)
        {
            BeginInvoke(Show);
        }
        else
        {
            Show();
        }
    }

    private void AppendRow(string file, string type, string verdict, string destination)
    {
        void Add()
        {
            var item = new ListViewItem(file);
            item.SubItems.Add(type);
            item.SubItems.Add(verdict);
            item.SubItems.Add(destination);
            _list.Items.Add(item);
            item.EnsureVisible();
        }

        if (InvokeRequired)
        {
            BeginInvoke(Add);
        }
        else
        {
            Add();
        }
    }

    private void SetStatus(string text)
    {
        void Apply() => _status.Text = text;
        if (InvokeRequired)
        {
            BeginInvoke(Apply);
        }
        else
        {
            Apply();
        }
    }

    private void OnFormClosed(object? sender, FormClosedEventArgs e)
    {
        // When hosted by the tray context, closing the window leaves the tray running.
        if (_embeddedWatcher is null)
        {
            StopOwnedWatcher();
        }

        _queue.Dispose();
    }
}
