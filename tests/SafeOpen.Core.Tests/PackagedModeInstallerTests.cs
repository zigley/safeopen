using SafeOpen.Core.Autostart;
using SafeOpen.Core.ContextMenu;
using SafeOpen.Core.Packaging;
using SafeOpen.Core.Paths;
using SafeOpen.Core.Tests.Fakes;

namespace SafeOpen.Core.Tests;

public sealed class PackagedModeInstallerTests
{
    [Fact]
    public async Task ContextMenu_packaged_skips_registry_and_reports_installed()
    {
        var registry = new FakeRegistry();
        var installer = new ContextMenuInstaller(registry, new FixedRuntimeEnvironment(isPackaged: true));

        Assert.True(installer.UsesManifestRegistration);

        await installer.InstallAsync("unused");
        Assert.False(registry.KeyExists(SafeOpenPaths.ContextMenuShellKey));
        Assert.True(await installer.IsInstalledAsync());

        await installer.UninstallAsync();
        Assert.True(await installer.IsInstalledAsync());
    }

    [Fact]
    public async Task ContextMenu_unpackaged_still_writes_registry()
    {
        var registry = new FakeRegistry();
        var installer = new ContextMenuInstaller(registry, new FixedRuntimeEnvironment(isPackaged: false));
        var exe = CreateTempExe();

        try
        {
            Assert.False(installer.UsesManifestRegistration);
            await installer.InstallAsync(exe);
            Assert.True(registry.KeyExists(SafeOpenPaths.ContextMenuCommandKey));
            Assert.True(await installer.IsInstalledAsync());
        }
        finally
        {
            TryDelete(exe);
        }
    }

    [Fact]
    public async Task Autostart_packaged_uses_startup_task_not_run_key()
    {
        var registry = new FakeRegistry();
        var startup = new FakeStartupTaskController();
        var installer = new AutostartInstaller(
            registry,
            new FixedRuntimeEnvironment(isPackaged: true),
            startup);

        Assert.True(installer.UsesStartupTask);

        await installer.EnableAsync("unused");
        Assert.True(startup.Enabled);
        Assert.Equal(1, startup.EnableCalls);
        Assert.Null(registry.GetStringValue(SafeOpenPaths.AutostartRunKey, SafeOpenPaths.AutostartValueName));
        Assert.True(await installer.IsEnabledAsync());

        await installer.DisableAsync();
        Assert.False(startup.Enabled);
        Assert.Equal(1, startup.DisableCalls);
        Assert.False(await installer.IsEnabledAsync());
    }

    [Fact]
    public async Task Autostart_packaged_without_controller_throws()
    {
        var installer = new AutostartInstaller(
            new FakeRegistry(),
            new FixedRuntimeEnvironment(isPackaged: true),
            startupTask: null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => installer.EnableAsync("unused"));
    }

    [Fact]
    public async Task Autostart_unpackaged_still_writes_run_key()
    {
        var registry = new FakeRegistry();
        var installer = new AutostartInstaller(
            registry,
            new FixedRuntimeEnvironment(isPackaged: false),
            startupTask: null);
        var exe = CreateTempExe();

        try
        {
            Assert.False(installer.UsesStartupTask);
            await installer.EnableAsync(exe);
            Assert.Equal(
                $"\"{Path.GetFullPath(exe)}\" --watch",
                registry.GetStringValue(SafeOpenPaths.AutostartRunKey, SafeOpenPaths.AutostartValueName));
        }
        finally
        {
            TryDelete(exe);
        }
    }

    private static string CreateTempExe()
    {
        var path = Path.Combine(Path.GetTempPath(), "safeopen-pkg-" + Guid.NewGuid().ToString("N") + ".exe");
        File.WriteAllText(path, "fake");
        return path;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}
