using System.Text;
using SafeOpen.Core.Paths;
using SafeOpen.Core.Security;

namespace SafeOpen.Core.Tests;

public sealed class DpapiApiKeyStoreTests
{
    [Fact]
    public async Task Round_trip_with_test_protector()
    {
        var dir = CreateTempDir();
        try
        {
            var store = new DpapiApiKeyStore(
                Path.Combine(dir, SafeOpenPaths.ApiKeyFileName),
                plaintext => Encoding.UTF8.GetBytes("P:" + Encoding.UTF8.GetString(plaintext)),
                protectedBytes =>
                {
                    var text = Encoding.UTF8.GetString(protectedBytes);
                    Assert.StartsWith("P:", text, StringComparison.Ordinal);
                    return Encoding.UTF8.GetBytes(text[2..]);
                });

            await store.SetVirusTotalApiKeyAsync("unit-test-key-value");
            var read = await store.GetStoredKeyIgnoringEnvironmentAsync();

            Assert.Equal("unit-test-key-value", read);
            Assert.Equal("vt.key", Path.GetFileName(store.KeyPath));
            Assert.True(File.Exists(store.KeyPath));
        }
        finally
        {
            TryDelete(dir);
        }
    }

    [Fact]
    public async Task Environment_variable_overrides_stored_key()
    {
        var dir = CreateTempDir();
        var previous = Environment.GetEnvironmentVariable(DpapiApiKeyStore.EnvironmentVariableName);
        try
        {
            var store = new DpapiApiKeyStore(
                Path.Combine(dir, SafeOpenPaths.ApiKeyFileName),
                plaintext => plaintext.ToArray(),
                protectedBytes => protectedBytes.ToArray());

            await store.SetVirusTotalApiKeyAsync("stored-key");
            Environment.SetEnvironmentVariable(DpapiApiKeyStore.EnvironmentVariableName, "env-override-key");

            var read = await store.GetVirusTotalApiKeyAsync();
            Assert.Equal("env-override-key", read);

            var storedOnly = await store.GetStoredKeyIgnoringEnvironmentAsync();
            Assert.Equal("stored-key", storedOnly);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DpapiApiKeyStore.EnvironmentVariableName, previous);
            TryDelete(dir);
        }
    }

    [Fact]
    public async Task Clear_removes_key_file()
    {
        var dir = CreateTempDir();
        try
        {
            var store = new DpapiApiKeyStore(
                Path.Combine(dir, SafeOpenPaths.ApiKeyFileName),
                plaintext => plaintext.ToArray(),
                protectedBytes => protectedBytes.ToArray());

            await store.SetVirusTotalApiKeyAsync("temporary");
            Assert.True(File.Exists(store.KeyPath));

            await store.ClearVirusTotalApiKeyAsync();
            Assert.False(File.Exists(store.KeyPath));
            Assert.Null(await store.GetStoredKeyIgnoringEnvironmentAsync());
        }
        finally
        {
            TryDelete(dir);
        }
    }

    [WindowsFact]
    public async Task Windows_dpapi_round_trip()
    {
        var dir = CreateTempDir();
        try
        {
            var store = new DpapiApiKeyStore(dir);
            await store.SetVirusTotalApiKeyAsync("windows-dpapi-roundtrip-key");

            var onDisk = File.ReadAllBytes(store.KeyPath);
            Assert.NotEmpty(onDisk);
            var plaintextBytes = Encoding.UTF8.GetBytes("windows-dpapi-roundtrip-key");
            Assert.True(
                onDisk.AsSpan().IndexOf(plaintextBytes) < 0,
                "DPAPI ciphertext should not contain the plaintext key bytes.");

            var read = await store.GetStoredKeyIgnoringEnvironmentAsync();
            Assert.Equal("windows-dpapi-roundtrip-key", read);
            Assert.True(OperatingSystem.IsWindows());
        }
        finally
        {
            TryDelete(dir);
        }
    }

    private static string CreateTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "safeopen-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void TryDelete(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup.
        }
    }
}
