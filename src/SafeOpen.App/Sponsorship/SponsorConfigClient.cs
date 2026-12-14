using System.Diagnostics;
using System.Text.Json;
using SafeOpen.Core.Paths;
using SafeOpen.Core.Sponsorship;

namespace SafeOpen.App.Sponsorship;

/// <summary>
/// Fetches and caches remote sponsor/spot.json (and optional spot images). Best-effort; never throws.
/// </summary>
internal sealed class SponsorConfigClient : IDisposable
{
    private static readonly JsonSerializerOptions CacheJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;
    private readonly string _cacheJsonPath;
    private readonly string _cacheImagePath;
    private readonly string _cacheImageUrlPath;
    private readonly bool _ownsHttp;
    private SponsorRemoteConfig? _lastConfig;

    public SponsorConfigClient(string? dataDirectory = null, HttpClient? httpClient = null)
    {
        var root = string.IsNullOrWhiteSpace(dataDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                SafeOpenPaths.AppFolderName)
            : dataDirectory;

        Directory.CreateDirectory(root);
        _cacheJsonPath = Path.Combine(root, SafeOpenPaths.SponsorConfigCacheFileName);
        _cacheImagePath = Path.Combine(root, SafeOpenPaths.SponsorImageCacheFileName);
        _cacheImageUrlPath = Path.Combine(root, SafeOpenPaths.SponsorImageCacheUrlFileName);

        if (httpClient is null)
        {
            _http = new HttpClient { Timeout = SponsorFetchLimits.JsonTimeout };
            _ownsHttp = true;
        }
        else
        {
            _http = httpClient;
            _ownsHttp = false;
        }
    }

    public SponsorRemoteConfig? LastConfig => _lastConfig;

    public async Task<SponsorRemoteConfig?> LoadConfigAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var remote = await TryFetchRemoteAsync(cancellationToken).ConfigureAwait(false);
            if (remote is not null)
            {
                _lastConfig = remote;
                TryWriteCache(remote);
                return remote;
            }
        }
        catch
        {
            // Fall through to cache.
        }

        // Only scrub retired demo spots from local cache (not live remote payloads).
        var cached = SanitizeCachedConfig(TryReadCache());
        _lastConfig = cached;
        return cached;
    }

    public string ResolveDonateUrl(SponsorRemoteConfig? config = null)
    {
        config ??= _lastConfig;
        var candidate = config?.DonateUrl;
        if (HttpsUrlValidator.TryValidateHttpsUrl(candidate, out _, out _))
        {
            return candidate!.Trim();
        }

        return DonateUrls.FallbackPayPalDonateUrl;
    }

    public async Task<byte[]?> LoadSpotImageAsync(
        SponsorSpot spot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(spot);

        if (!HttpsUrlValidator.TryValidateHttpsUrl(spot.ImageUrl, out var uri, out _))
        {
            return null;
        }

        var imageUrl = uri!.AbsoluteUri;

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(SponsorFetchLimits.JsonTimeout);

            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await _http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return TryReadImageCacheForUrl(imageUrl);
            }

            if (response.Content.Headers.ContentLength is long length
                && length > SponsorFetchLimits.MaxImageBytes)
            {
                return TryReadImageCacheForUrl(imageUrl);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cts.Token)
                .ConfigureAwait(false);
            var bytes = await ReadExactCappedAsync(stream, SponsorFetchLimits.MaxImageBytes, cts.Token)
                .ConfigureAwait(false);
            if (bytes is null || bytes.Length == 0)
            {
                return TryReadImageCacheForUrl(imageUrl);
            }

            TryWriteImageCache(bytes, imageUrl);
            return bytes;
        }
        catch
        {
            return TryReadImageCacheForUrl(imageUrl);
        }
    }

    public static bool OpenUrlInBrowser(string url)
    {
        if (!HttpsUrlValidator.TryValidateHttpsUrl(url, out var uri, out _))
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = uri!.AbsoluteUri,
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_ownsHttp)
        {
            _http.Dispose();
        }
    }

    private async Task<SponsorRemoteConfig?> TryFetchRemoteAsync(CancellationToken cancellationToken)
    {
        if (!HttpsUrlValidator.TryValidateHttpsUrl(SponsorFetchLimits.DefaultRemoteUrl, out var uri, out _))
        {
            return null;
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(SponsorFetchLimits.JsonTimeout);

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        using var response = await _http
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        if (response.Content.Headers.ContentLength is long length
            && length > SponsorFetchLimits.MaxJsonBytes)
        {
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cts.Token)
            .ConfigureAwait(false);
        var bytes = await ReadExactCappedAsync(stream, SponsorFetchLimits.MaxJsonBytes, cts.Token)
            .ConfigureAwait(false);
        if (bytes is null)
        {
            return null;
        }

        var json = System.Text.Encoding.UTF8.GetString(bytes);
        var parsed = SponsorConfigParser.Parse(json);
        return parsed.Success ? parsed.Config : null;
    }

    private void TryWriteCache(SponsorRemoteConfig config)
    {
        try
        {
            var dto = new CacheDto
            {
                DonateUrl = config.DonateUrl,
                Spots = config.Spots.Select(s => new SpotDto
                {
                    Text = s.Text,
                    ImageUrl = s.ImageUrl,
                    LinkUrl = s.LinkUrl,
                    Label = s.Label
                }).ToList()
            };

            // CamelCase so SponsorConfigParser (and the remote schema) can read the cache offline.
            var json = JsonSerializer.Serialize(dto, CacheJsonOptions);
            File.WriteAllText(_cacheJsonPath, json);
        }
        catch
        {
            // Best-effort cache write.
        }
    }

    private SponsorRemoteConfig? TryReadCache()
    {
        try
        {
            if (!File.Exists(_cacheJsonPath))
            {
                return null;
            }

            var json = File.ReadAllText(_cacheJsonPath);
            var parsed = SponsorConfigParser.Parse(json);
            return parsed.Success ? parsed.Config : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Drops retired demo spots that linked to example.com (the old EXAMPLE placeholders).
    /// Applied only to local cache fallbacks, never to a successful remote fetch.
    /// </summary>
    internal static SponsorRemoteConfig? SanitizeCachedConfig(SponsorRemoteConfig? config)
    {
        if (config is null)
        {
            return null;
        }

        var kept = config.Spots.Where(spot => !IsRetiredDemoSpot(spot)).ToList();
        if (kept.Count == config.Spots.Count)
        {
            return config;
        }

        return new SponsorRemoteConfig
        {
            DonateUrl = config.DonateUrl,
            Spots = kept
        };
    }

    private static bool IsRetiredDemoSpot(SponsorSpot spot) =>
        Uri.TryCreate(spot.LinkUrl, UriKind.Absolute, out var uri)
        && (uri.Host.Equals("example.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("www.example.com", StringComparison.OrdinalIgnoreCase));

    private void TryWriteImageCache(byte[] bytes, string imageUrl)
    {
        try
        {
            File.WriteAllBytes(_cacheImagePath, bytes);
            File.WriteAllText(_cacheImageUrlPath, imageUrl);
        }
        catch
        {
            // Best-effort.
        }
    }

    private byte[]? TryReadImageCacheForUrl(string imageUrl)
    {
        try
        {
            if (!File.Exists(_cacheImagePath) || !File.Exists(_cacheImageUrlPath))
            {
                return null;
            }

            var cachedUrl = File.ReadAllText(_cacheImageUrlPath).Trim();
            if (!string.Equals(cachedUrl, imageUrl, StringComparison.Ordinal))
            {
                return null;
            }

            var bytes = File.ReadAllBytes(_cacheImagePath);
            return bytes.Length == 0 || bytes.Length > SponsorFetchLimits.MaxImageBytes
                ? null
                : bytes;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadExactCappedAsync(
        Stream stream,
        int maxBytes,
        CancellationToken cancellationToken)
    {
        using var ms = new MemoryStream(capacity: Math.Min(maxBytes, 64 * 1024));
        var buffer = new byte[8192];
        var total = 0;
        while (true)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)
                .ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > maxBytes)
            {
                return null;
            }

            await ms.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        return ms.ToArray();
    }

    private sealed class CacheDto
    {
        public string? DonateUrl { get; set; }
        public List<SpotDto> Spots { get; set; } = [];
    }

    private sealed class SpotDto
    {
        public string Text { get; set; } = "";
        public string? ImageUrl { get; set; }
        public string LinkUrl { get; set; } = "";
        public string Label { get; set; } = "Sponsored";
    }
}
