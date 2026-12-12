namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Installs or removes the per-user HKCU *\shell "Safe Open" context menu entry (no admin).
/// </summary>
public interface IContextMenuInstaller
{
    Task InstallAsync(string executablePath, CancellationToken cancellationToken = default);

    Task UninstallAsync(CancellationToken cancellationToken = default);

    Task<bool> IsInstalledAsync(CancellationToken cancellationToken = default);
}
