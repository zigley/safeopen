using SafeOpen.Core.Autostart;
using SafeOpen.Core.Paths;
using SafeOpen.Core.Tests.Fakes;

namespace SafeOpen.Core.Tests;

public sealed class AutostartInstallerTests
{
    [Fact]
    public async Task Enable_writes_run_value_with_watch_flag()
    {
        var registry = new FakeRegistry();
        var installer = new AutostartInstaller(registry);
        var exe = CreateTempExe();

        try
        {
            await installer.EnableAsync(exe);

            Assert.Equal(
                $"\"{Path.GetFullPath(exe)}\" --watch",
                registry.GetStringValue(SafeOpenPaths.AutostartRunKey, SafeOpenPaths.AutostartValueName));
            Assert.True(await installer.IsEnabledAsync());
        }
        finally
        {
            TryDelete(exe);
        }
    }

    [Fact]
    public async Task Disable_removes_only_safeopen_value()
    {
        var registry = new FakeRegistry();
        registry.SetStringValue(SafeOpenPaths.AutostartRunKey, "OtherApp", "other.exe");
        registry.SetStringValue(SafeOpenPaths.AutostartRunKey, SafeOpenPaths.AutostartValueName, "safe.exe --watch");

        var installer = new AutostartInstaller(registry);
        await installer.DisableAsync();

        Assert.Null(registry.GetStringValue(SafeOpenPaths.AutostartRunKey, SafeOpenPaths.AutostartValueName));
        Assert.Equal("other.exe", registry.GetStringValue(SafeOpenPaths.AutostartRunKey, "OtherApp"));
        Assert.False(await installer.IsEnabledAsync());
    }

    [Fact]
    public async Task Enable_rejects_missing_exe()
    {
        var installer = new AutostartInstaller(new FakeRegistry());
        await Assert.ThrowsAsync<FileNotFoundException>(
            () => installer.EnableAsync(Path.Combine(Path.GetTempPath(), "missing-safeopen.exe")));
    }

    private static string CreateTempExe()
    {
        var path = Path.Combine(Path.GetTempPath(), "safeopen-auto-" + Guid.NewGuid().ToString("N") + ".exe");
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
