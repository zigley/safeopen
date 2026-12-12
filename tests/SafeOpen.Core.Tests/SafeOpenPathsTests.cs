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
        Assert.Equal("vt.key", SafeOpenPaths.ApiKeyFileName);
        Assert.Equal(@"Software\Classes\*\shell\SafeOpen", SafeOpenPaths.ContextMenuShellKey);
        Assert.Equal("Safe Open", SafeOpenPaths.ContextMenuVerbLabel);
    }
}
