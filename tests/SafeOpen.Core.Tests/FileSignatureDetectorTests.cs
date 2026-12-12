using SafeOpen.Core.Detection;
using SafeOpen.Core.Tests.TestFiles;

namespace SafeOpen.Core.Tests;

public sealed class FileSignatureDetectorTests
{
    private readonly FileSignatureDetector _detector = new();

    [Fact]
    public async Task Detects_pdf()
    {
        using var files = new SampleFileFactory();
        var path = files.CreatePdf();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Pdf, result.DetectedType);
        Assert.Equal(DetectedFileTypes.Pdf, result.ClaimedType);
        Assert.False(result.IsMismatch);
        Assert.False(result.IsHighRiskMismatch);
    }

    [Fact]
    public async Task Detects_jpeg()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateJpeg();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Jpeg, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_png()
    {
        using var files = new SampleFileFactory();
        var path = files.CreatePng();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Png, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_gif()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateGif();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Gif, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_webp()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateWebp();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Webp, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_zip()
    {
        using var files = new SampleFileFactory();
        var path = files.CreatePlainZip();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Zip, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_3mf()
    {
        using var files = new SampleFileFactory();
        var path = files.Create3mf();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.ThreeMf, result.DetectedType);
        Assert.Equal(DetectedFileTypes.ThreeMf, result.ClaimedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Fake_3mf_without_model_is_zip_mismatch()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateFake3mfWithoutModel();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Zip, result.DetectedType);
        Assert.Equal(DetectedFileTypes.ThreeMf, result.ClaimedType);
        Assert.True(result.IsMismatch);
        Assert.False(result.IsHighRiskMismatch);
    }

    [Fact]
    public async Task Detects_docx()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateDocx();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Docx, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_xlsx()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateXlsx();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Xlsx, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_pptx()
    {
        using var files = new SampleFileFactory();
        var path = files.CreatePptx();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Pptx, result.DetectedType);
        Assert.Equal(DetectedFileTypes.Pptx, result.ClaimedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_binary_stl()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateBinaryStl();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Stl, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_ascii_stl()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateAsciiStl("ascii.stl");
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Stl, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_exe_mz()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateMz("tool.exe");
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Exe, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_dll_as_exe_family()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateMz("library.dll");
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Exe, result.DetectedType);
        Assert.Equal(DetectedFileTypes.Exe, result.ClaimedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_ole_msi()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateOle();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Ole, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_elf()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateElf();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Elf, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Theory]
    [InlineData("run.bat", "@echo off\r\necho hi\r\n")]
    [InlineData("run.cmd", "@echo off\r\necho hi\r\n")]
    [InlineData("run.ps1", "Write-Host 'hi'\n")]
    [InlineData("run.vbs", "WScript.Echo \"hi\"\n")]
    [InlineData("run.js", "console.log('hi');\n")]
    [InlineData("run.jse", "console.log('hi');\n")]
    [InlineData("run.wsf", "<job></job>\n")]
    [InlineData("run.hta", "<html></html>\n")]
    public async Task Detects_scripts_by_extension(string fileName, string body)
    {
        using var files = new SampleFileFactory();
        var path = files.CreateScript(fileName, body);
        var result = await _detector.DetectAsync(path);
        var expected = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        Assert.Equal(expected, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_lnk_by_signature()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateLnk();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Lnk, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_scr_mz_as_exe_without_mismatch()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateMz("screensaver.scr");
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Exe, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Detects_plain_text()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateText();
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Text, result.DetectedType);
        Assert.False(result.IsMismatch);
    }

    [Fact]
    public async Task Mz_named_pdf_is_high_risk_mismatch()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateMz("invoice.pdf");
        var result = await _detector.DetectAsync(path);
        Assert.Equal(DetectedFileTypes.Exe, result.DetectedType);
        Assert.Equal(DetectedFileTypes.Pdf, result.ClaimedType);
        Assert.Equal("pdf", result.Extension);
        Assert.True(result.IsMismatch);
        Assert.True(result.IsHighRiskMismatch);
        Assert.Contains("High-risk", result.WarningMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Mz_named_stl_is_high_risk_mismatch()
    {
        using var files = new SampleFileFactory();
        var path = files.CreateMz("model.stl");
        var result = await _detector.DetectAsync(path);
        Assert.True(result.IsHighRiskMismatch);
    }
}
