using SafeOpen.Core.Paths;

namespace SafeOpen.Core.Tests;

public sealed class SafeOpenPathsTests
{
    [Fact]
    public void App_folder_and_rules_file_names_are_stable()
    {
        Assert.Equal("SafeOpen", SafeOpenPaths.AppFolderName);
        Assert.Equal("rules.json", SafeOpenPaths.RulesFileName);
        Assert.Equal("moves.log", SafeOpenPaths.MoveLogFileName);
        Assert.Equal("vt.key", SafeOpenPaths.LegacyVirusTotalApiKeyFileName);
        Assert.Equal("donate-settings.json", SafeOpenPaths.DonateSettingsFileName);
        Assert.Equal("sponsor-spot-cache.json", SafeOpenPaths.SponsorConfigCacheFileName);
        Assert.Equal("sponsor-spot-image.bin", SafeOpenPaths.SponsorImageCacheFileName);
        Assert.Equal("sponsor-spot-image.url", SafeOpenPaths.SponsorImageCacheUrlFileName);
        Assert.Equal(@"Software\Classes\*\shell\SafeOpen", SafeOpenPaths.ContextMenuShellKey);
        Assert.Equal("Safe Open", SafeOpenPaths.ContextMenuVerbLabel);
        Assert.Equal("SafeOpenWatcher", SafeOpenPaths.StartupTaskId);
        Assert.Equal("7F3E9A2C-4B81-4D6E-9C15-8A0F2E6D1B47", SafeOpenPaths.ExplorerCommandClsid);
        Assert.Equal("SafeOpen.exe", SafeOpenPaths.AppExecutionAlias);
    }
}
