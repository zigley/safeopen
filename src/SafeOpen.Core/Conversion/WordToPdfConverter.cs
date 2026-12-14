using System.Runtime.InteropServices;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Extensions;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// Word (.docx/.doc/.rtf) → PDF via Word COM or LibreOffice. Testable via <see cref="IWordDocumentExporter"/>.
/// </summary>
public sealed class WordToPdfConverter : IConverter
{
    private readonly IWordDocumentExporter _exporter;

    public WordToPdfConverter(IWordDocumentExporter? exporter = null)
    {
        _exporter = exporter ?? CreateDefaultExporter();
    }

    public string Id => "word-to-pdf";

    public IReadOnlyCollection<string> InputExtensions { get; } = ["docx", "doc", "rtf"];

    public IReadOnlyCollection<string> OutputExtensions { get; } = ["pdf"];

    public bool SupportsMultipleInputs => false;

    public bool CanConvert(string inputExtension, string outputExtension)
    {
        var input = ExtensionNormalizer.Normalize(inputExtension);
        var output = ExtensionNormalizer.Normalize(outputExtension);
        return InputExtensions.Contains(input) && output == "pdf";
    }

    public async Task<ConversionResult> ConvertAsync(
        ConversionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (request.SourcePaths.Count != 1)
            {
                return ConversionResult.Fail("Word to PDF accepts exactly one document.");
            }

            if (!_exporter.IsAvailable)
            {
                return ConversionResult.Fail(_exporter.UnavailableMessage);
            }

            var source = request.SourcePaths[0];
            var outDir = request.OutputDirectory
                         ?? Path.GetDirectoryName(source)
                         ?? throw new InvalidOperationException("Missing output directory.");
            var originalName = request.OriginalFileNames is { Count: > 0 }
                ? request.OriginalFileNames[0]
                : Path.GetFileName(source);
            var preferred = OutputPathSafety.SanitizeFileName(
                Path.GetFileNameWithoutExtension(originalName) + ".pdf");
            var dest = ConversionOutputNamer.AllocateFile(outDir, preferred);

            request.Progress?.Report(new ConversionProgress
            {
                Message = "Converting Word document to PDF…",
                Current = 0,
                Total = 1
            });

            await ConversionTimeout.RunAsync(
                    request.Timeout,
                    async ct =>
                    {
                        await _exporter.ExportToPdfAsync(source, dest, ct).ConfigureAwait(false);
                        return true;
                    },
                    onTimeoutKill: _exporter.KillRunningExport,
                    cancellationToken)
                .ConfigureAwait(false);

            request.Progress?.Report(new ConversionProgress
            {
                Message = "Done.",
                Current = 1,
                Total = 1
            });

            return ConversionResult.Ok(dest);
        }
        catch (TimeoutException ex)
        {
            return ConversionResult.Fail(ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or InvalidOperationException or COMException
                                       or ArgumentException)
        {
            return ConversionResult.Fail($"Word to PDF failed: {ex.Message}");
        }
    }

    private static IWordDocumentExporter CreateDefaultExporter()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WordDocumentExporter();
        }

        return new UnavailableWordDocumentExporter();
    }
}

/// <summary>Non-Windows / missing Office stub.</summary>
public sealed class UnavailableWordDocumentExporter : IWordDocumentExporter
{
    public bool IsAvailable => false;

    public string UnavailableMessage =>
        "Word to PDF needs Microsoft Word or the free LibreOffice (soffice.exe). Neither was found.";

    public Task ExportToPdfAsync(string sourcePath, string destinationPdfPath, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(UnavailableMessage);

    public void KillRunningExport()
    {
    }
}

/// <summary>Test double that pretends Office is missing.</summary>
public sealed class MissingWordDocumentExporter : IWordDocumentExporter
{
    public bool IsAvailable => false;

    public string UnavailableMessage =>
        "Word to PDF needs Microsoft Word or the free LibreOffice (soffice.exe). Neither was found.";

    public Task ExportToPdfAsync(string sourcePath, string destinationPdfPath, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(UnavailableMessage);

    public void KillRunningExport()
    {
    }
}
