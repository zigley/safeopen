using SafeOpen.Core.Models;
using SafeOpen.Core.VirusTotal;

namespace SafeOpen.Core.Tests;

public sealed class VirusTotalResponseParserTests
{
    private const string CleanJson =
        """
        {
          "data": {
            "attributes": {
              "last_analysis_stats": {
                "malicious": 0,
                "suspicious": 0,
                "undetected": 60,
                "harmless": 0
              }
            }
          }
        }
        """;

    private const string SuspiciousJson =
        """
        {
          "data": {
            "attributes": {
              "last_analysis_stats": {
                "malicious": 0,
                "suspicious": 2,
                "undetected": 58
              }
            }
          }
        }
        """;

    private const string MaliciousJson =
        """
        {
          "data": {
            "attributes": {
              "last_analysis_stats": {
                "malicious": 4,
                "suspicious": 1,
                "undetected": 50
              }
            }
          }
        }
        """;

    [Fact]
    public void Parse_clean_stats()
    {
        var result = VirusTotalResponseParser.ParseSuccessBody(CleanJson);

        Assert.Equal(VirusTotalLookupStatus.Clean, result.Status);
        Assert.Equal(0, result.Malicious);
        Assert.Equal(0, result.Suspicious);
    }

    [Fact]
    public void Parse_suspicious_stats()
    {
        var result = VirusTotalResponseParser.ParseSuccessBody(SuspiciousJson);

        Assert.Equal(VirusTotalLookupStatus.Suspicious, result.Status);
        Assert.Equal(0, result.Malicious);
        Assert.Equal(2, result.Suspicious);
    }

    [Fact]
    public void Parse_malicious_stats()
    {
        var result = VirusTotalResponseParser.ParseSuccessBody(MaliciousJson);

        Assert.Equal(VirusTotalLookupStatus.Malicious, result.Status);
        Assert.Equal(4, result.Malicious);
        Assert.Equal(1, result.Suspicious);
    }

    [Fact]
    public void Parse_missing_stats_is_failed()
    {
        var result = VirusTotalResponseParser.ParseSuccessBody("""{"data":{"attributes":{}}}""");

        Assert.Equal(VirusTotalLookupStatus.Failed, result.Status);
    }

    [Fact]
    public void Parse_invalid_json_is_failed()
    {
        var result = VirusTotalResponseParser.ParseSuccessBody("{not-json");

        Assert.Equal(VirusTotalLookupStatus.Failed, result.Status);
    }

    [Fact]
    public void Http_404_is_not_found()
    {
        var result = VirusTotalResponseParser.FromHttpStatus(404);

        Assert.Equal(VirusTotalLookupStatus.NotFound, result.Status);
    }

    [Fact]
    public void Http_401_is_unauthorized()
    {
        var result = VirusTotalResponseParser.FromHttpStatus(401);

        Assert.Equal(VirusTotalLookupStatus.Unauthorized, result.Status);
    }

    [Fact]
    public void Http_429_is_rate_limited()
    {
        var result = VirusTotalResponseParser.FromHttpStatus(429);

        Assert.Equal(VirusTotalLookupStatus.RateLimited, result.Status);
    }

    [Fact]
    public void Http_200_parses_body()
    {
        var result = VirusTotalResponseParser.FromHttpStatus(200, MaliciousJson);

        Assert.Equal(VirusTotalLookupStatus.Malicious, result.Status);
        Assert.Equal(4, result.Malicious);
    }

    [Fact]
    public void Http_500_is_failed()
    {
        var result = VirusTotalResponseParser.FromHttpStatus(500);

        Assert.Equal(VirusTotalLookupStatus.Failed, result.Status);
    }
}
