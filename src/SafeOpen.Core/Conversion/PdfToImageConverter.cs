using System.Runtime.Versioning;
using ImageMagick;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Extensions;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// PDF → one PNG/JPG per page via PDFtoImage (MIT, PDFium).
/// </summary>
[SupportedOSPlatform("windows")]
[SupportedOSPlatform("linux")]
[SupportedOSPlatform("macos")]
public sealed class PdfToImageConverter : IConverter
{
    public string Id => "pdf-to-image";

    public IReadOnlyCollection<string> InputExtensions { get; } = ["pdf"];

    public IReadOnlyCollection<string> OutputExtensions { get; } = ["png", "jpg", "jpeg"];

    public bool SupportsMultipleInputs => false;

    public bool CanConvert(string inputExtension, string outputExtension)
    {
        var input = ExtensionNormalizer.Normalize(inputExtension);
        var output = ImageFormatCatalog.CanonicalExtension(outputExtension);
        return input == "pdf" && output is "png" or "jpg";
    }

    public async Task<ConversionResult> ConvertAsync(
        ConversionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (request.SourcePaths.Count != 1)
            {
                return ConversionResult.Fail("PDF to images accepts exactly one PDF.");
            }

            var source = request.SourcePaths[0];
            var target = ImageFormatCatalog.CanonicalExtension(request.TargetExtension);
            if (target is not ("png" or "jpg"))
            {
                return ConversionResult.Fail("PDF pages can be exported as PNG or JPG only.");
            }

            var parent = request.OutputDirectory
                         ?? Path.GetDirectoryName(source)
                         ?? throw new InvalidOperationException("Missing output directory.");
            var originalName = request.OriginalFileNames is { Count: > 0 }
                ? request.OriginalFileNames[0]
                : Path.GetFileName(source);
            var folderName = OutputPathSafety.SanitizeFileName(
                Path.GetFileNameWithoutExtension(originalName),
                fallbackStem: "pdf-pages");
            var folder = ConversionOutputNamer.AllocateDirectory(parent, folderName);

            var quality = Math.Clamp(
                request.ImageQuality,
                ConversionDefaults.MinImageQuality,
                ConversionDefaults.MaxImageQuality);

            var outputs = await Task.Run(() =>
            {
                MagickResourceLimitsConfigurator.EnsureConfigured();
                var pdfForCount = File.ReadAllBytes(source);
                var pageCount = PDFtoImage.Conversion.GetPageCount(pdfForCount);
                if (pageCount <= 0)
                {
                    throw new InvalidOperationException("PDF has no pages.");
                }

                // Use byte[] overloads so PDFtoImage does not treat the path as Base64.
                var pdfBytes = File.ReadAllBytes(source);
                var paths = new List<string>(pageCount);
                for (var page = 0; page < pageCount; page++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    request.Progress?.Report(new ConversionProgress
                    {
                        Message = $"Rendering page {page + 1} of {pageCount}…",
                        Current = page,
                        Total = pageCount
                    });

                    var fileName = $"page-{page + 1:D3}.{target}";
                    var dest = ConversionOutputNamer.AllocateFile(folder, fileName);
                    if (target == "png")
                    {
                        PDFtoImage.Conversion.SavePng(dest, pdfBytes, page: new Index(page));
                    }
                    else
                    {
                        PDFtoImage.Conversion.SaveJpeg(dest, pdfBytes, page: new Index(page));
                    }

                    using var image = new MagickImage(dest);
                    ImageMagickConverter.ApplyMetadataPolicy(image, request.KeepMetadata);
                    if (target == "jpg")
                    {
                        image.Quality = (uint)quality;
                        image.Format = MagickFormat.Jpeg;
                    }
                    else
                    {
                        image.Format = MagickFormat.Png;
                    }

                    image.Write(dest);
                    paths.Add(dest);
                }

                return paths;
            }, cancellationToken).ConfigureAwait(false);

            request.Progress?.Report(new ConversionProgress
            {
                Message = "Done.",
                Current = outputs.Count,
                Total = outputs.Count
            });

            var notes = new List<string> { $"Wrote {outputs.Count} page image(s) into {folder}." };
            if (!request.KeepMetadata)
            {
                notes.Add("EXIF/GPS/XMP metadata stripped from page images.");
            }

            return ConversionResult.Ok(outputs, notes.ToArray());
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not TimeoutException)
        {
            return ConversionResult.Fail($"PDF to image failed: {ex.Message}");
        }
    }
}
