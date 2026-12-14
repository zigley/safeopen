using SafeOpen.Core.Conversion;
using SafeOpen.Core.Conversion.Mesh;
using SafeOpen.Core.Hashing;

namespace SafeOpen.Core.Tests;

public sealed class MeshConversionTests
{
    [Fact]
    public async Task Stl_ascii_to_binary_to_3mf_to_obj_preserves_triangle_count()
    {
        using var dir = new TempDir();
        var ascii = Path.Combine(dir.Path, "box.stl");
        var mesh = SampleTriangle();
        StlMeshIO.WriteAscii(ascii, mesh);

        var hasher = new Sha256FileHasher();
        var service = new ConversionService();

        async Task<string> Convert(string source, string to)
        {
            var hash = await hasher.ComputeSha256Async(source);
            var result = await service.ConvertVerifiedAsync([source], [hash], to, dir.Path);
            Assert.True(result.Success, result.ErrorMessage);
            return result.OutputPaths[0];
        }

        var binary = await Convert(ascii, "stl");
        var threeMf = await Convert(binary, "3mf");
        var obj = await Convert(threeMf, "obj");
        var back = await Convert(obj, "stl");

        var original = StlMeshIO.Read(ascii);
        var final = StlMeshIO.Read(back);
        Assert.Equal(original.TriangleCount, final.TriangleCount);
        Assert.Equal(original.Vertices.Count, final.Vertices.Count);
        Assert.Equal(original.Vertices, final.Vertices);
        Assert.Equal(original.Triangles, final.Triangles);
    }

    private static TriangleMesh SampleTriangle() =>
        new()
        {
            Vertices =
            [
                (0f, 0f, 0f),
                (1f, 0f, 0f),
                (0f, 1f, 0f),
                (0f, 0f, 1f)
            ],
            Triangles =
            [
                (0, 1, 2),
                (0, 1, 3)
            ]
        };

    private sealed class TempDir : IDisposable
    {
        public string Path { get; } =
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "safeopen-mesh-" + Guid.NewGuid().ToString("N"));

        public TempDir() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            try { Directory.Delete(Path, recursive: true); }
            catch { /* ignore */ }
        }
    }
}
