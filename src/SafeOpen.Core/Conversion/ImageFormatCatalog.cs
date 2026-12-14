using ImageMagick;
using SafeOpen.Core.Extensions;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// Supported image extensions for Magick.NET conversion (HEIC/HEIF read-only).
/// </summary>
public static class ImageFormatCatalog
{
    public static readonly IReadOnlyList<string> ReadableExtensions =
    [
        "jpg", "jpeg", "png", "webp", "heic", "heif", "bmp", "gif", "tiff", "tif", "ico"
    ];

    public static readonly IReadOnlyList<string> WritableExtensions =
    [
        "jpg", "jpeg", "png", "webp", "bmp", "gif", "tiff", "tif", "ico"
    ];

    public static bool IsReadable(string extension) =>
        ReadableExtensions.Contains(ExtensionNormalizer.Normalize(extension));

    public static bool IsWritable(string extension)
    {
        var ext = ExtensionNormalizer.Normalize(extension);
        if (ext is "heic" or "heif")
        {
            return false;
        }

        return WritableExtensions.Contains(ext);
    }

    public static string CanonicalExtension(string extension)
    {
        var ext = ExtensionNormalizer.Normalize(extension);
        return ext switch
        {
            "jpeg" => "jpg",
            "tif" => "tiff",
            _ => ext
        };
    }

    public static MagickFormat ToMagickFormat(string extension)
    {
        var ext = CanonicalExtension(extension);
        return ext switch
        {
            "jpg" => MagickFormat.Jpeg,
            "png" => MagickFormat.Png,
            "webp" => MagickFormat.WebP,
            "bmp" => MagickFormat.Bmp,
            "gif" => MagickFormat.Gif,
            "tiff" => MagickFormat.Tiff,
            "ico" => MagickFormat.Ico,
            "heic" => MagickFormat.Heic,
            "heif" => MagickFormat.Heif,
            "pdf" => MagickFormat.Pdf,
            _ => throw new NotSupportedException($"Unsupported image format: {extension}")
        };
    }
}
