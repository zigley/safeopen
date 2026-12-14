using System.Text.Json;

namespace SafeOpen.Core.Sponsorship;

public static class SponsorConfigParser
{
    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static SponsorConfigParseResult Parse(string? json)
    {
        if (json is null)
        {
            return SponsorConfigParseResult.Fail("Sponsor config JSON is required.");
        }

        if (json.Length > SponsorFetchLimits.MaxJsonBytes)
        {
            return SponsorConfigParseResult.Fail(
                $"Sponsor config JSON exceeds {SponsorFetchLimits.MaxJsonBytes} bytes.");
        }

        if (string.IsNullOrWhiteSpace(json))
        {
            return SponsorConfigParseResult.Fail("Sponsor config JSON is empty.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, DocumentOptions);
        }
        catch (JsonException ex)
        {
            return SponsorConfigParseResult.Fail($"Invalid sponsor config JSON: {ex.Message}");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return SponsorConfigParseResult.Fail("Sponsor config root must be a JSON object.");
            }

            return ParseObject(document.RootElement);
        }
    }

    /// <summary>
    /// Picks a spot by UTC day-of-year rotation when multiple are present.
    /// </summary>
    public static SponsorSpot? PickSpot(IReadOnlyList<SponsorSpot> spots, DateTimeOffset utcNow)
    {
        ArgumentNullException.ThrowIfNull(spots);
        if (spots.Count == 0)
        {
            return null;
        }

        if (spots.Count == 1)
        {
            return spots[0];
        }

        var index = (utcNow.DayOfYear - 1) % spots.Count;
        if (index < 0)
        {
            index += spots.Count;
        }

        return spots[index];
    }

    private static SponsorConfigParseResult ParseObject(JsonElement root)
    {
        string? donateUrl = null;
        if (TryGetPropertyIgnoreCase(root, "donateUrl", out var donateElement))
        {
            if (donateElement.ValueKind is JsonValueKind.Null)
            {
                donateUrl = null;
            }
            else if (donateElement.ValueKind != JsonValueKind.String)
            {
                return SponsorConfigParseResult.Fail("\"donateUrl\" must be a string when present.");
            }
            else
            {
                var rawDonate = donateElement.GetString();
                if (!string.IsNullOrWhiteSpace(rawDonate))
                {
                    if (!HttpsUrlValidator.TryValidateHttpsUrl(rawDonate, out _, out var donateError))
                    {
                        return SponsorConfigParseResult.Fail($"Invalid donateUrl: {donateError}");
                    }

                    donateUrl = rawDonate.Trim();
                }
            }
        }

        var spots = new List<SponsorSpot>();
        if (TryGetPropertyIgnoreCase(root, "spots", out var spotsElement))
        {
            if (spotsElement.ValueKind is JsonValueKind.Null)
            {
                // treat as empty
            }
            else if (spotsElement.ValueKind != JsonValueKind.Array)
            {
                return SponsorConfigParseResult.Fail("\"spots\" must be an array when present.");
            }
            else
            {
                var index = 0;
                foreach (var item in spotsElement.EnumerateArray())
                {
                    var spotResult = ParseSpot(item, $"spots[{index}]");
                    if (!spotResult.Success)
                    {
                        return SponsorConfigParseResult.Fail(spotResult.Error!);
                    }

                    spots.Add(spotResult.Spot!);
                    index++;
                }
            }
        }
        else if (LooksLikeSpot(root))
        {
            // Convenience: a single spot object at the root (without a spots array).
            var spotResult = ParseSpot(root, "root");
            if (!spotResult.Success)
            {
                return SponsorConfigParseResult.Fail(spotResult.Error!);
            }

            spots.Add(spotResult.Spot!);
            // Single-spot convenience form should not also carry donateUrl as spot fields;
            // donateUrl was already parsed above if present.
        }

        return SponsorConfigParseResult.Ok(new SponsorRemoteConfig
        {
            DonateUrl = donateUrl,
            Spots = spots
        });
    }

    private static bool LooksLikeSpot(JsonElement root) =>
        TryGetPropertyIgnoreCase(root, "linkUrl", out _)
        || TryGetPropertyIgnoreCase(root, "text", out _)
        || TryGetPropertyIgnoreCase(root, "imageUrl", out _)
        || TryGetPropertyIgnoreCase(root, "label", out _);

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
    {
        if (element.TryGetProperty(name, out value))
        {
            return true;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static SpotParseResult ParseSpot(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return SpotParseResult.Fail($"{path} must be an object.");
        }

        if (!TryReadOptionalStringIgnoreCase(element, "text", path, out var text, out var textError))
        {
            return SpotParseResult.Fail(textError!);
        }

        if (!TryReadOptionalStringIgnoreCase(element, "imageUrl", path, out var imageUrl, out var imageUrlError))
        {
            return SpotParseResult.Fail(imageUrlError!);
        }

        if (!TryReadOptionalStringIgnoreCase(element, "linkUrl", path, out var linkUrl, out var linkUrlTypeError))
        {
            return SpotParseResult.Fail(linkUrlTypeError!);
        }

        if (!TryReadOptionalStringIgnoreCase(element, "label", path, out var labelRaw, out var labelTypeError))
        {
            return SpotParseResult.Fail(labelTypeError!);
        }

        if (!TryReadOptionalStringIgnoreCase(
                element,
                "preferredLabel",
                path,
                out var preferredLabelRaw,
                out var preferredLabelTypeError))
        {
            return SpotParseResult.Fail(preferredLabelTypeError!);
        }

        text ??= "";

        if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(imageUrl))
        {
            return SpotParseResult.Fail($"{path} requires non-empty \"text\" or \"imageUrl\".");
        }

        if (string.IsNullOrWhiteSpace(linkUrl))
        {
            return SpotParseResult.Fail($"{path} requires a non-empty https \"linkUrl\".");
        }

        if (!HttpsUrlValidator.TryValidateHttpsUrl(linkUrl, out _, out var linkError))
        {
            return SpotParseResult.Fail($"{path} invalid linkUrl: {linkError}");
        }

        if (!string.IsNullOrWhiteSpace(imageUrl)
            && !HttpsUrlValidator.TryValidateHttpsUrl(imageUrl, out _, out var imageError))
        {
            return SpotParseResult.Fail($"{path} invalid imageUrl: {imageError}");
        }

        // Wire "label" stays on values older clients already accept (Sponsored / Affiliate link).
        // Newer clients may set preferredLabel (e.g. From the developer) for accurate disclosure.
        if (!TryNormalizeLabel(labelRaw, out var label, out var labelError))
        {
            return SpotParseResult.Fail($"{path} {labelError}");
        }

        if (!string.IsNullOrWhiteSpace(preferredLabelRaw))
        {
            if (!TryNormalizeLabel(preferredLabelRaw, out var preferred, out var preferredError))
            {
                return SpotParseResult.Fail($"{path} preferredLabel: {preferredError}");
            }

            label = preferred;
        }

        return SpotParseResult.Ok(new SponsorSpot
        {
            Text = text.Trim(),
            ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim(),
            LinkUrl = linkUrl.Trim(),
            Label = label
        });
    }

    private static bool TryReadOptionalStringIgnoreCase(
        JsonElement element,
        string name,
        string path,
        out string? value,
        out string? error)
    {
        value = null;
        error = null;

        if (!TryGetPropertyIgnoreCase(element, name, out var property))
        {
            return true;
        }

        switch (property.ValueKind)
        {
            case JsonValueKind.Null:
                return true;
            case JsonValueKind.String:
                value = property.GetString();
                return true;
            case JsonValueKind.Undefined:
            case JsonValueKind.Object:
            case JsonValueKind.Array:
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
                error = $"{path} \"{name}\" must be a string or null.";
                return false;
            default:
                error = $"{path} \"{name}\" must be a string or null.";
                return false;
        }
    }

    private static bool TryNormalizeLabel(string? value, out string label, out string? error)
    {
        label = "Sponsored";
        error = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            label = "Sponsored";
            return true;
        }

        var trimmed = value.Trim();
        if (string.Equals(trimmed, "Sponsored", StringComparison.OrdinalIgnoreCase))
        {
            label = "Sponsored";
            return true;
        }

        if (string.Equals(trimmed, "Affiliate link", StringComparison.OrdinalIgnoreCase))
        {
            label = "Affiliate link";
            return true;
        }

        if (string.Equals(trimmed, "From the developer", StringComparison.OrdinalIgnoreCase))
        {
            label = "From the developer";
            return true;
        }

        error = "label must be \"Sponsored\", \"Affiliate link\", or \"From the developer\".";
        return false;
    }

    private sealed class SpotParseResult
    {
        public required bool Success { get; init; }
        public SponsorSpot? Spot { get; init; }
        public string? Error { get; init; }

        public static SpotParseResult Ok(SponsorSpot spot) =>
            new() { Success = true, Spot = spot };

        public static SpotParseResult Fail(string error) =>
            new() { Success = false, Error = error };
    }
}
