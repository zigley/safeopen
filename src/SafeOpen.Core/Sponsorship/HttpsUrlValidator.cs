namespace SafeOpen.Core.Sponsorship;

public static class HttpsUrlValidator
{
    public static bool TryValidateHttpsUrl(string? value, out Uri? uri, out string? error)
    {
        uri = null;
        error = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            error = "URL is required.";
            return false;
        }

        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var parsed))
        {
            error = "URL must be an absolute https URI.";
            return false;
        }

        if (!string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            error = "URL must use the https scheme.";
            return false;
        }

        if (!string.IsNullOrEmpty(parsed.UserInfo))
        {
            error = "URL must not include credentials.";
            return false;
        }

        uri = parsed;
        return true;
    }
}
