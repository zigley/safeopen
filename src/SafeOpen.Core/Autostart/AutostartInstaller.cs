using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Packaging;
using SafeOpen.Core.Paths;

namespace SafeOpen.Core.Autostart;

/// <summary>
/// Unpackaged: writes or removes HKCU Run\SafeOpen = "&lt;exe&gt;" --watch.
/// Packaged: enables or disables the MSIX <c>windows.startupTask</c> via
/// <see cref="IStartupTaskController"/> (no Run key writes).
/// </summary>
public sealed class AutostartInstaller
{
    private readonly IRegistry _registry;
    private readonly IRuntimeEnvironment _environment;
    private readonly IStartupTaskController? _startupTask;

    public AutostartInstaller(IRegistry registry)
        : this(registry, PackageEnvironment.Instance, startupTask: null)
    {
    }

    public AutostartInstaller(
        IRegistry registry,
        IRuntimeEnvironment environment,
        IStartupTaskController? startupTask)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _startupTask = startupTask;
    }

    /// <summary>
    /// True when autostart is controlled by the package startup task instead of HKCU Run.
    /// </summary>
    public bool UsesStartupTask => _environment.IsPackaged;

    public async Task EnableAsync(string executablePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_environment.IsPackaged)
        {
            var controller = RequireStartupTask();
            await controller.RequestEnableAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        var fullExe = Path.GetFullPath(executablePath.Trim());
        if (!File.Exists(fullExe))
        {
            throw new FileNotFoundException("SafeOpen executable not found.", fullExe);
        }

        var command = $"\"{fullExe}\" --watch";
        _registry.SetStringValue(
            SafeOpenPaths.AutostartRunKey,
            SafeOpenPaths.AutostartValueName,
            command);
    }

    public async Task DisableAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_environment.IsPackaged)
        {
            var controller = RequireStartupTask();
            await controller.DisableAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        _registry.DeleteValue(SafeOpenPaths.AutostartRunKey, SafeOpenPaths.AutostartValueName);
    }

    public async Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_environment.IsPackaged)
        {
            var controller = RequireStartupTask();
            return await controller.IsEnabledAsync(cancellationToken).ConfigureAwait(false);
        }

        var value = _registry.GetStringValue(
            SafeOpenPaths.AutostartRunKey,
            SafeOpenPaths.AutostartValueName);
        return !string.IsNullOrWhiteSpace(value);
    }

    private IStartupTaskController RequireStartupTask() =>
        _startupTask
        ?? throw new InvalidOperationException(
            "Packaged SafeOpen requires an IStartupTaskController for --autostart.");
}
