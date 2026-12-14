using ImageMagick;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Extensions;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// Image any→any via Magick.NET (Apache-2.0). HEIC/HEIF are read-only.
/// Also handles images→PDF (PDFsharp avoided: AGPL dual-license).
/// </summary>
public sealed class ImageMagickConverter : IConverter
{
    public string Id => "magick-image";

    public IReadOnlyCollection<string> InputExtensions { get; } =
        ImageFormatCatalog.ReadableExtensions.ToArray();

    public IReadOnlyCollection<string> OutputExtensions { get; } =
        ImageFormatCatalog.WritableExtensions
            .Select(ImageFormatCatalog.CanonicalExtension)
            .Distinct(StringComparer.Ordinal)
            .Concat(["pdf"])
            .ToArray();

    public bool SupportsMultipleInputs => true;

    public bool CanConvert(string inputExtension, string outputExtension)
    {
        var input = ExtensionNormalizer.Normalize(inputExtension);
        var output = ImageFormatCatalog.CanonicalExtension(outputExtension);

        if (output == "pdf")
        {
            return ImageFormatCatalog.IsReadable(input);
        }

        if (input == "pdf")
        {
            return false; // PDF→image is PdfToImageConverter
        }

        return ImageFormatCatalog.IsReadable(input) && ImageFormatCatalog.IsWritable(output);
    }

    public async Task<ConversionResult> ConvertAsync(
        ConversionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            MagickResourceLimitsConfigurator.EnsureConfigured();
            var target = ImageFormatCatalog.CanonicalExtension(request.TargetExtension);
            var quality = Math.Clamp(
                request.ImageQuality,
                ConversionDefaults.MinImageQuality,
                ConversionDefaults.MaxImageQuality);

            if (target == "pdf")
            {
                return await ConvertImagesToPdfAsync(request, quality, cancellationToken)
                    .ConfigureAwait(false);
            }

            if (request.SourcePaths.Count != 1)
            {
                return ConversionResult.Fail("Image format conversion accepts exactly one source file.");
            }

            return await ConvertSingleImageAsync(request, target, quality, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is MagickException or IOException or UnauthorizedAccessException
                                       or NotSupportedException or ArgumentException)
        {
            return ConversionResult.Fail($"Image conversion failed: {ex.Message}");
        }
    }

    private static async Task<ConversionResult> ConvertSingleImageAsync(
        ConversionRequest request,
        string target,
        int quality,
        CancellationToken cancellationToken)
    {
        var source = request.SourcePaths[0];
        var outDir = request.OutputDirectory
                     ?? Path.GetDirectoryName(source)
                     ?? throw new InvalidOperationException("Missing output directory.");
        var baseName = request.OriginalFileNames is { Count: > 0 }
            ? request.OriginalFileNames[0]
            : Path.GetFileName(source);
        var preferred = OutputPathSafety.SanitizeFileName(
            Path.GetFileNameWithoutExtension(baseName) + "." + target);
        var dest = ConversionOutputNamer.AllocateFile(outDir, preferred);

        request.Progress?.Report(new ConversionProgress
        {
            Message = $"Converting to .{target}…",
            Current = 0,
            Total = 1
        });

        await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var image = new MagickImage(source);
            ApplyMetadataPolicy(image, request.KeepMetadata);
            ApplyQuality(image, target, quality);
            image.Format = ImageFormatCatalog.ToMagickFormat(target);
            image.Write(dest);
        }, cancellationToken).ConfigureAwait(false);

        request.Progress?.Report(new ConversionProgress
        {
            Message = "Done.",
            Current = 1,
            Total = 1
        });

        var notes = new List<string>();
        if (!request.KeepMetadata)
        {
            notes.Add("EXIF/GPS/XMP metadata stripped from output.");
        }

        return ConversionResult.Ok(dest, notes.ToArray());
    }

    private static async Task<ConversionResult> ConvertImagesToPdfAsync(
        ConversionRequest request,
        int quality,
        CancellationToken cancellationToken)
    {
        if (request.SourcePaths.Count == 0)
        {
            return ConversionResult.Fail("No images to convert to PDF.");
        }

        var first = request.SourcePaths[0];
        var outDir = request.OutputDirectory
                     ?? Path.GetDirectoryName(first)
                     ?? throw new InvalidOperationException("Missing output directory.");
        var firstName = request.OriginalFileNames is { Count: > 0 }
            ? request.OriginalFileNames[0]
            : Path.GetFileName(first);
        var stem = request.SourcePaths.Count == 1
            ? Path.GetFileNameWithoutExtension(firstName)
            : Path.GetFileNameWithoutExtension(firstName) + "-images";
        var preferred = OutputPathSafety.SanitizeFileName(stem + ".pdf");
        var dest = ConversionOutputNamer.AllocateFile(outDir, preferred);

        var total = request.SourcePaths.Count;
        await Task.Run(() =>
        {
            using var collection = new MagickImageCollection();
            for (var i = 0; i < request.SourcePaths.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                request.Progress?.Report(new ConversionProgress
                {
                    Message = $"Adding page {i + 1} of {total}…",
                    Current = i,
                    Total = total
                });

                var image = new MagickImage(request.SourcePaths[i]);
                ApplyMetadataPolicy(image, request.KeepMetadata);
                ApplyQuality(image, "jpg", quality);
                image.Format = MagickFormat.Pdf;
                collection.Add(image);
            }

            collection.Write(dest);
        }, cancellationToken).ConfigureAwait(false);

        request.Progress?.Report(new ConversionProgress
        {
            Message = "Done.",
            Current = total,
            Total = total
        });

        var notes = new List<string> { $"Wrote {total} page(s) to PDF via Magick.NET." };
        if (!request.KeepMetadata)
        {
            notes.Add("EXIF/GPS/XMP metadata stripped from embedded images.");
        }

        return ConversionResult.Ok(dest, notes.ToArray());
    }

    internal static void ApplyMetadataPolicy(IMagickImage image, bool keepMetadata)
    {
        if (keepMetadata)
        {
            return;
        }

        // Strip profiles that commonly carry EXIF/GPS/XMP; also clear general profile bag.
        image.Strip();
    }

    private static void ApplyQuality(IMagickImage image, string target, int quality)
    {
        if (target is "jpg" or "jpeg" or "webp")
        {
            image.Quality = (uint)quality;
        }
    }
}
