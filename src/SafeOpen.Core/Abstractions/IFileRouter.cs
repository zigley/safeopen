using SafeOpen.Core.Models;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Decides which application should open a file based on detection + rules.
/// </summary>
public interface IFileRouter
{
    Task<RouteDecision> DecideAsync(
        string filePath,
        FileSignatureResult signature,
        SafeOpenRules rules,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Launches a file with the chosen route (ShellExecute or configured app).
/// </summary>
public interface IAppLauncher
{
    /// <param name="forceOpen">
    /// When true, open even if the route refused auto-open (user confirmed "Open anyway").
    /// DoNotOpen routes fall back to the shell default association.
    /// </param>
    Task LaunchAsync(
        RouteDecision decision,
        bool forceOpen = false,
        CancellationToken cancellationToken = default);
}
