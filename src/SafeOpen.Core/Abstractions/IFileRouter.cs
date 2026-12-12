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
    Task LaunchAsync(RouteDecision decision, CancellationToken cancellationToken = default);
}
