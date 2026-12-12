namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Enables or disables the MSIX <c>windows.startupTask</c> declared in the package manifest.
/// Used only when <see cref="IRuntimeEnvironment.IsPackaged"/> is true.
/// </summary>
public interface IStartupTaskController
{
    Task RequestEnableAsync(CancellationToken cancellationToken = default);

    Task DisableAsync(CancellationToken cancellationToken = default);

    Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default);
}
