using System.Text.Json;
using SafeOpen.Core.Models;

namespace SafeOpen.Core.VirusTotal;

/// <summary>
/// Parses VirusTotal v3 file lookup JSON into <see cref="VirusTotalLookupResult"/>.
/// </summary>
public static class VirusTotalResponseParser
{
    public static VirusTotalLookupResult ParseSuccessBody(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("data", out var data)
                || !data.TryGetProperty("attributes", out var attributes)
                || !attributes.TryGetProperty("last_analysis_stats", out var stats))
            {
                return new VirusTotalLookupResult
                {
                    Status = VirusTotalLookupStatus.Failed,
                    ErrorMessage = "VirusTotal response was missing last_analysis_stats."
                };
            }

            var malicious = ReadNonNegativeInt(stats, "malicious");
            var suspicious = ReadNonNegativeInt(stats, "suspicious");

            if (malicious >= 1)
            {
                return new VirusTotalLookupResult
                {
                    Status = VirusTotalLookupStatus.Malicious,
                    Malicious = malicious,
                    Suspicious = suspicious
                };
            }

            if (suspicious >= 1)
            {
                return new VirusTotalLookupResult
                {
                    Status = VirusTotalLookupStatus.Suspicious,
                    Malicious = malicious,
                    Suspicious = suspicious
                };
            }

            return new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Clean,
                Malicious = malicious,
                Suspicious = suspicious
            };
        }
        catch (JsonException ex)
        {
            return new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Failed,
                ErrorMessage = $"Invalid VirusTotal JSON: {ex.Message}"
            };
        }
    }

    public static VirusTotalLookupResult FromHttpStatus(int statusCode, string? body = null)
    {
        return statusCode switch
        {
            200 => string.IsNullOrWhiteSpace(body)
                ? new VirusTotalLookupResult
                {
                    Status = VirusTotalLookupStatus.Failed,
                    ErrorMessage = "Empty VirusTotal response body."
                }
                : ParseSuccessBody(body),
            404 => new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.NotFound,
                ErrorMessage = "Hash not found on VirusTotal (no data)."
            },
            401 => new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Unauthorized,
                ErrorMessage = "VirusTotal API key was rejected."
            },
            429 => new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.RateLimited,
                ErrorMessage = "VirusTotal rate limit exceeded."
            },
            _ => new VirusTotalLookupResult
            {
                Status = VirusTotalLookupStatus.Failed,
                ErrorMessage = $"VirusTotal HTTP {statusCode}."
            }
        };
    }

    private static int ReadNonNegativeInt(JsonElement stats, string name)
    {
        if (!stats.TryGetProperty(name, out var value))
        {
            return 0;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n))
        {
            return Math.Max(0, n);
        }

        return 0;
    }
}
