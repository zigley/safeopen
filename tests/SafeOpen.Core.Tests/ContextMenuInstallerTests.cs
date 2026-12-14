using SafeOpen.Core.ContextMenu;
using SafeOpen.Core.Paths;
using SafeOpen.Core.Tests.Fakes;

namespace SafeOpen.Core.Tests;

public sealed class ContextMenuInstallerTests
{
    [Fact]
    public async Task Install_writes_verb_icon_and_command()
    {
        var registry = new FakeRegistry();
        var installer = new ContextMenuInstaller(registry);
        var exe = CreateTempExe();

        try
        {
            await installer.InstallAsync(exe);

            Assert.Equal(
                SafeOpenPaths.ContextMenuVerbLabel,
                registry.GetStringValue(SafeOpenPaths.ContextMenuShellKey, "MUIVerb"));
            Assert.Equal(
                Path.GetFullPath(exe),
                registry.GetStringValue(SafeOpenPaths.ContextMenuShellKey, "Icon"));
            Assert.Equal(
                $"\"{Path.GetFullPath(exe)}\" \"%1\"",
                registry.GetStringValue(SafeOpenPaths.ContextMenuCommandKey, null));
            Assert.Equal(
                SafeOpenPaths.ConvertContextMenuVerbLabel,
                registry.GetStringValue(SafeOpenPaths.ConvertContextMenuShellKey, "MUIVerb"));
            Assert.Equal(
                $"\"{Path.GetFullPath(exe)}\" --convert \"%1\"",
                registry.GetStringValue(SafeOpenPaths.ConvertContextMenuCommandKey, null));
            Assert.True(await installer.IsInstalledAsync());
        }
        finally
        {
            TryDelete(exe);
        }
    }

    [Fact]
    public async Task Uninstall_removes_only_safeopen_keys()
    {
        var registry = new FakeRegistry();
        registry.SetStringValue(@"Software\Classes\*\shell\OtherApp", "MUIVerb", "Other");
        registry.SetStringValue(@"Software\Classes\*\shell\OtherApp\command", null, "other.exe \"%1\"");

        var installer = new ContextMenuInstaller(registry);
        var exe = CreateTempExe();

        try
        {
            await installer.InstallAsync(exe);
            Assert.True(registry.KeyExists(SafeOpenPaths.ContextMenuShellKey));

            await installer.UninstallAsync();

            Assert.False(registry.KeyExists(SafeOpenPaths.ContextMenuShellKey));
            Assert.False(registry.KeyExists(SafeOpenPaths.ContextMenuCommandKey));
            Assert.True(registry.KeyExists(@"Software\Classes\*\shell\OtherApp"));
            Assert.Equal("Other", registry.GetStringValue(@"Software\Classes\*\shell\OtherApp", "MUIVerb"));
            Assert.False(await installer.IsInstalledAsync());
        }
        finally
        {
            TryDelete(exe);
        }
    }

    [Fact]
    public async Task Install_rejects_missing_exe()
    {
        var installer = new ContextMenuInstaller(new FakeRegistry());
        await Assert.ThrowsAsync<FileNotFoundException>(
            () => installer.InstallAsync(Path.Combine(Path.GetTempPath(), "missing-safeopen.exe")));
    }

    private static string CreateTempExe()
    {
        var path = Path.Combine(Path.GetTempPath(), "safeopen-fake-" + Guid.NewGuid().ToString("N") + ".exe");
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
