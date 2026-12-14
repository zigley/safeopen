using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Extensions;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// Maps input extensions to supported output extensions / converters for menus and CLI validation.
/// </summary>
public sealed class ConversionRegistry
{
    private readonly IReadOnlyList<IConverter> _converters;

    public ConversionRegistry(IEnumerable<IConverter>? converters = null)
    {
        _converters = (converters ?? CreateDefaultConverters()).ToArray();
    }

    public IReadOnlyList<IConverter> Converters => _converters;

    public static ConversionRegistry CreateDefault(IWordDocumentExporter? wordExporter = null) =>
        new(CreateDefaultConverters(wordExporter));

    public static IReadOnlyList<IConverter> CreateDefaultConverters(IWordDocumentExporter? wordExporter = null)
    {
#pragma warning disable CA1416 // PDFtoImage targets desktop OSes; SafeOpen ships for Windows.
        return
        [
            new ImageMagickConverter(),
            new PdfToImageConverter(),
            new Mesh3dConverter(),
            new WordToPdfConverter(wordExporter)
        ];
#pragma warning restore CA1416
    }

    public IReadOnlyList<string> GetOutputExtensions(string inputExtension)
    {
        var input = ExtensionNormalizer.Normalize(inputExtension);
        return _converters
            .SelectMany(c => c.OutputExtensions.Where(o => c.CanConvert(input, o)))
            .Select(ImageFormatCatalog.CanonicalExtension)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
    }

    public bool TryGetConverter(string inputExtension, string outputExtension, out IConverter? converter)
    {
        var input = ExtensionNormalizer.Normalize(inputExtension);
        var output = ExtensionNormalizer.Normalize(outputExtension);
        // Prefer canonical image names for matching.
        if (ImageFormatCatalog.IsWritable(output) || output is "jpg" or "jpeg" or "tif" or "tiff")
        {
            output = ImageFormatCatalog.CanonicalExtension(output);
        }

        converter = _converters.FirstOrDefault(c => c.CanConvert(input, output));
        return converter is not null;
    }

    /// <summary>
    /// For multi-image → PDF, all sources must be readable images.
    /// </summary>
    public bool CanConvertSources(IReadOnlyList<string> sourcePaths, string outputExtension)
    {
        if (sourcePaths.Count == 0)
        {
            return false;
        }

        var output = ExtensionNormalizer.Normalize(outputExtension);
        if (sourcePaths.Count == 1)
        {
            var input = ExtensionNormalizer.Normalize(Path.GetExtension(sourcePaths[0]));
            return TryGetConverter(input, output, out _);
        }

        // Multi-select: only images → PDF is supported.
        if (output != "pdf")
        {
            return false;
        }

        return sourcePaths.All(p =>
        {
            var ext = ExtensionNormalizer.Normalize(Path.GetExtension(p));
            return ImageFormatCatalog.IsReadable(ext);
        });
    }
}
