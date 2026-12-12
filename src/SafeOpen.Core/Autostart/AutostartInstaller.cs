using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Paths;

namespace SafeOpen.Core.Autostart;

/// <summary>
/// Writes or removes HKCU Run\SafeOpen = "&lt;exe&gt;" --watch (off by default).
/// </summary>
public sealed class AutostartInstaller
{
    private readonly IRegistry _registry;

    public AutostartInstaller(IRegistry registry)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    public Task EnableAsync(string executablePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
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

        return Task.CompletedTask;
    }

    public Task DisableAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _registry.DeleteValue(SafeOpenPaths.AutostartRunKey, SafeOpenPaths.AutostartValueName);
        return Task.CompletedTask;
    }

    public Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var value = _registry.GetStringValue(
            SafeOpenPaths.AutostartRunKey,
            SafeOpenPaths.AutostartValueName);
        return Task.FromResult(!string.IsNullOrWhiteSpace(value));
    }
}
