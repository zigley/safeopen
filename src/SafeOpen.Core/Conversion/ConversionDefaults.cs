namespace SafeOpen.Core.Conversion;

public static class ConversionDefaults
{
    public const int DefaultImageQuality = 90;
    public const int MinImageQuality = 1;
    public const int MaxImageQuality = 100;

    /// <summary>Default wall-clock timeout for a single conversion job.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(120);

    /// <summary>Default maximum input file size (500 MiB).</summary>
    public const long DefaultMaxInputBytes = 500L * 1024 * 1024;

    /// <summary>Magick.NET max width/height for a decoded image.</summary>
    public const int DefaultMaxImageDimension = 20_000;

    /// <summary>Magick.NET max pixel area (width × height).</summary>
    public const long DefaultMaxImagePixels = 100_000_000;
}
