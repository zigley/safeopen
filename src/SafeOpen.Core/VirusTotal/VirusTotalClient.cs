using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Models;

namespace SafeOpen.Core.VirusTotal;

/// <summary>
/// VirusTotal v3 hash lookup client. Sends only the SHA-256; never uploads file bytes.
/// </summary>
public sealed class VirusTotalClient : IVirusTotalClient, IDisposable
{
    public const string DefaultBaseAddress = "https://www.virustotal.com/api/v3/";
    public const string ApiKeyHeaderName = "x-apikey";
    public const string ApiKeyEnvironmentVariableName = "VIRUSTOTAL_API_KEY";

    private readonly HttpClient _httpClient;
    private readonly Func<CancellationToken, Task<string?>> _apiKeyProvider;
    private readonly bool _ownsHttpClient;

    public VirusTotalClient(
        HttpClient httpClient,
        Func<CancellationToken, Task<string?>> apiKeyProvider,
        bool ownsHttpClient = false)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _apiKeyProvider = apiKeyProvider ?? throw new ArgumentNullException(nameof(apiKeyProvider));
        _ownsHttpClient = ownsHttpClient;
    }

    public static VirusTotalClient Create(
        Func<CancellationToken, Task<string?>> apiKeyProvider,
        HttpMessageHandler? handler = null)
    {
        ArgumentNullException.ThrowIfNull(apiKeyProvider);

        var ownsHandler = handler is null;
        handler ??= new HttpClientHandler();
        var client = new HttpClient(handler, disposeHandler: ownsHandler)
        {
            BaseAddress = new Uri(DefaultBaseAddress),
            Timeout = TimeSpan.FromSeconds(30)
        };

        return new VirusTotalClient(client, apiKeyProvider, ownsHttpClient: true);
    }

    public async Task<VirusTotalLookupResult> LookupHashAsync(
        string sha256,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidSha256(sha256))
        {
            return new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Failed,
                ErrorMessage = "SHA-256 must be a 64-character hexadecimal string."
            };
        }

        string? apiKey;
        try
        {
            apiKey = await _apiKeyProvider(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Failed,
                ErrorMessage = "Failed to read VirusTotal API key."
            };
        }

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return VirusTotalLookupResult.MissingApiKey();
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"files/{sha256.Trim().ToLowerInvariant()}");
        request.Headers.TryAddWithoutValidation(ApiKeyHeaderName, apiKey.Trim());

        HttpResponseMessage response;
        try
        {
            response = await _httpClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Failed,
                ErrorMessage = "VirusTotal request timed out."
            };
        }
        catch (HttpRequestException ex)
        {
            return new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Failed,
                ErrorMessage = $"VirusTotal network error: {ex.Message}"
            };
        }
        catch (TaskCanceledException)
        {
            return new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Failed,
                ErrorMessage = "VirusTotal request was canceled or timed out."
            };
        }

        using (response)
        {
            string? body = null;
            try
            {
                body = await response.Content.ReadAsStringAsync(cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return new VirusTotalLookupResult
                {
                    Status = VirusTotalLookupStatus.Failed,
                    ErrorMessage = "Failed to read VirusTotal response body."
                };
            }

            return VirusTotalResponseParser.FromHttpStatus((int)response.StatusCode, body);
        }
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    public static bool IsValidSha256(string? sha256)
    {
        if (string.IsNullOrWhiteSpace(sha256) || sha256.Length != 64)
        {
            return false;
        }

        foreach (var c in sha256)
        {
            var isHex = (c >= '0' && c <= '9')
                        || (c >= 'a' && c <= 'f')
                        || (c >= 'A' && c <= 'F');
            if (!isHex)
            {
                return false;
            }
        }

        return true;
    }
}
