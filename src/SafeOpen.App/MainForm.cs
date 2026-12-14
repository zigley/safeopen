using SafeOpen.App.Conversion;
using SafeOpen.App.Pipeline;
using SafeOpen.App.Sponsorship;
using SafeOpen.App.Ui;
using SafeOpen.App.Watching;
using SafeOpen.Core.Conversion;
using SafeOpen.Core.Extensions;
using SafeOpen.Core.Models;
using SafeOpen.Core.Sponsorship;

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
    private readonly Button _convertButton;
    private readonly SponsorSpotControl _sponsorSpot;
    private readonly SafeOpenFileProcessor _processor;
    private readonly ConversionPipeline _conversion;
    private readonly DonatePromptCoordinator _donatePrompts = new();
    private readonly SponsorConfigClient _sponsorClient = new();
    private readonly SemaphoreSlim _queue = new(1, 1);
    private readonly TrayWatcherContext? _embeddedWatcher;
    private readonly CancellationTokenSource _lifetime = new();

    private DownloadsWatchService? _ownedWatchService;
    private WatcherSingleInstance? _ownedInstance;
    private NotifyIcon? _ownedTray;
    private string? _lastNotifiedPath;
    private bool _closing;

    public MainForm()
        : this(embeddedWatcher: null, watchDownloadsInitially: false)
    {
    }

    internal MainForm(TrayWatcherContext? embeddedWatcher, bool watchDownloadsInitially)
    {
        _embeddedWatcher = embeddedWatcher;
        _processor = new SafeOpenFileProcessor(onSuccessfulOpen: OnSuccessfulOpenOrConvert);
        _conversion = new ConversionPipeline(onSuccessfulConvert: OnSuccessfulOpenOrConvert);

        Text = "SafeOpen";
        Width = 720;
        Height = 500;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(560, 380);
        AllowDrop = true;

        var menu = BuildMenuStrip();
        MainMenuStrip = menu;

        _hint = new Label
        {
            Dock = DockStyle.Top,
            Height = 48,
            TextAlign = ContentAlignment.MiddleCenter,
            Text = "Drop files here to detect, scan with Microsoft Defender, sort, and open (same as right-click). Folders are ignored."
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

        _sponsorSpot = new SponsorSpotControl
        {
            Dock = DockStyle.Bottom,
            Height = 60,
            Margin = new Padding(8)
        };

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

        _convertButton = new Button
        {
            Text = "Convert…",
            AutoSize = true,
            Left = 140,
            Top = 38
        };
        _convertButton.Click += async (_, _) => await ConvertFilesAsync();

        _status = new Label
        {
            AutoSize = false,
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
            Left = 260,
            Top = 12,
            Height = 48,
            Width = 420,
            Text = "Ready."
        };

        bottom.Controls.Add(_watchCheck);
        bottom.Controls.Add(_undoButton);
        bottom.Controls.Add(_convertButton);
        bottom.Controls.Add(_status);

        // Dock order: later same-edge docks sit closer to the edge.
        Controls.Add(_list);
        Controls.Add(_hint);
        Controls.Add(_sponsorSpot);
        Controls.Add(bottom);
        Controls.Add(menu);

        // Child controls cover the client area; they must accept drops too.
        EnableFileDrop(this);
        EnableFileDrop(_hint);
        EnableFileDrop(_list);
        EnableFileDrop(_sponsorSpot);
        EnableFileDrop(bottom);
        EnableFileDrop(_status);
        FormClosed += OnFormClosed;
        Shown += OnShownLoadSponsor;

        if (watchDownloadsInitially || _embeddedWatcher is not null)
        {
            _watchCheck.Checked = _embeddedWatcher?.IsWatchingActive ?? watchDownloadsInitially;
        }
    }

    private MenuStrip BuildMenuStrip()
    {
        var menu = new MenuStrip { Dock = DockStyle.Top };
        var help = new ToolStripMenuItem("&Help");
        help.DropDownItems.Add(new ToolStripMenuItem("&About…", null, (_, _) => ShowAbout()));
        help.DropDownItems.Add(new ToolStripMenuItem("&Donate…", null, (_, _) => OpenDonate()));
        menu.Items.Add(help);
        return menu;
    }

    private void ShowAbout()
    {
        using var about = new AboutForm(() => _sponsorClient.ResolveDonateUrl());
        about.ShowDialog(this);
    }

    private void OpenDonate() =>
        SponsorConfigClient.OpenUrlInBrowser(_sponsorClient.ResolveDonateUrl());

    private void OnSuccessfulOpenOrConvert()
    {
        _donatePrompts.RecordSuccessfulActionAndMaybePrompt(
            owner: this,
            getDonateUrl: () => _sponsorClient.ResolveDonateUrl(),
            isScanning: false);
    }

    private async void OnShownLoadSponsor(object? sender, EventArgs e)
    {
        Shown -= OnShownLoadSponsor;
        try
        {
            var config = await _sponsorClient.LoadConfigAsync(_lifetime.Token).ConfigureAwait(true);
            if (_closing || IsDisposed)
            {
                return;
            }

            var spot = SponsorConfigParser.PickSpot(
                config?.Spots ?? Array.Empty<SponsorSpot>(),
                DateTimeOffset.UtcNow);

            Image? image = null;
            if (spot?.ImageUrl is not null)
            {
                var bytes = await _sponsorClient.LoadSpotImageAsync(spot, _lifetime.Token)
                    .ConfigureAwait(true);
                if (bytes is { Length: > 0 })
                {
                    try
                    {
                        // GDI+ keeps a reference to the stream; copy into an independent Bitmap
                        // before disposing the MemoryStream.
                        await using var ms = new MemoryStream(bytes);
                        using var loaded = Image.FromStream(ms);
                        image = new Bitmap(loaded);
                    }
                    catch
                    {
                        image = null;
                    }
                }
            }

            if (_closing || IsDisposed)
            {
                image?.Dispose();
                return;
            }

            _sponsorSpot.Apply(spot, image);
            image?.Dispose();
        }
        catch (OperationCanceledException)
        {
            // Form closed during load.
        }
        catch
        {
            if (!_closing && !IsDisposed)
            {
                _sponsorSpot.Apply(null, null);
            }
        }
    }

    private void EnableFileDrop(Control control)
    {
        control.AllowDrop = true;
        control.DragEnter += OnDragEnter;
        control.DragDrop += OnDragDrop;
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
        if (_closing || e.Data?.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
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
        if (_closing)
        {
            return;
        }

        try
        {
            await _queue.WaitAsync(_lifetime.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        try
        {
            if (_closing || IsDisposed)
            {
                return;
            }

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
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!_closing && !IsDisposed)
            {
                AppendRow(Path.GetFileName(path), "?", "—", ex.Message);
                SetStatus(ex.Message);
            }
        }
        finally
        {
            // Always release after a successful Wait. OnFormClosed must not Dispose
            // _queue — that was the crash: Release on a disposed SemaphoreSlim from
            // async void OnDragDrop during an in-flight scan.
            try
            {
                _queue.Release();
            }
            catch (ObjectDisposedException)
            {
                // Defensive: queue is intentionally kept alive for form lifetime.
            }
            catch (SemaphoreFullException)
            {
                // Already released / never acquired on this path.
            }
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

    private async Task ConvertFilesAsync()
    {
        using var open = new OpenFileDialog
        {
            Title = "SafeOpen — choose file(s) to convert",
            Multiselect = true,
            CheckFileExists = true
        };

        if (open.ShowDialog(this) != DialogResult.OK || open.FileNames.Length == 0)
        {
            return;
        }

        var paths = open.FileNames;
        var inputExt = ExtensionNormalizer.Normalize(Path.GetExtension(paths[0]));
        var outputs = paths.Length > 1
            ? (IReadOnlyList<string>)["pdf"]
            : _conversion.Registry.GetOutputExtensions(inputExt);

        if (outputs.Count == 0)
        {
            MessageBox.Show(
                this,
                $"No conversions are available for .{inputExt}.",
                "SafeOpen — Convert",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        var (target, keepMetadata, ok) = ConvertDialog.Prompt(this, outputs);
        if (!ok || string.IsNullOrWhiteSpace(target))
        {
            return;
        }

        _convertButton.Enabled = false;
        try
        {
            SetStatus($"Converting to .{target}…");
            var progress = new Progress<ConversionProgress>(p => SetStatus(p.Message));
            var result = await _conversion.ConvertAsync(
                    paths,
                    target,
                    keepMetadata: keepMetadata,
                    owner: this,
                    progress: progress)
                .ConfigureAwait(true);

            if (!result.Success)
            {
                MessageBox.Show(
                    this,
                    result.ErrorMessage ?? "Conversion failed.",
                    "SafeOpen — Convert",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                SetStatus(result.ErrorMessage ?? "Conversion failed.");
                return;
            }

            var dest = string.Join("; ", result.OutputPaths.Select(Path.GetFileName));
            AppendRow(
                Path.GetFileName(paths[0]),
                inputExt,
                "Converted",
                dest);
            SetStatus($"Converted → {result.OutputPaths[0]}");
        }
        finally
        {
            _convertButton.Enabled = true;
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
        RunOnUi(() =>
        {
            var name = Path.GetFileName(e.FilePath);
            _lastNotifiedPath = e.FilePath;
            var verdict = e.Verdict ?? OpenVerdict.Warn;
            if (_ownedTray is not null)
            {
                TrayBalloon.ShowScanResult(_ownedTray, e.FilePath, verdict);
            }

            AppendRow(name, e.Result.DetectedType ?? "?", verdict.ToString(), "Watched (not opened).");
            SetStatus($"Scanned download: {name} → {verdict}");
        });
    }

    private void AppendRow(string file, string type, string verdict, string destination)
    {
        RunOnUi(() =>
        {
            var item = new ListViewItem(file);
            item.SubItems.Add(type);
            item.SubItems.Add(verdict);
            item.SubItems.Add(destination);
            _list.Items.Add(item);
            item.EnsureVisible();
        });
    }

    private void SetStatus(string text) =>
        RunOnUi(() => _status.Text = text);

    private void RunOnUi(Action action)
    {
        if (InvokeRequired)
        {
            BeginInvoke(action);
        }
        else
        {
            action();
        }
    }

    private void OnFormClosed(object? sender, FormClosedEventArgs e)
    {
        _closing = true;
        _lifetime.Cancel();

        // When hosted by the tray context, closing the window leaves the tray running.
        if (_embeddedWatcher is null)
        {
            StopOwnedWatcher();
        }

        _sponsorClient.Dispose();

        // Do not dispose _queue here — an in-flight EnqueueFileAsync may still Release.
        _lifetime.Dispose();
    }
}
