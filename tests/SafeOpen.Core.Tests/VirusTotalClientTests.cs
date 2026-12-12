using System.Net;
using System.Text;
using SafeOpen.Core.Models;
using SafeOpen.Core.VirusTotal;

namespace SafeOpen.Core.Tests;

public sealed class VirusTotalClientTests
{
    private const string SampleSha256 =
        "275a021bbfb6489e54d471899f7db9d1663fc695ec2fe2a2c4538aabf651fd0f";

    [Fact]
    public async Task Lookup_sends_only_hash_get_with_api_key_header()
    {
        HttpRequestMessage? seen = null;
        var handler = new StubHandler(request =>
        {
            seen = request;
            var json =
                """
                {"data":{"attributes":{"last_analysis_stats":{"malicious":0,"suspicious":0}}}}
                """;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        });

        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri(VirusTotalClient.DefaultBaseAddress)
        };
        using var client = new VirusTotalClient(
            http,
            _ => Task.FromResult<string?>("test-key-not-real"));

        var result = await client.LookupHashAsync(SampleSha256);

        Assert.Equal(VirusTotalLookupStatus.Clean, result.Status);
        Assert.NotNull(seen);
        Assert.Equal(HttpMethod.Get, seen!.Method);
        Assert.NotNull(seen.RequestUri);
        Assert.EndsWith(
            $"/files/{SampleSha256}",
            seen.RequestUri!.AbsoluteUri.TrimEnd('/'),
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("upload", seen.RequestUri.AbsoluteUri, StringComparison.OrdinalIgnoreCase);
        Assert.True(seen.Headers.TryGetValues(VirusTotalClient.ApiKeyHeaderName, out var values));
        Assert.Equal("test-key-not-real", Assert.Single(values));
        Assert.Null(seen.Content);
    }

    [Fact]
    public async Task Lookup_without_api_key_skips_network()
    {
        var called = false;
        var handler = new StubHandler(_ =>
        {
            called = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri(VirusTotalClient.DefaultBaseAddress)
        };
        using var client = new VirusTotalClient(http, _ => Task.FromResult<string?>(null));

        var result = await client.LookupHashAsync(SampleSha256);

        Assert.Equal(VirusTotalLookupStatus.MissingApiKey, result.Status);
        Assert.False(called);
    }

    [Fact]
    public async Task Lookup_maps_404()
    {
        var handler = new StubHandler(_ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));

        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri(VirusTotalClient.DefaultBaseAddress)
        };
        using var client = new VirusTotalClient(http, _ => Task.FromResult<string?>("k"));

        var result = await client.LookupHashAsync(SampleSha256);

        Assert.Equal(VirusTotalLookupStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Lookup_maps_429()
    {
        var handler = new StubHandler(_ =>
            Task.FromResult(new HttpResponseMessage((HttpStatusCode)429)));

        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri(VirusTotalClient.DefaultBaseAddress)
        };
        using var client = new VirusTotalClient(http, _ => Task.FromResult<string?>("k"));

        var result = await client.LookupHashAsync(SampleSha256);

        Assert.Equal(VirusTotalLookupStatus.RateLimited, result.Status);
    }

    [Fact]
    public async Task Lookup_maps_401()
    {
        var handler = new StubHandler(_ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)));

        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri(VirusTotalClient.DefaultBaseAddress)
        };
        using var client = new VirusTotalClient(http, _ => Task.FromResult<string?>("k"));

        var result = await client.LookupHashAsync(SampleSha256);

        Assert.Equal(VirusTotalLookupStatus.Unauthorized, result.Status);
    }

    [Fact]
    public async Task Lookup_network_error_does_not_throw()
    {
        var handler = new StubHandler(_ =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("offline")));

        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri(VirusTotalClient.DefaultBaseAddress)
        };
        using var client = new VirusTotalClient(http, _ => Task.FromResult<string?>("k"));

        var result = await client.LookupHashAsync(SampleSha256);

        Assert.Equal(VirusTotalLookupStatus.Failed, result.Status);
        Assert.Contains("network", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Lookup_rejects_invalid_hash_without_network()
    {
        var called = false;
        var handler = new StubHandler(_ =>
        {
            called = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri(VirusTotalClient.DefaultBaseAddress)
        };
        using var client = new VirusTotalClient(http, _ => Task.FromResult<string?>("k"));

        var result = await client.LookupHashAsync("not-a-hash");

        Assert.Equal(VirusTotalLookupStatus.Failed, result.Status);
        Assert.False(called);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _handler;

        public StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            _handler(request);
    }
}
