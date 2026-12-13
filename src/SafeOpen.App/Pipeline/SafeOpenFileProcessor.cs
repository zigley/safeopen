using SafeOpen.App.Launching;
using SafeOpen.App.Licensing;
using SafeOpen.App.Scanning;
using SafeOpen.App.Ui;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Detection;
using SafeOpen.Core.Hashing;
using SafeOpen.Core.Licensing;
using SafeOpen.Core.Models;
using SafeOpen.Core.Routing;
using SafeOpen.Core.Rules;
using SafeOpen.Core.Scanning;
using SafeOpen.Core.Security;
using SafeOpen.Core.Sorting;
using SafeOpen.Core.VirusTotal;
using SafeOpen.Core.Watching;

namespace SafeOpen.App.Pipeline;

/// <summary>
/// Shared detect → scan → warn → sort → open pipeline used by CLI, drag-drop, and watcher click-through.
/// </summary>
internal sealed class SafeOpenFileProcessor
{
    public const int LicenseDeniedExitCode = 6;

    private readonly IFileSignatureDetector _detector;
    private readonly IRulesStore _rulesStore;
    private readonly IFileRouter _router;
    private readonly IAppLauncher _launcher;
    private readonly IApiKeyStore _keyStore;
    private readonly IFileSorter _sorter;
    private readonly IMoveLog _moveLog;
    private readonly IFileHasher _hasher;
    private readonly IDefenderScanner _defender;
    private readonly Func<IVirusTotalClient> _virusTotalFactory;
    private readonly SlidingWindowRateLimiter? _virusTotalRateLimiter;
    private readonly ILicenseService _license;

    public SafeOpenFileProcessor(
        IFileSignatureDetector? detector = null,
        IRulesStore? rulesStore = null,
        IFileRouter? router = null,
        IAppLauncher? launcher = null,
        IApiKeyStore? keyStore = null,
        IFileSorter? sorter = null,
        IMoveLog? moveLog = null,
        IFileHasher? hasher = null,
        IDefenderScanner? defender = null,
        Func<IVirusTotalClient>? virusTotalFactory = null,
        SlidingWindowRateLimiter? virusTotalRateLimiter = null,
        ILicenseService? license = null)
    {
        _detector = detector ?? new FileSignatureDetector();
        _rulesStore = rulesStore ?? new JsonRulesStore();
        _router = router ?? new FileRouter();
        _launcher = launcher ?? new ProcessAppLauncher();
        _keyStore = keyStore ?? new DpapiApiKeyStore();
        _sorter = sorter ?? new FileSorter();
        _moveLog = moveLog ?? new JsonLinesMoveLog();
        _hasher = hasher ?? new Sha256FileHasher();
        _defender = defender ?? new DefenderScanner();
        _virusTotalFactory = virusTotalFactory
                             ?? (() => VirusTotalClient.Create(_keyStore.GetVirusTotalApiKeyAsync));
        _virusTotalRateLimiter = virusTotalRateLimiter;
        _license = license ?? LicenseServices.Current;
    }
    /// <summary>Creates a processor whose VirusTotal lookups share a 4/min free-tier limiter.</summary>
    public static SafeOpenFileProcessor CreateForWatcher() =>
        new(virusTotalRateLimiter: SlidingWindowRateLimiter.ForVirusTotalFreeTier());

    /// <summary>
    /// Full right-click / drop pipeline: detect, scan, warn dialog, sort, open.
    /// </summary>
    public async Task<FileProcessResult> ProcessAsync(
        string filePath,
        IWin32Window? owner = null,
        bool sortEnabled = true,
        bool promptForSubscription = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            return NotFound(filePath);
        }

        filePath = Path.GetFullPath(filePath);

        var licenseDenied = await EnsureLicenseAsync(
                filePath,
                owner,
                promptForSubscription,
                cancellationToken)
            .ConfigureAwait(false);
        if (licenseDenied is not null)
        {
            return licenseDenied;
        }

        var rulesResult = await _rulesStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        var signature = await _detector.DetectAsync(filePath, cancellationToken).ConfigureAwait(false);
        var route = await _router.DecideAsync(filePath, signature, rulesResult.Rules, cancellationToken)
            .ConfigureAwait(false);

        var scan = await ScanAsync(filePath, signature.IsHighRiskMismatch, useRateLimit: false, cancellationToken)
            .ConfigureAwait(false);

        return await OpenAfterScanAsync(
                scan,
                signature,
                route,
                rulesResult.Rules,
                sortEnabled,
                owner,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Watcher path: detect + scan only. Never sorts, opens, or shows a modal dialog.
    /// VirusTotal lookups are rate-limited when a limiter was supplied; Defender still runs immediately.
    /// </summary>
    public async Task<FileProcessResult> ScanOnlyAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            return NotFound(filePath);
        }

        filePath = Path.GetFullPath(filePath);

        // Watcher never auto-opens; also skip scan/sort when subscription has lapsed.
        var licenseDenied = await EnsureLicenseAsync(
                filePath,
                owner: null,
                promptForSubscription: false,
                cancellationToken)
            .ConfigureAwait(false);
        if (licenseDenied is not null)
        {
            return licenseDenied;
        }

        var signature = await _detector.DetectAsync(filePath, cancellationToken).ConfigureAwait(false);
        var scan = await ScanAsync(
                filePath,
                signature.IsHighRiskMismatch,
                useRateLimit: true,
                cancellationToken)
            .ConfigureAwait(false);

        return CreateResult(
            filePath,
            signature,
            scan,
            message: scan.Summary,
            exitCode: 0);
    }

    private async Task<FileProcessResult?> EnsureLicenseAsync(
        string filePath,
        IWin32Window? owner,
        bool promptForSubscription,
        CancellationToken cancellationToken)
    {
        var evaluation = await _license.EvaluateAsync(cancellationToken).ConfigureAwait(false);
        if (evaluation.AllowsFeatures)
        {
            return null;
        }

        if (promptForSubscription)
        {
            // EnsureAccessAsync marshals ShowDialog onto the UI/STA thread.
            var granted = await SubscriptionRequiredForm.EnsureAccessAsync(owner, _license, cancellationToken)
                .ConfigureAwait(false);
            if (granted)
            {
                return null;
            }
        }

        return new FileProcessResult
        {
            FilePath = filePath,
            Blocked = true,
            Canceled = true,
            Message = evaluation.Summary,
            ExitCode = LicenseDeniedExitCode
        };
    }
    public async Task<(bool Success, string Message)> UndoLastMoveAsync(
        CancellationToken cancellationToken = default)
    {
        var result = await _moveLog.UndoLastAsync(cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            return (false, result.Error ?? "Undo failed.");
        }

        return (true, $"Undone: {result.Record!.DestinationPath}  →  {result.Record.SourcePath}");
    }

    private async Task<ScanResult> ScanAsync(
        string filePath,
        bool isHighRiskMismatch,
        bool useRateLimit,
        CancellationToken cancellationToken)
    {
        var inner = _virusTotalFactory();
        IVirusTotalClient vt = inner;
        if (useRateLimit)
        {
            var limiter = _virusTotalRateLimiter ?? SlidingWindowRateLimiter.ForVirusTotalFreeTier();
            vt = new RateLimitedVirusTotalClient(inner, limiter);
        }

        try
        {
            var scanner = new FileScanner(_hasher, _defender, vt);
            return await scanner.ScanAsync(filePath, isHighRiskMismatch, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            if (inner is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
    }

    private async Task<FileProcessResult> OpenAfterScanAsync(
        ScanResult scan,
        FileSignatureResult signature,
        RouteDecision route,
        SafeOpenRules rules,
        bool sortEnabled,
        IWin32Window? owner,
        CancellationToken cancellationToken)
    {
        switch (scan.Verdict)
        {
            case OpenVerdict.Clean:
                if (!route.AllowAutoOpen || route.Kind == RouteKind.DoNotOpen)
                {
                    return CreateResult(
                        scan.FilePath,
                        signature,
                        scan,
                        message: route.Reason ?? "Refusing to open this file automatically.",
                        exitCode: 3);
                }

                return await SortThenLaunchAsync(
                        route,
                        signature,
                        scan,
                        rules,
                        sortEnabled,
                        forceOpen: false,
                        cancellationToken)
                    .ConfigureAwait(false);

            case OpenVerdict.Warn:
            {
                var dialog = ShowWarningDialog(owner, scan);
                if (dialog != DialogResult.Yes)
                {
                    return CreateResult(
                        scan.FilePath,
                        signature,
                        scan,
                        message: "Open canceled.",
                        exitCode: 4,
                        canceled: true);
                }

                return await SortThenLaunchAsync(
                        route,
                        signature,
                        scan,
                        rules,
                        sortEnabled,
                        forceOpen: true,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            case OpenVerdict.Block:
                ShowWarningDialog(owner, scan);
                return CreateResult(
                    scan.FilePath,
                    signature,
                    scan,
                    message: "Blocked: file was not opened.",
                    exitCode: 5,
                    blocked: true);

            default:
            {
                OpenVerdict unused = scan.Verdict;
                throw new ArgumentOutOfRangeException(nameof(scan), unused, "Unknown verdict.");
            }
        }
    }

    private async Task<FileProcessResult> SortThenLaunchAsync(
        RouteDecision route,
        FileSignatureResult signature,
        ScanResult scan,
        SafeOpenRules rules,
        bool sortEnabled,
        bool forceOpen,
        CancellationToken cancellationToken)
    {
        var openRoute = route;
        string? destination = null;
        var plan = _sorter.PlanMove(route.FilePath, route, rules, sortEnabled);

        if (plan.ShouldMove)
        {
            try
            {
                var move = await _sorter.ExecuteMoveAsync(plan, cancellationToken).ConfigureAwait(false);
                if (move is not null)
                {
                    await _moveLog.AppendAsync(move, cancellationToken).ConfigureAwait(false);
                    destination = move.DestinationPath;
                    openRoute = WithFilePath(route, move.DestinationPath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                destination = null;
                _ = ex;
            }
        }

        try
        {
            await _launcher.LaunchAsync(openRoute, forceOpen, cancellationToken).ConfigureAwait(false);
            return CreateResult(
                scan.FilePath,
                signature,
                scan,
                message: forceOpen ? "Opened (user confirmed)." : "Opened.",
                exitCode: 0,
                destinationPath: destination ?? openRoute.FilePath,
                opened: true);
        }
        catch (Exception ex)
        {
            return CreateResult(
                scan.FilePath,
                signature,
                scan,
                message: $"Failed to open: {ex.Message}",
                exitCode: 1,
                destinationPath: destination);
        }
    }

    private static FileProcessResult NotFound(string filePath) =>
        new()
        {
            FilePath = filePath,
            Message = "File not found.",
            ExitCode = 1
        };

    private static FileProcessResult CreateResult(
        string filePath,
        FileSignatureResult signature,
        ScanResult scan,
        string? message,
        int exitCode,
        string? destinationPath = null,
        bool opened = false,
        bool canceled = false,
        bool blocked = false) =>
        new()
        {
            FilePath = filePath,
            DetectedType = signature.DetectedType ?? signature.ClaimedType,
            ClaimedType = signature.ClaimedType,
            Verdict = scan.Verdict,
            DestinationPath = destinationPath,
            Opened = opened,
            Canceled = canceled,
            Blocked = blocked,
            Message = message,
            Scan = scan,
            Signature = signature,
            ExitCode = exitCode
        };

    private static RouteDecision WithFilePath(RouteDecision route, string newPath) =>
        new()
        {
            FilePath = newPath,
            Kind = route.Kind,
            ApplicationPath = route.ApplicationPath,
            TargetFolder = route.TargetFolder,
            AllowAutoOpen = route.AllowAutoOpen,
            AllowAutoSort = route.AllowAutoSort,
            Reason = route.Reason
        };

    private static DialogResult ShowWarningDialog(IWin32Window? owner, ScanResult scan)
    {
        if (owner is Control control && control.IsHandleCreated && control.InvokeRequired)
        {
            return (DialogResult)control.Invoke(() => ScanWarningDialog.Show(owner, scan));
        }

        return ScanWarningDialog.Show(owner, scan);
    }
}
