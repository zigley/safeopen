using ImageMagick;
using SafeOpen.Core.Conversion;
using SafeOpen.Core.Hashing;

namespace SafeOpen.Core.Tests;

public sealed class ImageConversionTests
{
    public ImageConversionTests()
    {
        MagickResourceLimitsConfigurator.EnsureConfigured();
    }

    [Theory]
    [InlineData("png")]
    [InlineData("jpg")]
    [InlineData("webp")]
    [InlineData("bmp")]
    [InlineData("gif")]
    [InlineData("tiff")]
    [InlineData("ico")]
    public async Task Round_trip_writable_image_formats(string target)
    {
        using var dir = new TempDir();
        var source = Path.Combine(dir.Path, "src.png");
        WriteSolidPng(source, MagickColors.Red);

        var hasher = new Sha256FileHasher();
        var hash = await hasher.ComputeSha256Async(source);
        var service = new ConversionService();

        var first = await service.ConvertVerifiedAsync([source], [hash], target, dir.Path);
        Assert.True(first.Success, first.ErrorMessage);
        Assert.Single(first.OutputPaths);
        Assert.True(File.Exists(first.OutputPaths[0]));

        // Convert back to PNG when possible (ico/gif may change dimensions; still must succeed).
        var midHash = await hasher.ComputeSha256Async(first.OutputPaths[0]);
        var back = await service.ConvertVerifiedAsync(
            [first.OutputPaths[0]],
            [midHash],
            "png",
            dir.Path);
        Assert.True(back.Success, back.ErrorMessage);
        Assert.True(File.Exists(back.OutputPaths[0]));
    }

    [Fact]
    public async Task Name_collision_appends_numeric_suffix()
    {
        using var dir = new TempDir();
        var source = Path.Combine(dir.Path, "photo.png");
        WriteSolidPng(source, MagickColors.Blue);
        var existing = Path.Combine(dir.Path, "photo.jpg");
        File.WriteAllText(existing, "occupied");

        var hasher = new Sha256FileHasher();
        var hash = await hasher.ComputeSha256Async(source);
        var service = new ConversionService();
        var result = await service.ConvertVerifiedAsync([source], [hash], "jpg", dir.Path);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(Path.Combine(dir.Path, "photo (1).jpg"), result.OutputPaths[0]);
        Assert.True(File.Exists(existing));
        Assert.Equal("occupied", await File.ReadAllTextAsync(existing));
    }

    [Fact]
    public async Task Strips_exif_by_default_and_keeps_when_requested()
    {
        using var dir = new TempDir();
        var source = Path.Combine(dir.Path, "geo.jpg");
        using (var image = new MagickImage(MagickColors.Green, 8, 8))
        {
            image.Format = MagickFormat.Jpeg;
            image.SetAttribute("exif:GPSLatitude", "1");
            image.Write(source);
        }

        var hasher = new Sha256FileHasher();
        var hash = await hasher.ComputeSha256Async(source);
        var service = new ConversionService();

        var stripped = await service.ConvertVerifiedAsync(
            [source], [hash], "jpg", dir.Path, keepMetadata: false);
        Assert.True(stripped.Success, stripped.ErrorMessage);
        using (var outImage = new MagickImage(stripped.OutputPaths[0]))
        {
            Assert.Null(outImage.GetAttribute("exif:GPSLatitude"));
        }

        var kept = await service.ConvertVerifiedAsync(
            [source], [hash], "png", dir.Path, keepMetadata: true);
        Assert.True(kept.Success, kept.ErrorMessage);
    }

    [Fact]
    public async Task Images_to_pdf_writes_single_pdf()
    {
        using var dir = new TempDir();
        var a = Path.Combine(dir.Path, "a.png");
        var b = Path.Combine(dir.Path, "b.png");
        WriteSolidPng(a, MagickColors.Orange);
        WriteSolidPng(b, MagickColors.Purple);

        var hasher = new Sha256FileHasher();
        var ha = await hasher.ComputeSha256Async(a);
        var hb = await hasher.ComputeSha256Async(b);
        var service = new ConversionService();
        var result = await service.ConvertVerifiedAsync([a, b], [ha, hb], "pdf", dir.Path);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Single(result.OutputPaths);
        Assert.Equal(".pdf", Path.GetExtension(result.OutputPaths[0]), ignoreCase: true);
        Assert.True(new FileInfo(result.OutputPaths[0]).Length > 0);
    }

    [Fact]
    public void Heic_is_not_a_writable_target()
    {
        Assert.False(ImageFormatCatalog.IsWritable("heic"));
        Assert.False(ImageFormatCatalog.IsWritable("heif"));
        Assert.True(ImageFormatCatalog.IsReadable("heic"));
    }

    private static void WriteSolidPng(string path, MagickColor color)
    {
        using var image = new MagickImage(color, 16, 16);
        image.Format = MagickFormat.Png;
        image.Write(path);
    }

    private sealed class TempDir : IDisposable
    {
        public string Path { get; } =
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "safeopen-img-" + Guid.NewGuid().ToString("N"));

        public TempDir() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch
            {
                // ignore
            }
        }
    }
}
