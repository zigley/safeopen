using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Paths;

namespace SafeOpen.Core.ContextMenu;

/// <summary>
/// Writes/removes the per-user HKCU *\shell\SafeOpen verb via <see cref="IRegistry"/>.
/// </summary>
public sealed class ContextMenuInstaller : IContextMenuInstaller
{
    private readonly IRegistry _registry;

    public ContextMenuInstaller(IRegistry registry)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    public Task InstallAsync(string executablePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        var fullExe = Path.GetFullPath(executablePath.Trim());
        if (!File.Exists(fullExe))
        {
            throw new FileNotFoundException("SafeOpen executable not found.", fullExe);
        }

        // MUIVerb = display text; Icon = exe (uses its embedded icon when present).
        _registry.SetStringValue(SafeOpenPaths.ContextMenuShellKey, "MUIVerb", SafeOpenPaths.ContextMenuVerbLabel);
        _registry.SetStringValue(SafeOpenPaths.ContextMenuShellKey, "Icon", fullExe);
        _registry.SetStringValue(
            SafeOpenPaths.ContextMenuCommandKey,
            valueName: null,
            value: $"\"{fullExe}\" \"%1\"");

        return Task.CompletedTask;
    }

    public Task UninstallAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Only remove SafeOpen's own keys — never touch other shell verbs.
        _registry.DeleteKeyTree(SafeOpenPaths.ContextMenuShellKey);
        return Task.CompletedTask;
    }

    public Task<bool> IsInstalledAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_registry.KeyExists(SafeOpenPaths.ContextMenuCommandKey));
    }
}
