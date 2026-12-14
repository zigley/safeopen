namespace SafeOpen.Core.Conversion;

/// <summary>
/// Request to convert validated source file path(s) into a target extension.
/// </summary>
public sealed class ConversionRequest
{
    public required IReadOnlyList<string> SourcePaths { get; init; }

    /// <summary>
    /// Optional display/base names for outputs (usually original file names before TOCTOU snapshot).
    /// When null, stems are taken from <see cref="SourcePaths"/>.
    /// </summary>
    public IReadOnlyList<string>? OriginalFileNames { get; init; }

    /// <summary>Normalized target extension without a leading dot (e.g. <c>jpg</c>).</summary>
    public required string TargetExtension { get; init; }

    /// <summary>
    /// Directory for outputs. When null, uses the directory of the first source file.
    /// </summary>
    public string? OutputDirectory { get; init; }

    /// <summary>JPEG/WebP quality (1–100). Default 90.</summary>
    public int ImageQuality { get; init; } = ConversionDefaults.DefaultImageQuality;

    /// <summary>
    /// When false (default), strip EXIF/GPS/XMP profiles from image outputs.
    /// </summary>
    public bool KeepMetadata { get; init; }

    public TimeSpan Timeout { get; init; } = ConversionDefaults.DefaultTimeout;

    public long MaxInputBytes { get; init; } = ConversionDefaults.DefaultMaxInputBytes;

    public IProgress<ConversionProgress>? Progress { get; init; }
}
