using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Detection;
using SafeOpen.Core.Models;
using SafeOpen.Core.Routing;
using SafeOpen.Core.Rules;
using SafeOpen.App.Launching;

namespace SafeOpen.App.Cli;

/// <summary>
/// Minimal CLI: SafeOpen.exe [--dry-run] &lt;file&gt;
/// Detects and routes; scanning/sorting arrive in later milestones.
/// </summary>
internal static class SafeOpenCli
{
    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        if (!TryParseArgs(args, out var dryRun, out var filePath, out var parseError, out var showHelp))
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

        if (dryRun)
        {
            Console.WriteLine("Dry run: not opening the file.");
            return 0;
        }

        if (!route.AllowAutoOpen || route.Kind == RouteKind.DoNotOpen)
        {
            Console.Error.WriteLine(route.Reason ?? "Refusing to open this file automatically.");
            return 3;
        }

        try
        {
            await launcher.LaunchAsync(route, cancellationToken).ConfigureAwait(false);
            Console.WriteLine("Opened.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed to open: {ex.Message}");
            return 1;
        }
    }

    internal static bool TryParseArgs(
        string[] args,
        out bool dryRun,
        out string filePath,
        out string? error,
        out bool showHelp)
    {
        dryRun = false;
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
            SafeOpen — detect, route, and open a file safely.

            Usage:
              SafeOpen.exe <file>
              SafeOpen.exe --dry-run <file>

            Options:
              --dry-run, -n   Print detection and routing without opening.
              --help, -h      Show this help.
            """);
    }
}
