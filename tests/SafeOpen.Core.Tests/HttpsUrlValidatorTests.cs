using SafeOpen.Core.Sponsorship;

namespace SafeOpen.Core.Tests;

public sealed class HttpsUrlValidatorTests
{
    [Theory]
    [InlineData("https://example.com")]
    [InlineData("https://example.com/path?q=1")]
    [InlineData("HTTPS://EXAMPLE.COM/donate")]
    public void Accepts_absolute_https_urls(string value)
    {
        Assert.True(HttpsUrlValidator.TryValidateHttpsUrl(value, out var uri, out var error));
        Assert.NotNull(uri);
        Assert.Null(error);
        Assert.Equal(Uri.UriSchemeHttps, uri!.Scheme);
    }

    [Fact]
    public void Accepts_owner_paypal_donate_url_with_query_string()
    {
        var value = DonateUrls.FallbackPayPalDonateUrl;

        Assert.True(HttpsUrlValidator.TryValidateHttpsUrl(value, out var uri, out var error));
        Assert.Null(error);
        Assert.NotNull(uri);
        Assert.Equal(Uri.UriSchemeHttps, uri!.Scheme);
        Assert.Equal("www.paypal.com", uri.Host, ignoreCase: true);
        Assert.False(string.IsNullOrEmpty(uri.Query));
        Assert.Contains("business=", uri.Query, StringComparison.Ordinal);
        Assert.Contains("currency_code=USD", uri.Query, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_missing_values(string? value)
    {
        Assert.False(HttpsUrlValidator.TryValidateHttpsUrl(value, out var uri, out var error));
        Assert.Null(uri);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("file:///tmp/x")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/relative/path")]
    [InlineData("example.com")]
    [InlineData("ftp://example.com")]
    public void Rejects_non_https_or_relative(string value)
    {
        Assert.False(HttpsUrlValidator.TryValidateHttpsUrl(value, out var uri, out var error));
        Assert.Null(uri);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData("https://user:pass@example.com/donate")]
    [InlineData("https://token@example.com")]
    public void Rejects_credentials_in_uri(string value)
    {
        Assert.False(HttpsUrlValidator.TryValidateHttpsUrl(value, out var uri, out var error));
        Assert.Null(uri);
        Assert.Contains("credential", error!, StringComparison.OrdinalIgnoreCase);
    }
}
