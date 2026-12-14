using SafeOpen.App.Launching;
using SafeOpen.App.Licensing;
using SafeOpen.App.Packaging;
using SafeOpen.App.Pipeline;
using SafeOpen.App.Registry;
using SafeOpen.App.Scanning;
using SafeOpen.App.Ui;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Autostart;
using SafeOpen.Core.ContextMenu;
using SafeOpen.Core.Detection;
using SafeOpen.Core.Extensions;
using SafeOpen.Core.Hashing;
using SafeOpen.Core.Licensing;
using SafeOpen.Core.Models;
using SafeOpen.Core.Packaging;
using SafeOpen.Core.Paths;
using SafeOpen.Core.Routing;
using SafeOpen.Core.Rules;
using SafeOpen.Core.Scanning;
using SafeOpen.Core.Security;
using SafeOpen.Core.Sorting;
using SafeOpen.Core.Versioning;
using SafeOpen.Core.VirusTotal;

namespace SafeOpen.App.Cli;

/// <summary>
/// CLI: SafeOpen.exe [--dry-run] [--scan] [--no-sort] &lt;file&gt;
///      | --convert &lt;file&gt; --to &lt;ext&gt; [--out &lt;dir&gt;] [--keep-metadata]
///      | --set-vt-key | --install | --uninstall | --undo [--list]
///      | --autostart on|off | --license-status | --version | --watch (handled in Program)
/// </summary>
internal static class SafeOpenCli
{
    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        if (!TryParseArgs(args, out var options, out var parseError, out var showHelp))
        {
            if (showHelp)
            {
                PrintUsage();
                return 0;
            }

            if (!string.IsNullOrWhiteSpace(parseError))
            {
                Console.Error.WriteLine(parseError);
            }

            PrintUsage();
            return 2;
        }

        if (options.ShowVersion)
        {
            Console.WriteLine(SafeOpenVersion.GetDisplayVersion());
            return 0;
        }

        if (options.ShowLicenseStatus)
        {
            return await PrintLicenseStatusAsync(cancellationToken).ConfigureAwait(false);
        }

        if (options.Convert is not null)
        {
            return await ConvertCli.RunAsync(options.Convert, cancellationToken).ConfigureAwait(false);
        }

        if (options.Install)
        {
            // ConfigureAwait(false): packaged startup-task WinRT must not resume on the blocked STA.
            return await InstallContextMenuAsync(cancellationToken).ConfigureAwait(false);
        }

        if (options.Uninstall)
        {
            return await UninstallContextMenuAsync(cancellationToken).ConfigureAwait(false);
        }

        if (options.Autostart is not null)
        {
            return await SetAutostartAsync(options.Autostart.Value, cancellationToken).ConfigureAwait(false);
        }

        if (options.Undo)
        {
            return await RunUndoAsync(options.UndoList, cancellationToken).ConfigureAwait(false);
        }

        if (options.SetVtKey)
        {
            return await SetVirusTotalKeyAsync(cancellationToken).ConfigureAwait(false);
        }

        if (!File.Exists(options.FilePath))
        {
            Console.Error.WriteLine($"File not found: {options.FilePath}");
            return 1;
        }

        var licenseGate = await EnsureLicensedForFileOpsAsync(cancellationToken).ConfigureAwait(false);
        if (licenseGate is not null)
        {
            return licenseGate.Value;
        }

        var filePath = Path.GetFullPath(options.FilePath);
        IFileSignatureDetector detector = new FileSignatureDetector();
        IRulesStore rulesStore = new JsonRulesStore();
        IFileRouter router = new FileRouter();
        IAppLauncher launcher = new ProcessAppLauncher();
        IApiKeyStore keyStore = new DpapiApiKeyStore();
        IFileSorter sorter = new FileSorter();
        IMoveLog moveLog = new JsonLinesMoveLog();

        var rulesResult = await rulesStore.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (rulesResult.Error is not null)
        {
            Console.Error.WriteLine($"rules.json warning: {rulesResult.Error}");
            Console.Error.WriteLine("Using built-in defaults.");
        }
        else if (rulesResult.WroteDefaults)
        {
            Console.WriteLine($"Wrote default rules to: {((JsonRulesStore)rulesStore).RulesPath}");
        }

        var signature = await detector.DetectAsync(filePath, cancellationToken).ConfigureAwait(false);
        var route = await router.DecideAsync(filePath, signature, rulesResult.Rules, cancellationToken)
            .ConfigureAwait(false);

        PrintDecision(signature, route);

        var sortEnabled = !options.NoSort;
        var sortPlan = sorter.PlanMove(filePath, route, rulesResult.Rules, sortEnabled);
        PrintSortPlan(sortPlan);

        var shouldScan = !options.DryRun || options.ForceScan;
        ScanResult? scan = null;

        if (shouldScan)
        {
            scan = await RunScanAsync(filePath, signature.IsHighRiskMismatch, keyStore, cancellationToken)
                .ConfigureAwait(false);
            PrintScan(scan);
        }
        else
        {
            Console.WriteLine("Scan:      skipped (dry-run without --scan)");
        }

        if (options.DryRun)
        {
            Console.WriteLine(options.ForceScan
                ? "Dry run: scanned; not sorting or opening the file."
                : "Dry run: not sorting or opening the file.");
            return 0;
        }

        // Live open path: scan first, then decide.
        scan ??= await RunScanAsync(filePath, signature.IsHighRiskMismatch, keyStore, cancellationToken)
            .ConfigureAwait(false);

        return await OpenAfterScanAsync(
                scan,
                route,
                rulesResult.Rules,
                sorter,
                moveLog,
                sortEnabled,
                launcher,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task<int> InstallContextMenuAsync(CancellationToken cancellationToken)
    {
        var environment = PackageEnvironment.Instance;
        var installer = CreateContextMenuInstaller(environment);

        if (installer.UsesManifestRegistration)
        {
            await installer.InstallAsync(executablePath: "unused", cancellationToken).ConfigureAwait(false);
            Console.WriteLine(
                "Packaged install: the 'Safe Open' context menu is declared in the MSIX manifest "
                + $"(IExplorerCommand CLSID {SafeOpenPaths.ExplorerCommandClsid}).");
            Console.WriteLine("No HKCU shell verb was written. Uninstall the package to remove it.");
            return 0;
        }

        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            Console.Error.WriteLine("Could not determine the current SafeOpen.exe path.");
            return 1;
        }

        await installer.InstallAsync(exePath, cancellationToken).ConfigureAwait(false);
        Console.WriteLine($"Installed per-user 'Safe Open' and 'Convert with SafeOpen…' menus for: {exePath}");
        Console.WriteLine("On Windows 11 they appear under 'Show more options' (Shift+F10).");
        return 0;
    }

    private static async Task<int> UninstallContextMenuAsync(CancellationToken cancellationToken)
    {
        var environment = PackageEnvironment.Instance;
        var registry = new WindowsRegistry();
        var installer = CreateContextMenuInstaller(environment, registry);
        await installer.UninstallAsync(cancellationToken).ConfigureAwait(false);

        if (installer.UsesManifestRegistration)
        {
            Console.WriteLine(
                "Packaged uninstall: context menu stays until the MSIX package is removed.");
        }
        else
        {
            Console.WriteLine("Removed SafeOpen context menu keys (HKCU only).");
        }

        var autostart = CreateAutostartInstaller(environment, registry);
        try
        {
            await autostart.DisableAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }

        Console.WriteLine(
            autostart.UsesStartupTask
                ? "Disabled SafeOpen startup task (if it was enabled)."
                : "Removed SafeOpen autostart Run value (if present).");
        return 0;
    }

    private static async Task<int> SetAutostartAsync(bool enable, CancellationToken cancellationToken)
    {
        var environment = PackageEnvironment.Instance;
        var installer = CreateAutostartInstaller(environment);

        if (installer.UsesStartupTask)
        {
            try
            {
                if (enable)
                {
                    await installer.EnableAsync(executablePath: "unused", cancellationToken)
                        .ConfigureAwait(false);
                    Console.WriteLine(
                        $"Autostart enabled via MSIX startup task '{SafeOpenPaths.StartupTaskId}'.");
                    Console.WriteLine(
                        "Windows launches SafeOpen at sign-in; the app starts the Downloads watcher.");
                }
                else
                {
                    await installer.DisableAsync(cancellationToken).ConfigureAwait(false);
                    Console.WriteLine(
                        $"Autostart disabled (startup task '{SafeOpenPaths.StartupTaskId}').");
                }
            }
            catch (InvalidOperationException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }

            return 0;
        }

        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            Console.Error.WriteLine("Could not determine the current SafeOpen.exe path.");
            return 1;
        }

        if (enable)
        {
            await installer.EnableAsync(exePath, cancellationToken).ConfigureAwait(false);
            Console.WriteLine($"Autostart enabled: \"{exePath}\" --watch");
            Console.WriteLine(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Run\SafeOpen");
        }
        else
        {
            await installer.DisableAsync(cancellationToken).ConfigureAwait(false);
            Console.WriteLine("Autostart disabled (SafeOpen Run value removed).");
        }

        return 0;
    }

    private static ContextMenuInstaller CreateContextMenuInstaller(
        IRuntimeEnvironment environment,
        IRegistry? registry = null) =>
        new(registry ?? new WindowsRegistry(), environment);

    private static AutostartInstaller CreateAutostartInstaller(
        IRuntimeEnvironment environment,
        IRegistry? registry = null)
    {
        IStartupTaskController? startup = environment.IsPackaged
            ? new WinRtStartupTaskController()
            : null;
        return new AutostartInstaller(registry ?? new WindowsRegistry(), environment, startup);
    }

    private static async Task<int> RunUndoAsync(bool listOnly, CancellationToken cancellationToken)
    {
        IMoveLog moveLog = new JsonLinesMoveLog();

        if (listOnly)
        {
            var recent = await moveLog.ListRecentAsync(20, cancellationToken).ConfigureAwait(false);
            if (recent.Count == 0)
            {
                Console.WriteLine("No recorded moves.");
                return 0;
            }

            Console.WriteLine($"Last {recent.Count} move(s) (newest first):");
            foreach (var entry in recent)
            {
                var flag = entry.Undone ? "undone" : "active";
                Console.WriteLine(
                    $"{entry.MovedAtUtc:u}  [{flag}]  {entry.SourcePath}  ->  {entry.DestinationPath}");
            }

            return 0;
        }

        var result = await moveLog.UndoLastAsync(cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            Console.Error.WriteLine(result.Error ?? "Undo failed.");
            return 1;
        }

        Console.WriteLine($"Undone: {result.Record!.DestinationPath}  ->  {result.Record.SourcePath}");
        return 0;
    }

    private static async Task<ScanResult> RunScanAsync(
        string filePath,
        bool isHighRiskMismatch,
        IApiKeyStore keyStore,
        CancellationToken cancellationToken)
    {
        IFileHasher hasher = new Sha256FileHasher();
        IDefenderScanner defender = new DefenderScanner();
        using var vt = VirusTotalClient.Create(keyStore.GetVirusTotalApiKeyAsync);
        var scanner = new FileScanner(hasher, defender, vt);
        return await scanner.ScanAsync(filePath, isHighRiskMismatch, cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task<int> OpenAfterScanAsync(
        ScanResult scan,
        RouteDecision route,
        SafeOpenRules rules,
        IFileSorter sorter,
        IMoveLog moveLog,
        bool sortEnabled,
        IAppLauncher launcher,
        CancellationToken cancellationToken)
    {
        switch (scan.Verdict)
        {
            case OpenVerdict.Clean:
                if (!route.AllowAutoOpen || route.Kind == RouteKind.DoNotOpen)
                {
                    Console.Error.WriteLine(route.Reason ?? "Refusing to open this file automatically.");
                    return 3;
                }

                return await SortThenLaunchAsync(
                        route,
                        rules,
                        sorter,
                        moveLog,
                        sortEnabled,
                        launcher,
                        forceOpen: false,
                        cancellationToken)
                    .ConfigureAwait(false);

            case OpenVerdict.Warn:
            {
                var result = ScanWarningDialog.Show(owner: null, scan);
                if (result != DialogResult.Yes)
                {
                    Console.WriteLine("Open canceled.");
                    return 4;
                }

                return await SortThenLaunchAsync(
                        route,
                        rules,
                        sorter,
                        moveLog,
                        sortEnabled,
                        launcher,
                        forceOpen: true,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            case OpenVerdict.Block:
                // Never sort or open blocked files.
                ScanWarningDialog.Show(owner: null, scan);
                Console.Error.WriteLine("Blocked: file was not opened.");
                return 5;

            default:
            {
                OpenVerdict unused = scan.Verdict;
                throw new ArgumentOutOfRangeException(nameof(scan), unused, "Unknown verdict.");
            }
        }
    }

    private static async Task<int> SortThenLaunchAsync(
        RouteDecision route,
        SafeOpenRules rules,
        IFileSorter sorter,
        IMoveLog moveLog,
        bool sortEnabled,
        IAppLauncher launcher,
        bool forceOpen,
        CancellationToken cancellationToken)
    {
        var openRoute = route;
        var plan = sorter.PlanMove(route.FilePath, route, rules, sortEnabled);

        if (plan.ShouldMove)
        {
            try
            {
                var move = await sorter.ExecuteMoveAsync(plan, cancellationToken).ConfigureAwait(false);
                if (move is not null)
                {
                    await moveLog.AppendAsync(move, cancellationToken).ConfigureAwait(false);
                    Console.WriteLine($"Sorted:    {move.SourcePath}  ->  {move.DestinationPath}");
                    openRoute = WithFilePath(route, move.DestinationPath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Sort failed: {ex.Message}");
                Console.WriteLine("Opening in place.");
            }
        }
        else if (!string.IsNullOrWhiteSpace(plan.ReasonSkipped)
                 && sortEnabled
                 && rules.AutoSortEnabled)
        {
            // Keep quiet for intentional skips (already in folder / no target); note when useful.
            if (!plan.ReasonSkipped.Contains("already in its target", StringComparison.OrdinalIgnoreCase)
                && !plan.ReasonSkipped.Contains("No sort folder", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine($"Sort:      skipped ({plan.ReasonSkipped})");
            }
        }

        return await TryLaunchAsync(launcher, openRoute, forceOpen, cancellationToken)
            .ConfigureAwait(false);
    }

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

    private static async Task<int> TryLaunchAsync(
        IAppLauncher launcher,
        RouteDecision route,
        bool forceOpen,
        CancellationToken cancellationToken)
    {
        try
        {
            await launcher.LaunchAsync(route, forceOpen, cancellationToken).ConfigureAwait(false);
            Console.WriteLine(forceOpen ? "Opened (user confirmed)." : "Opened.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed to open: {ex.Message}");
            return 1;
        }
    }

    private static async Task<int> SetVirusTotalKeyAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("Enter VirusTotal API key (input hidden). Leave empty to cancel.");
        Console.Write("API key: ");
        var key = ReadHiddenLine();
        Console.WriteLine();

        if (string.IsNullOrWhiteSpace(key))
        {
            Console.WriteLine("Canceled; existing key unchanged.");
            return 1;
        }

        IApiKeyStore store = new DpapiApiKeyStore();
        await store.SetVirusTotalApiKeyAsync(key.Trim(), cancellationToken).ConfigureAwait(false);
        Console.WriteLine($"VirusTotal API key saved to: {((DpapiApiKeyStore)store).KeyPath}");
        Console.WriteLine("The key is protected with Windows DPAPI (CurrentUser).");
        return 0;
    }

    private static async Task<int> PrintLicenseStatusAsync(CancellationToken cancellationToken)
    {
        var license = LicenseServices.Current;
        var evaluation = await license.EvaluateAsync(cancellationToken).ConfigureAwait(false);
        Console.WriteLine(LicenseServices.FormatStatusLine(evaluation, license));
        return evaluation.AllowsFeatures ? 0 : SafeOpenFileProcessor.LicenseDeniedExitCode;
    }

    /// <summary>
    /// Gates scan/open/sort for packaged builds. Shows the Subscribe dialog when access is denied.
    /// </summary>
    private static async Task<int?> EnsureLicensedForFileOpsAsync(CancellationToken cancellationToken)
    {
        var license = LicenseServices.Current;
        if (!license.LicensingRequired)
        {
            return null;
        }

        var evaluation = await license.EvaluateAsync(cancellationToken).ConfigureAwait(false);
        if (evaluation.AllowsFeatures)
        {
            return null;
        }

        Console.Error.WriteLine(evaluation.Summary);
        Console.Error.WriteLine("Opening subscription dialog…");

        // Right-click / CLI file path: offer Subscribe UI (Store purchase requires a window HWND).
        ApplicationConfiguration.Initialize();
        var granted = await SubscriptionRequiredForm.EnsureAccessAsync(owner: null, license, cancellationToken)
            .ConfigureAwait(true);
        if (granted)
        {
            return null;
        }

        Console.Error.WriteLine(
            "Subscription required. Run SafeOpen.exe --license-status or use Subscribe in the UI.");
        return SafeOpenFileProcessor.LicenseDeniedExitCode;
    }
    /// <summary>
    /// Reads a line without echoing characters. Never logs the value.
    /// </summary>
    internal static string ReadHiddenLine()
    {
        var buffer = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                break;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (buffer.Length > 0)
                {
                    buffer.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                buffer.Append(key.KeyChar);
            }
        }

        return buffer.ToString();
    }

    internal static bool TryParseArgs(
        string[] args,
        out CliOptions options,
        out string? error,
        out bool showHelp)
    {
        options = new CliOptions();
        error = null;
        showHelp = false;

        if (args.Length == 0)
        {
            error = "No file specified.";
            return false;
        }

        var positional = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];

            if (string.Equals(arg, "--dry-run", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "-n", StringComparison.OrdinalIgnoreCase))
            {
                options.DryRun = true;
                continue;
            }

            if (string.Equals(arg, "--scan", StringComparison.OrdinalIgnoreCase))
            {
                options.ForceScan = true;
                continue;
            }

            if (string.Equals(arg, "--no-sort", StringComparison.OrdinalIgnoreCase))
            {
                options.NoSort = true;
                continue;
            }

            if (string.Equals(arg, "--set-vt-key", StringComparison.OrdinalIgnoreCase))
            {
                options.SetVtKey = true;
                continue;
            }

            if (SafeOpenVersion.IsVersionFlag(arg))
            {
                options.ShowVersion = true;
                continue;
            }

            if (string.Equals(arg, "--install", StringComparison.OrdinalIgnoreCase))
            {
                options.Install = true;
                continue;
            }

            if (string.Equals(arg, "--uninstall", StringComparison.OrdinalIgnoreCase))
            {
                options.Uninstall = true;
                continue;
            }

            if (string.Equals(arg, "--undo", StringComparison.OrdinalIgnoreCase))
            {
                options.Undo = true;
                continue;
            }

            if (string.Equals(arg, "--license-status", StringComparison.OrdinalIgnoreCase))
            {
                options.ShowLicenseStatus = true;
                continue;
            }

            if (string.Equals(arg, "--convert", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    error = "--convert requires a file path.";
                    return false;
                }

                i++;
                options.Convert ??= new ConvertCli.ConvertOptions();
                options.Convert.SourcePaths.Add(args[i]);
                continue;
            }

            if (string.Equals(arg, "--to", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    error = "--to requires a target extension (e.g. jpg or .png).";
                    return false;
                }

                i++;
                options.Convert ??= new ConvertCli.ConvertOptions();
                options.Convert.TargetExtension = ExtensionNormalizer.Normalize(args[i]);
                continue;
            }

            if (string.Equals(arg, "--out", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    error = "--out requires a directory path.";
                    return false;
                }

                i++;
                options.Convert ??= new ConvertCli.ConvertOptions();
                options.Convert.OutputDirectory = args[i];
                continue;
            }

            if (string.Equals(arg, "--keep-metadata", StringComparison.OrdinalIgnoreCase))
            {
                options.Convert ??= new ConvertCli.ConvertOptions();
                options.Convert.KeepMetadata = true;
                continue;
            }

            if (string.Equals(arg, "--list", StringComparison.OrdinalIgnoreCase))
            {
                options.UndoList = true;
                continue;
            }

            if (string.Equals(arg, "--watch", StringComparison.OrdinalIgnoreCase))
            {
                error = "--watch starts the tray watcher and cannot be combined with other options.";
                return false;
            }
            if (string.Equals(arg, "--autostart", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    error = "--autostart requires on or off.";
                    return false;
                }

                i++;
                var mode = args[i];
                if (string.Equals(mode, "on", StringComparison.OrdinalIgnoreCase))
                {
                    options.Autostart = true;
                    continue;
                }

                if (string.Equals(mode, "off", StringComparison.OrdinalIgnoreCase))
                {
                    options.Autostart = false;
                    continue;
                }

                error = "--autostart requires on or off.";
                return false;
            }

            if (string.Equals(arg, "--help", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "-h", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "/?", StringComparison.OrdinalIgnoreCase))
            {
                showHelp = true;
                return false;
            }

            if (arg.StartsWith('-'))
            {
                error = $"Unknown option: {arg}";
                return false;
            }

            positional.Add(arg);
        }

        var exclusiveFlags = new[]
        {
            options.SetVtKey,
            options.Install,
            options.Uninstall,
            options.Undo,
            options.ShowVersion,
            options.ShowLicenseStatus,
            options.Autostart is not null,
            options.Convert is not null
        }.Count(f => f);

        if (exclusiveFlags > 1)
        {
            error =
                "--convert, --install, --uninstall, --undo, --autostart, --version, --license-status, and --set-vt-key cannot be combined.";
            return false;
        }

        if (options.ShowVersion || options.ShowLicenseStatus)
        {
            if (positional.Count > 0 || options.DryRun || options.ForceScan || options.NoSort || options.UndoList)
            {
                error = "That status command cannot be combined with a file path or other options.";
                return false;
            }

            return true;
        }

        if (options.Convert is not null)
        {
            if (positional.Count > 0 || options.DryRun || options.ForceScan || options.NoSort || options.UndoList)
            {
                error = "--convert cannot be combined with open/dry-run options.";
                return false;
            }

            if (options.Convert.SourcePaths.Count == 0)
            {
                error = "--convert requires at least one file path.";
                return false;
            }

            return true;
        }

        if (options.Install || options.Uninstall || options.SetVtKey || options.Autostart is not null)
        {
            if (positional.Count > 0 || options.DryRun || options.ForceScan || options.NoSort || options.UndoList)
            {
                error = "That command cannot be combined with a file path or other options.";
                return false;
            }

            return true;
        }
        if (options.Undo)
        {
            if (positional.Count > 0 || options.DryRun || options.ForceScan || options.NoSort)
            {
                error = "--undo only accepts an optional --list.";
                return false;
            }

            return true;
        }

        if (options.UndoList)
        {
            error = "--list requires --undo.";
            return false;
        }

        if (positional.Count != 1)
        {
            error = "Expected exactly one file path.";
            return false;
        }

        options.FilePath = positional[0];
        return true;
    }

    private static void PrintDecision(FileSignatureResult signature, RouteDecision route)
    {
        Console.WriteLine($"File:      {signature.FilePath}");
        Console.WriteLine($"Extension: .{signature.Extension}");
        Console.WriteLine($"Claimed:   {signature.ClaimedType}");
        Console.WriteLine($"Detected:  {signature.DetectedType ?? "(none)"}");
        Console.WriteLine($"Mismatch:  {signature.IsMismatch}"
                          + (signature.IsHighRiskMismatch ? " (HIGH RISK)" : string.Empty));
        if (!string.IsNullOrWhiteSpace(signature.WarningMessage))
        {
            Console.WriteLine($"Warning:   {signature.WarningMessage}");
        }

        Console.WriteLine($"Route:     {route.Kind}");
        Console.WriteLine($"Opener:    {DescribeOpener(route)}");
        Console.WriteLine($"Sort to:   {route.TargetFolder ?? "(none)"}");
        Console.WriteLine($"Auto-open: {route.AllowAutoOpen}");
        Console.WriteLine($"Auto-sort: {route.AllowAutoSort}");
        if (!string.IsNullOrWhiteSpace(route.Reason))
        {
            Console.WriteLine($"Reason:    {route.Reason}");
        }
    }

    private static void PrintSortPlan(SortPlan plan)
    {
        if (plan.ShouldMove)
        {
            Console.WriteLine($"Sort plan: {plan.SourcePath}  ->  {plan.DestinationPath}");
        }
        else
        {
            Console.WriteLine($"Sort plan: skip ({plan.ReasonSkipped ?? "n/a"})");
        }
    }

    private static void PrintScan(ScanResult scan)
    {
        Console.WriteLine($"SHA-256:   {scan.Sha256}");
        Console.WriteLine($"Defender:  {scan.DefenderStatus}");
        Console.WriteLine($"VirusTotal:{DescribeVirusTotal(scan)}");
        Console.WriteLine($"Verdict:   {scan.Verdict}");
        if (scan.Reasons.Count > 0)
        {
            foreach (var reason in scan.Reasons)
            {
                Console.WriteLine($"  - {reason}");
            }
        }
    }

    private static string DescribeVirusTotal(ScanResult scan)
    {
        var detail = scan.VirusTotalStatus switch
        {
            VirusTotalLookupStatus.Clean => "clean",
            VirusTotalLookupStatus.Suspicious => $"suspicious={scan.VirusTotalSuspicious}",
            VirusTotalLookupStatus.Malicious => $"malicious={scan.VirusTotalMalicious}",
            VirusTotalLookupStatus.NotFound => "unknown (hash not found)",
            VirusTotalLookupStatus.MissingApiKey => "skipped (no API key)",
            VirusTotalLookupStatus.RateLimited => "rate limited",
            VirusTotalLookupStatus.Unauthorized => "unauthorized API key",
            VirusTotalLookupStatus.Failed => "failed",
            VirusTotalLookupStatus.NotRun => "not run",
            _ => scan.VirusTotalStatus.ToString()
        };

        return $" {detail}";
    }

    private static string DescribeOpener(RouteDecision route) =>
        route.Kind switch
        {
            RouteKind.ShellDefault => "default (shell association)",
            RouteKind.ConfiguredApplication => route.ApplicationPath ?? "(missing)",
            RouteKind.DoNotOpen => "(blocked)",
            _ => "(unknown)"
        };

    private static void PrintUsage()
    {
        Console.WriteLine(
            """
            SafeOpen — detect, scan, sort, and open a file safely.

            Usage:
              SafeOpen.exe
              SafeOpen.exe <file>
              SafeOpen.exe --dry-run <file>
              SafeOpen.exe --dry-run --scan <file>
              SafeOpen.exe --no-sort <file>
              SafeOpen.exe --set-vt-key
              SafeOpen.exe --install
              SafeOpen.exe --uninstall
              SafeOpen.exe --undo
              SafeOpen.exe --undo --list
              SafeOpen.exe --watch
              SafeOpen.exe --autostart on|off
              SafeOpen.exe --license-status
              SafeOpen.exe --convert <file> --to <ext> [--out <dir>] [--keep-metadata]
              SafeOpen.exe --version

            Options:
              --dry-run, -n   Print detection/routing/sort plan without opening.
                              Skips scanning unless --scan is also given.
              --scan          With --dry-run, run Defender + VirusTotal and print the verdict.
              --no-sort       Open in place; do not move into the rule sort folder.
              --convert       Convert after scanning (paid in packaged builds). Repeat for multi-image→PDF.
              --to            Target extension (jpg, png, webp, pdf, stl, obj, 3mf, …).
                              Omit to pick from a dialog (Explorer / interactive).
              --out           Output directory (default: next to the source file).
              --keep-metadata Keep EXIF/GPS/XMP on image outputs (stripped by default).
              --install       Register the per-user "Safe Open" + "Convert with SafeOpen…" menus (HKCU).
                              Packaged: reports the MSIX File Explorer context menu (no registry write).
              --uninstall     Remove SafeOpen's context-menu keys and autostart (unpackaged).
                              Packaged: disables the startup task; context menu stays with the package.
              --undo          Reverse the most recent move that has not been undone.
              --list          With --undo, show the last 20 recorded moves.
              --watch         Tray icon watching Downloads (scan + notify only; never auto-opens).
              --autostart     on|off — start the watcher with Windows.
                              Unpackaged: HKCU Run\SafeOpen. Packaged: windows.startupTask. Off by default.
              --license-status
                              Print Store subscription / trial / offline-grace state and exit.
              --set-vt-key    Prompt for a VirusTotal API key (hidden input) and store it with DPAPI.
              --version, -V   Print the SafeOpen version and exit.
              --help, -h      Show this help.

            Packaged Store builds require an active subscription or trial for scan/open/sort/convert.
            Unpackaged zip builds are ungated (dev). Override with SAFEOPEN_FAKE_LICENSE=active|trial|expired|offline.
            Word→PDF needs Microsoft Word or LibreOffice (not bundled).
            """);
    }

    internal sealed class CliOptions
    {
        public bool DryRun { get; set; }
        public bool ForceScan { get; set; }
        public bool NoSort { get; set; }
        public bool SetVtKey { get; set; }
        public bool Install { get; set; }
        public bool Uninstall { get; set; }
        public bool Undo { get; set; }
        public bool UndoList { get; set; }
        public bool ShowVersion { get; set; }
        public bool ShowLicenseStatus { get; set; }
        public bool? Autostart { get; set; }
        public ConvertCli.ConvertOptions? Convert { get; set; }
        public string FilePath { get; set; } = string.Empty;
    }
}
