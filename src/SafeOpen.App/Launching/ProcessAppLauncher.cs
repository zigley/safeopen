using System.Diagnostics;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Models;

namespace SafeOpen.App.Launching;

/// <summary>
/// Opens files via ShellExecute or a configured application (Process.Start).
/// </summary>
public sealed class ProcessAppLauncher : IAppLauncher
{
    public Task LaunchAsync(
        RouteDecision decision,
        bool forceOpen = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decision);
        cancellationToken.ThrowIfCancellationRequested();

        if (!forceOpen && (!decision.AllowAutoOpen || decision.Kind == RouteKind.DoNotOpen))
        {
            throw new InvalidOperationException(
                decision.Reason ?? "This file is not allowed to auto-open.");
        }

        var kind = decision.Kind;
        if (forceOpen && kind == RouteKind.DoNotOpen)
        {
            kind = RouteKind.ShellDefault;
        }

        switch (kind)
        {
            case RouteKind.ShellDefault:
                StartShellDefault(decision.FilePath);
                break;

            case RouteKind.ConfiguredApplication:
                if (string.IsNullOrWhiteSpace(decision.ApplicationPath))
                {
                    StartShellDefault(decision.FilePath);
                }
                else
                {
                    StartConfigured(decision.ApplicationPath, decision.FilePath);
                }

                break;

            case RouteKind.DoNotOpen:
                throw new InvalidOperationException(
                    decision.Reason ?? "This file is not allowed to auto-open.");

            default:
            {
                RouteKind unused = kind;
                throw new ArgumentOutOfRangeException(nameof(decision), unused, "Unknown route kind.");
            }
        }

        return Task.CompletedTask;
    }

    private static void StartShellDefault(string filePath)
    {
        var psi = new ProcessStartInfo
        {
            FileName = filePath,
            UseShellExecute = true
        };
        Process.Start(psi);
    }

    private static void StartConfigured(string applicationPath, string filePath)
    {
        var psi = new ProcessStartInfo
        {
            FileName = applicationPath,
            Arguments = QuoteArg(filePath),
            UseShellExecute = false
        };
        Process.Start(psi);
    }

    private static string QuoteArg(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "\"\"";
        }

        if (value.Contains('"'))
        {
            value = value.Replace("\"", "\\\"", StringComparison.Ordinal);
        }

        return $"\"{value}\"";
    }
}
