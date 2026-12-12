using System.IO.Compression;
using System.Text;

namespace SafeOpen.Core.Tests.TestFiles;

/// <summary>
/// Builds tiny synthetic sample files in a temp directory (no real binaries committed).
/// </summary>
internal sealed class SampleFileFactory : IDisposable
{
    private readonly string _root;
    private bool _disposed;

    public SampleFileFactory()
    {
        _root = Path.Combine(Path.GetTempPath(), "safeopen-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public string Root => _root;

    public string Write(string fileName, byte[] content)
    {
        var path = Path.Combine(_root, fileName);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(path, content);
        return path;
    }

    public string WriteText(string fileName, string content) =>
        Write(fileName, Encoding.UTF8.GetBytes(content));

    public string CreatePdf(string fileName = "sample.pdf") =>
        Write(fileName, "%PDF-1.4\n%âãÏÓ\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF\n"u8.ToArray());

    public string CreateJpeg(string fileName = "sample.jpg") =>
        Write(fileName, [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0xFF, 0xD9]);

    public string CreatePng(string fileName = "sample.png") =>
        Write(fileName,
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52
        ]);

    public string CreateGif(string fileName = "sample.gif") =>
        Write(fileName, "GIF89a"u8.ToArray().Concat(new byte[] { 0x01, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00 }).ToArray());

    public string CreateWebp(string fileName = "sample.webp")
    {
        var bytes = new byte[12];
        "RIFF"u8.CopyTo(bytes);
        BitConverter.TryWriteBytes(bytes.AsSpan(4), 4);
        "WEBP"u8.CopyTo(bytes.AsSpan(8));
        return Write(fileName, bytes);
    }

    public string CreateMz(string fileName = "sample.exe")
    {
        var bytes = new byte[64];
        bytes[0] = (byte)'M';
        bytes[1] = (byte)'Z';
        return Write(fileName, bytes);
    }

    public string CreateOle(string fileName = "sample.msi") =>
        Write(fileName, [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0x00, 0x00]);

    public string CreateElf(string fileName = "sample.elf") =>
        Write(fileName, [0x7F, (byte)'E', (byte)'L', (byte)'F', 0x02, 0x01, 0x01, 0x00]);

    public string CreateLnk(string fileName = "sample.lnk") =>
        Write(fileName, [0x4C, 0x00, 0x00, 0x00, 0x01, 0x14, 0x02, 0x00]);

    public string CreateBinaryStl(string fileName = "sample.stl", uint triangles = 1)
    {
        var bytes = new byte[84 + (50 * triangles)];
        Encoding.ASCII.GetBytes("binary stl header").CopyTo(bytes, 0);
        BitConverter.TryWriteBytes(bytes.AsSpan(80), triangles);
        return Write(fileName, bytes);
    }

    public string CreateAsciiStl(string fileName = "sample.stl") =>
        WriteText(fileName,
            """
            solid test
              facet normal 0 0 1
                outer loop
                  vertex 0 0 0
                  vertex 1 0 0
                  vertex 0 1 0
                endloop
              endfacet
            endsolid test
            """);

    public string CreatePlainZip(string fileName = "sample.zip")
    {
        var path = Path.Combine(_root, fileName);
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("readme.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("hello");
        }

        return path;
    }

    public string CreateFake3mfWithoutModel(string fileName = "fake.3mf")
    {
        var path = Path.Combine(_root, fileName);
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("Metadata/not-a-model.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("not a 3mf model");
        }

        return path;
    }

    public string Create3mf(string fileName = "sample.3mf")
    {
        var path = Path.Combine(_root, fileName);
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("3D/3dmodel.model");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("""<?xml version="1.0"?><model></model>""");
        }

        return path;
    }

    public string CreateDocx(string fileName = "sample.docx")
    {
        var path = Path.Combine(_root, fileName);
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            var contentTypes = archive.CreateEntry("[Content_Types].xml");
            using (var writer = new StreamWriter(contentTypes.Open()))
            {
                writer.Write("<Types></Types>");
            }

            var document = archive.CreateEntry("word/document.xml");
            using (var writer = new StreamWriter(document.Open()))
            {
                writer.Write("<w:document></w:document>");
            }
        }

        return path;
    }

    public string CreateXlsx(string fileName = "sample.xlsx")
    {
        var path = Path.Combine(_root, fileName);
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            var contentTypes = archive.CreateEntry("[Content_Types].xml");
            using (var writer = new StreamWriter(contentTypes.Open()))
            {
                writer.Write("<Types></Types>");
            }

            var workbook = archive.CreateEntry("xl/workbook.xml");
            using (var writer = new StreamWriter(workbook.Open()))
            {
                writer.Write("<workbook></workbook>");
            }
        }

        return path;
    }

    public string CreatePptx(string fileName = "sample.pptx")
    {
        var path = Path.Combine(_root, fileName);
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            var contentTypes = archive.CreateEntry("[Content_Types].xml");
            using (var writer = new StreamWriter(contentTypes.Open()))
            {
                writer.Write("<Types></Types>");
            }

            var slide = archive.CreateEntry("ppt/slides/slide1.xml");
            using (var writer = new StreamWriter(slide.Open()))
            {
                writer.Write("<p:sld></p:sld>");
            }
        }

        return path;
    }

    public string CreateScript(string fileName, string body) => WriteText(fileName, body);

    public string CreateText(string fileName = "sample.txt") =>
        WriteText(fileName, "Hello from SafeOpen tests.\n");

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup for temp test files.
        }
    }
}
