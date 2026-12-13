using System.Text.Json;
using System.Text.Json.Serialization;
using SafeOpen.Core.Abstractions;

namespace SafeOpen.Core.Licensing;

/// <summary>
/// JSON file cache for last-known Active/Trial entitlement.
/// </summary>
public sealed class JsonLicenseCache : ILicenseCache
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonLicenseCache(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
    }

    public string Path => _path;

    public async Task<CachedLicenseStatus?> ReadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            await using var stream = new FileStream(
                _path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 4096,
                useAsync: true);
            var dto = await JsonSerializer.DeserializeAsync<CacheDto>(stream, JsonOptions, cancellationToken)
                .ConfigureAwait(false);
            if (dto is null || string.IsNullOrWhiteSpace(dto.Kind))
            {
                return null;
            }

            if (!Enum.TryParse<LicenseKind>(dto.Kind, ignoreCase: true, out var kind)
                || kind is not (LicenseKind.Trial or LicenseKind.Subscription))
            {
                return null;
            }

            return new CachedLicenseStatus(
                Kind: kind,
                ExpirationUtc: dto.ExpirationUtc,
                SkuStoreId: dto.SkuStoreId,
                CachedAtUtc: dto.CachedAtUtc);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task WriteAsync(CachedLicenseStatus status, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(status);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var directory = System.IO.Path.GetDirectoryName(_path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var dto = new CacheDto
            {
                Kind = status.Kind.ToString(),
                ExpirationUtc = status.ExpirationUtc,
                SkuStoreId = status.SkuStoreId,
                CachedAtUtc = status.CachedAtUtc
            };

            // Share.Read lets another SafeOpen process read while we write; Create still
            // replaces contents. IO failures are swallowed so callers can treat cache as optional.
            await using var stream = new FileStream(
                _path,
                FileMode.Create,
                FileAccess.Write,
                FileShare.Read,
                bufferSize: 4096,
                useAsync: true);
            await JsonSerializer.SerializeAsync(stream, dto, JsonOptions, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (IOException)
        {
            // Best-effort; entitlement evaluation must not depend on cache durability.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort.
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }
        catch (IOException)
        {
            // Best-effort clear; next successful query will overwrite.
        }
        finally
        {
            _gate.Release();
        }
    }

    private sealed class CacheDto
    {
        public string? Kind { get; set; }
        public DateTimeOffset? ExpirationUtc { get; set; }
        public string? SkuStoreId { get; set; }
        public DateTimeOffset CachedAtUtc { get; set; }
    }
}
