using SafeOpen.Core.Legacy;
using SafeOpen.Core.Paths;

namespace SafeOpen.Core.Tests;

public sealed class LegacyVirusTotalKeyCleanupTests
{
    [Fact]
    public void Deletes_legacy_vt_key_file_when_present()
    {
        var dir = Path.Combine(Path.GetTempPath(), "SafeOpenTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var keyPath = Path.Combine(dir, SafeOpenPaths.LegacyVirusTotalApiKeyFileName);
            File.WriteAllText(keyPath, "obsolete");
            Assert.True(File.Exists(keyPath));

            LegacyVirusTotalKeyCleanup.TryDeleteLegacyKeyFile(dir);

            Assert.False(File.Exists(keyPath));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void No_op_when_file_missing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "SafeOpenTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            LegacyVirusTotalKeyCleanup.TryDeleteLegacyKeyFile(dir);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
