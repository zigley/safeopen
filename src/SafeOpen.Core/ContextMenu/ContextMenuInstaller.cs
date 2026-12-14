using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Packaging;
using SafeOpen.Core.Paths;

namespace SafeOpen.Core.ContextMenu;

/// <summary>
/// Writes/removes the per-user HKCU *\shell\SafeOpen verb via <see cref="IRegistry"/>
/// when unpackaged. When packaged, the verb comes from the MSIX
/// <c>windows.fileExplorerContextMenus</c> extension instead of registry writes.
/// </summary>
public sealed class ContextMenuInstaller : IContextMenuInstaller
{
    private readonly IRegistry _registry;
    private readonly IRuntimeEnvironment _environment;

    public ContextMenuInstaller(IRegistry registry)
        : this(registry, PackageEnvironment.Instance)
    {
    }

    public ContextMenuInstaller(IRegistry registry, IRuntimeEnvironment environment)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
    }

    /// <summary>
    /// True when the process has package identity and context menus are manifest-declared.
    /// </summary>
    public bool UsesManifestRegistration => _environment.IsPackaged;

    public Task InstallAsync(string executablePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_environment.IsPackaged)
        {
            // Manifest desktop4/desktop5 FileExplorerContextMenus + COM IExplorerCommand.
            return Task.CompletedTask;
        }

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

        _registry.SetStringValue(
            SafeOpenPaths.ConvertContextMenuShellKey,
            "MUIVerb",
            SafeOpenPaths.ConvertContextMenuVerbLabel);
        _registry.SetStringValue(SafeOpenPaths.ConvertContextMenuShellKey, "Icon", fullExe);
        _registry.SetStringValue(
            SafeOpenPaths.ConvertContextMenuCommandKey,
            valueName: null,
            value: $"\"{fullExe}\" --convert \"%1\"");

        return Task.CompletedTask;
    }

    public Task UninstallAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_environment.IsPackaged)
        {
            // Cannot remove a manifest-declared Explorer command without uninstalling the package.
            return Task.CompletedTask;
        }

        // Only remove SafeOpen's own keys — never touch other shell verbs.
        _registry.DeleteKeyTree(SafeOpenPaths.ContextMenuShellKey);
        _registry.DeleteKeyTree(SafeOpenPaths.ConvertContextMenuShellKey);
        return Task.CompletedTask;
    }

    public Task<bool> IsInstalledAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_environment.IsPackaged)
        {
            return Task.FromResult(true);
        }

        return Task.FromResult(
            _registry.KeyExists(SafeOpenPaths.ContextMenuCommandKey)
            && _registry.KeyExists(SafeOpenPaths.ConvertContextMenuCommandKey));
    }
}
