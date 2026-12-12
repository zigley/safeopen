using SafeOpen.App.Launching;
using SafeOpen.App.Scanning;
using SafeOpen.App.Ui;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Detection;
using SafeOpen.Core.Hashing;
using SafeOpen.Core.Models;
using SafeOpen.Core.Routing;
using SafeOpen.Core.Rules;
using SafeOpen.Core.Scanning;
using SafeOpen.Core.Security;
using SafeOpen.Core.VirusTotal;

namespace SafeOpen.App.Cli;

/// <summary>
/// CLI: SafeOpen.exe [--dry-run] [--scan] &lt;file&gt; | --set-vt-key
/// </summary>
internal static class SafeOpenCli
{
    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        if (!TryParseArgs(
                args,
                out var dryRun,
                out var forceScan,
                out var setVtKey,
                out var filePath,
                out var parseError,
                out var showHelp))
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

        if (setVtKey)
        {
            return await SetVirusTotalKeyAsync(cancellationToken).ConfigureAwait(false);
        }

        if (!File.Exists(filePath))
        {
            Console.Error.WriteLine($"File not found: {filePath}");
            return 1;
        }

        filePath = Path.GetFullPath(filePath);

        IFileSignatureDetector detector = new FileSignatureDetector();
        IRulesStore rulesStore = new JsonRulesStore();
        IFileRouter router = new FileRouter();
        IAppLauncher launcher = new ProcessAppLauncher();
        IApiKeyStore keyStore = new DpapiApiKeyStore();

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

        var shouldScan = !dryRun || forceScan;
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

        if (dryRun)
        {
            Console.WriteLine(forceScan
                ? "Dry run: scanned; not opening the file."
                : "Dry run: not opening the file.");
            return 0;
        }

        // Live open path: scan first, then decide.
        scan ??= await RunScanAsync(filePath, signature.IsHighRiskMismatch, keyStore, cancellationToken)
            .ConfigureAwait(false);

        return await OpenAfterScanAsync(scan, route, launcher, cancellationToken)
            .ConfigureAwait(false);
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

                return await TryLaunchAsync(launcher, route, forceOpen: false, cancellationToken)
                    .ConfigureAwait(false);

            case OpenVerdict.Warn:
            {
                var result = ScanWarningDialog.Show(owner: null, scan);
                if (result != DialogResult.Yes)
                {
                    Console.WriteLine("Open canceled.");
                    return 4;
                }

                return await TryLaunchAsync(launcher, route, forceOpen: true, cancellationToken)
                    .ConfigureAwait(false);
            }

            case OpenVerdict.Block:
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
        out bool dryRun,
        out bool forceScan,
        out bool setVtKey,
        out string filePath,
        out string? error,
        out bool showHelp)
    {
        dryRun = false;
        forceScan = false;
        setVtKey = false;
        filePath = string.Empty;
        error = null;
        showHelp = false;

        if (args.Length == 0)
        {
            error = "No file specified.";
            return false;
        }

        var positional = new List<string>();
        foreach (var arg in args)
        {
            if (string.Equals(arg, "--dry-run", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "-n", StringComparison.OrdinalIgnoreCase))
            {
                dryRun = true;
                continue;
            }

            if (string.Equals(arg, "--scan", StringComparison.OrdinalIgnoreCase))
            {
                forceScan = true;
                continue;
            }

            if (string.Equals(arg, "--set-vt-key", StringComparison.OrdinalIgnoreCase))
            {
                setVtKey = true;
                continue;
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

        if (setVtKey)
        {
            if (positional.Count > 0 || dryRun || forceScan)
            {
                error = "--set-vt-key cannot be combined with a file path or other options.";
                return false;
            }

            return true;
        }

        if (positional.Count != 1)
        {
            error = "Expected exactly one file path.";
            return false;
        }

        filePath = positional[0];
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
            SafeOpen — detect, scan, route, and open a file safely.

            Usage:
              SafeOpen.exe <file>
              SafeOpen.exe --dry-run <file>
              SafeOpen.exe --dry-run --scan <file>
              SafeOpen.exe --set-vt-key

            Options:
              --dry-run, -n   Print detection/routing without opening.
                              Skips scanning unless --scan is also given.
              --scan          With --dry-run, run Defender + VirusTotal and print the verdict.
              --set-vt-key    Prompt for a VirusTotal API key (hidden input) and store it with DPAPI.
              --help, -h      Show this help.
            """);
    }
}
