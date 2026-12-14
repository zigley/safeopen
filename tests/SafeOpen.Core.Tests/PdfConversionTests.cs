using System.Text;
using SafeOpen.Core.Conversion;
using SafeOpen.Core.Hashing;

namespace SafeOpen.Core.Tests;

public sealed class PdfConversionTests
{
    [Fact]
    public async Task Pdf_to_png_writes_one_image_per_page()
    {
        MagickResourceLimitsConfigurator.EnsureConfigured();
        using var dir = new TempDir();
        var pdfPath = Path.Combine(dir.Path, "doc.pdf");
        await File.WriteAllBytesAsync(pdfPath, MinimalTwoPagePdf());

        var hasher = new Sha256FileHasher();
        var hash = await hasher.ComputeSha256Async(pdfPath);
        var service = new ConversionService();
        var result = await service.ConvertVerifiedAsync([pdfPath], [hash], "png", dir.Path);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(2, result.OutputPaths.Count);
        Assert.All(result.OutputPaths, p => Assert.True(File.Exists(p)));
        Assert.All(result.OutputPaths, p => Assert.Equal(".png", Path.GetExtension(p), ignoreCase: true));
    }

    /// <summary>Tiny valid 2-page PDF for PDFium (no Magick dependency).</summary>
    private static byte[] MinimalTwoPagePdf()
    {
        // Two blank pages via a compact PDF 1.4 document.
        const string pdf =
            """
            %PDF-1.4
            1 0 obj<< /Type /Catalog /Pages 2 0 R >>endobj
            2 0 obj<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>endobj
            3 0 obj<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Contents 5 0 R >>endobj
            4 0 obj<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Contents 6 0 R >>endobj
            5 0 obj<< /Length 0 >>stream
            endstream
            endobj
            6 0 obj<< /Length 0 >>stream
            endstream
            endobj
            xref
            0 7
            0000000000 65535 f 
            0000000009 00000 n 
            0000000058 00000 n 
            0000000125 00000 n 
            0000000208 00000 n 
            0000000291 00000 n 
            0000000338 00000 n 
            trailer<< /Size 7 /Root 1 0 R >>
            startxref
            385
            %%EOF
            """;
        return Encoding.ASCII.GetBytes(pdf.Replace("\r\n", "\n"));
    }

    private sealed class TempDir : IDisposable
    {
        public string Path { get; } =
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "safeopen-pdf-" + Guid.NewGuid().ToString("N"));

        public TempDir() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            try { Directory.Delete(Path, recursive: true); }
            catch { /* ignore */ }
        }
    }
}
