using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Paths;
using SafeOpen.Core.VirusTotal;

namespace SafeOpen.Core.Security;

/// <summary>
/// Stores the VirusTotal API key with Windows DPAPI (CurrentUser) at %AppData%\SafeOpen\vt.key.
/// </summary>
public sealed class DpapiApiKeyStore : IApiKeyStore
{
    public const string EnvironmentVariableName = VirusTotalClient.ApiKeyEnvironmentVariableName;

    private readonly string _keyPath;
    private readonly Func<byte[], byte[]> _protect;
    private readonly Func<byte[], byte[]> _unprotect;

    public DpapiApiKeyStore(string? dataDirectory = null)
        : this(ResolveKeyPath(dataDirectory), ProtectCurrentUser, UnprotectCurrentUser)
    {
    }

    /// <summary>
    /// Test seam for protect/unprotect without requiring DPAPI.
    /// </summary>
    internal DpapiApiKeyStore(
        string keyPath,
        Func<byte[], byte[]> protect,
        Func<byte[], byte[]> unprotect)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyPath);
        _keyPath = keyPath;
        _protect = protect ?? throw new ArgumentNullException(nameof(protect));
        _unprotect = unprotect ?? throw new ArgumentNullException(nameof(unprotect));
    }

    public string KeyPath => _keyPath;

    public Task<string?> GetVirusTotalApiKeyAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var fromEnv = Environment.GetEnvironmentVariable(EnvironmentVariableName);
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            return Task.FromResult<string?>(fromEnv.Trim());
        }

        if (!File.Exists(_keyPath))
        {
            return Task.FromResult<string?>(null);
        }

        try
        {
            var protectedBytes = File.ReadAllBytes(_keyPath);
            if (protectedBytes.Length == 0)
            {
                return Task.FromResult<string?>(null);
            }

            var plain = _unprotect(protectedBytes);
            var key = Encoding.UTF8.GetString(plain).Trim();
            return Task.FromResult<string?>(string.IsNullOrWhiteSpace(key) ? null : key);
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException
                                       or PlatformNotSupportedException)
        {
            return Task.FromResult<string?>(null);
        }
    }

    /// <summary>
    /// Reads only the DPAPI-backed file (ignores the environment override). For tests/diagnostics.
    /// </summary>
    public Task<string?> GetStoredKeyIgnoringEnvironmentAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(_keyPath))
        {
            return Task.FromResult<string?>(null);
        }

        var protectedBytes = File.ReadAllBytes(_keyPath);
        var plain = _unprotect(protectedBytes);
        var key = Encoding.UTF8.GetString(plain).Trim();
        return Task.FromResult<string?>(string.IsNullOrWhiteSpace(key) ? null : key);
    }

    public Task SetVirusTotalApiKeyAsync(string apiKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        cancellationToken.ThrowIfCancellationRequested();

        var directory = Path.GetDirectoryName(_keyPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var plain = Encoding.UTF8.GetBytes(apiKey.Trim());
        var protectedBytes = _protect(plain);
        File.WriteAllBytes(_keyPath, protectedBytes);
        return Task.CompletedTask;
    }

    public Task ClearVirusTotalApiKeyAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (File.Exists(_keyPath))
        {
            File.Delete(_keyPath);
        }

        return Task.CompletedTask;
    }

    private static string ResolveKeyPath(string? dataDirectory)
    {
        var root = string.IsNullOrWhiteSpace(dataDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                SafeOpenPaths.AppFolderName)
            : dataDirectory;

        return Path.Combine(root, SafeOpenPaths.ApiKeyFileName);
    }

    private static byte[] ProtectCurrentUser(byte[] plaintext)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("DPAPI key storage requires Windows.");
        }

        return ProtectWindows(plaintext);
    }

    private static byte[] UnprotectCurrentUser(byte[] protectedBytes)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("DPAPI key storage requires Windows.");
        }

        return UnprotectWindows(protectedBytes);
    }

    [SupportedOSPlatform("windows")]
    private static byte[] ProtectWindows(byte[] plaintext) =>
        ProtectedData.Protect(plaintext, optionalEntropy: null, DataProtectionScope.CurrentUser);

    [SupportedOSPlatform("windows")]
    private static byte[] UnprotectWindows(byte[] protectedBytes) =>
        ProtectedData.Unprotect(protectedBytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
}
