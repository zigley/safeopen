using SafeOpen.Core.Sponsorship;

namespace SafeOpen.Core.Tests;

public sealed class SponsorConfigParserTests
{
    [Fact]
    public void Parses_valid_config_with_donate_url_and_spots()
    {
        const string json = """
            {
              "donateUrl": "https://www.paypal.com/donate/?hosted_button_id=ABC",
              "spots": [
                {
                  "text": "Affiliate offer",
                  "imageUrl": null,
                  "linkUrl": "https://example.com/a",
                  "label": "affiliate link"
                },
                {
                  "text": "Sponsored message",
                  "imageUrl": "https://cdn.example.com/spot.png",
                  "linkUrl": "https://example.com/s",
                  "label": "SPONSORED"
                }
              ]
            }
            """;

        var result = SponsorConfigParser.Parse(json);

        Assert.True(result.Success);
        Assert.NotNull(result.Config);
        Assert.Equal("https://www.paypal.com/donate/?hosted_button_id=ABC", result.Config!.DonateUrl);
        Assert.Equal(2, result.Config.Spots.Count);
        Assert.Equal("Affiliate link", result.Config.Spots[0].Label);
        Assert.Equal("Sponsored", result.Config.Spots[1].Label);
        Assert.Equal("https://cdn.example.com/spot.png", result.Config.Spots[1].ImageUrl);
    }

    [Fact]
    public void Rejects_http_donate_url()
    {
        const string json = """
            {
              "donateUrl": "http://paypal.example/donate",
              "spots": []
            }
            """;

        var result = SponsorConfigParser.Parse(json);

        Assert.False(result.Success);
        Assert.Contains("donateUrl", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_http_spot_link_url()
    {
        const string json = """
            {
              "spots": [
                {
                  "text": "Bad link",
                  "linkUrl": "http://example.com/offer",
                  "label": "Sponsored"
                }
              ]
            }
            """;

        var result = SponsorConfigParser.Parse(json);

        Assert.False(result.Success);
        Assert.Contains("linkUrl", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_oversized_json()
    {
        var padding = new string('a', SponsorFetchLimits.MaxJsonBytes);
        var json = $"{{\"donateUrl\":\"https://example.com/{padding}\",\"spots\":[]}}";

        Assert.True(json.Length > SponsorFetchLimits.MaxJsonBytes);

        var result = SponsorConfigParser.Parse(json);

        Assert.False(result.Success);
        Assert.Contains("exceeds", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_spot_without_text_or_image()
    {
        const string json = """
            {
              "spots": [
                {
                  "text": "  ",
                  "imageUrl": null,
                  "linkUrl": "https://example.com/x",
                  "label": "Sponsored"
                }
              ]
            }
            """;

        var result = SponsorConfigParser.Parse(json);

        Assert.False(result.Success);
        Assert.Contains("text", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_invalid_label()
    {
        const string json = """
            {
              "spots": [
                {
                  "text": "Hello",
                  "linkUrl": "https://example.com/x",
                  "label": "Promo"
                }
              ]
            }
            """;

        var result = SponsorConfigParser.Parse(json);

        Assert.False(result.Success);
        Assert.Contains("label", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Accepts_from_the_developer_label()
    {
        const string json = """
            {
              "spots": [
                {
                  "text": "Developer shop",
                  "linkUrl": "https://www.etsy.com/shop/example",
                  "label": "from the developer"
                }
              ]
            }
            """;

        var result = SponsorConfigParser.Parse(json);

        Assert.True(result.Success, result.Error);
        Assert.Single(result.Config!.Spots);
        Assert.Equal("From the developer", result.Config.Spots[0].Label);
    }

    [Fact]
    public void PreferredLabel_overrides_wire_label_for_new_clients()
    {
        const string json = """
            {
              "spots": [
                {
                  "text": "Developer shop",
                  "linkUrl": "https://www.etsy.com/shop/acultcreations",
                  "label": "Sponsored",
                  "preferredLabel": "From the developer"
                }
              ]
            }
            """;

        var result = SponsorConfigParser.Parse(json);

        Assert.True(result.Success, result.Error);
        Assert.Equal("From the developer", result.Config!.Spots[0].Label);
    }

    [Fact]
    public void PickSpot_returns_null_when_empty()
    {
        Assert.Null(SponsorConfigParser.PickSpot(Array.Empty<SponsorSpot>(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void PickSpot_returns_only_spot_when_single()
    {
        var spots = new[]
        {
            new SponsorSpot
            {
                Text = "Only",
                LinkUrl = "https://example.com/only",
                Label = "Sponsored"
            }
        };

        var picked = SponsorConfigParser.PickSpot(spots, new DateTimeOffset(2026, 6, 15, 0, 0, 0, TimeSpan.Zero));
        Assert.Same(spots[0], picked);
    }

    [Fact]
    public void PickSpot_rotates_by_day_of_year()
    {
        var spots = new[]
        {
            new SponsorSpot { Text = "A", LinkUrl = "https://example.com/a", Label = "Sponsored" },
            new SponsorSpot { Text = "B", LinkUrl = "https://example.com/b", Label = "Affiliate link" },
            new SponsorSpot { Text = "C", LinkUrl = "https://example.com/c", Label = "Sponsored" }
        };

        // DayOfYear 1 → index 0
        var day1 = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal("A", SponsorConfigParser.PickSpot(spots, day1)!.Text);

        // DayOfYear 2 → index 1
        var day2 = new DateTimeOffset(2026, 1, 2, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal("B", SponsorConfigParser.PickSpot(spots, day2)!.Text);

        // DayOfYear 4 → index 0 again
        var day4 = new DateTimeOffset(2026, 1, 4, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal("A", SponsorConfigParser.PickSpot(spots, day4)!.Text);
    }

    [Fact]
    public void Parses_repo_sponsor_spot_json_fixture()
    {
        var path = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "sponsor", "spot.json"));
        Assert.True(File.Exists(path), $"Expected fixture at {path}");

        var json = File.ReadAllText(path);
        Assert.DoesNotContain("EXAMPLE", json, StringComparison.Ordinal);

        var result = SponsorConfigParser.Parse(json);

        Assert.True(result.Success, result.Error);
        Assert.Equal(DonateUrls.FallbackPayPalDonateUrl, result.Config!.DonateUrl);
        Assert.Single(result.Config.Spots);
        Assert.DoesNotContain("EXAMPLE", result.Config.Spots[0].Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("From the developer", result.Config.Spots[0].Label);
        Assert.Equal("https://www.etsy.com/shop/acultcreations", result.Config.Spots[0].LinkUrl);
        Assert.Null(result.Config.Spots[0].ImageUrl);
        Assert.Contains("\"label\": \"Sponsored\"", json, StringComparison.Ordinal);
        Assert.Contains("\"preferredLabel\": \"From the developer\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Parses_pascal_case_property_names_from_cache_shape()
    {
        // Default System.Text.Json serialization uses PascalCase; the offline cache must still round-trip.
        const string json = """
            {
              "DonateUrl": "https://www.paypal.com/donate/?business=TEST",
              "Spots": [
                {
                  "Text": "Cached affiliate",
                  "ImageUrl": null,
                  "LinkUrl": "https://example.com/cached",
                  "Label": "Affiliate link"
                }
              ]
            }
            """;

        var result = SponsorConfigParser.Parse(json);

        Assert.True(result.Success, result.Error);
        Assert.Equal("https://www.paypal.com/donate/?business=TEST", result.Config!.DonateUrl);
        Assert.Single(result.Config.Spots);
        Assert.Equal("Cached affiliate", result.Config.Spots[0].Text);
        Assert.Equal("https://example.com/cached", result.Config.Spots[0].LinkUrl);
    }
}
