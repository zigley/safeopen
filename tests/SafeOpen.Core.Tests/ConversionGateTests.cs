using SafeOpen.Core.Conversion;
using SafeOpen.Core.Licensing;
using SafeOpen.Core.Tests.Fakes;

namespace SafeOpen.Core.Tests;

public sealed class ConversionGateTests
{
    [Fact]
    public async Task Word_converter_reports_not_installed_clearly()
    {
        var converter = new WordToPdfConverter(new MissingWordDocumentExporter());
        Assert.False(converter.CanConvert("exe", "pdf"));
        Assert.True(converter.CanConvert("docx", "pdf"));

        var temp = Path.GetTempFileName();
        try
        {
            var result = await converter.ConvertAsync(new ConversionRequest
            {
                SourcePaths = [temp],
                TargetExtension = "pdf"
            });

            Assert.False(result.Success);
            Assert.Contains("Microsoft Word", result.ErrorMessage);
            Assert.Contains("LibreOffice", result.ErrorMessage);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    [Fact]
    public void Registry_lists_valid_targets_only()
    {
        var registry = ConversionRegistry.CreateDefault(new MissingWordDocumentExporter());
        var imageOut = registry.GetOutputExtensions("png");
        Assert.Contains("jpg", imageOut);
        Assert.Contains("pdf", imageOut);
        Assert.DoesNotContain("heic", imageOut);

        var pdfOut = registry.GetOutputExtensions("pdf");
        Assert.Contains("png", pdfOut);
        Assert.Contains("jpg", pdfOut);
        Assert.DoesNotContain("stl", pdfOut);

        var meshOut = registry.GetOutputExtensions("stl");
        Assert.Contains("obj", meshOut);
        Assert.Contains("3mf", meshOut);
    }

    [Fact]
    public void License_evaluator_still_blocks_when_expired()
    {
        // Conversion uses the same AllowsFeatures gate as scan/open.
        var clock = new FakeClock();
        var evaluation = LicenseEvaluator.Evaluate(
            licensingRequired: true,
            live: new LicenseEntitlement(
                LicenseKind.None,
                IsActive: false,
                ExpirationUtc: null,
                SkuStoreId: null,
                QueriedAtUtc: clock.UtcNow,
                QuerySucceeded: true),
            cache: null,
            utcNow: clock.UtcNow,
            offlineGrace: TimeSpan.FromHours(72));

        Assert.Equal(LicenseAccessState.Expired, evaluation.State);
        Assert.False(evaluation.AllowsFeatures);
    }
}
