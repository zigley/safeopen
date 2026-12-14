using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Conversion.Mesh;
using SafeOpen.Core.Extensions;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// STL (ASCII/binary) ↔ OBJ ↔ 3MF mesh conversion. Colors/materials dropped with a note.
/// </summary>
public sealed class Mesh3dConverter : IConverter
{
    public string Id => "mesh-3d";

    public IReadOnlyCollection<string> InputExtensions { get; } = ["stl", "obj", "3mf"];

    public IReadOnlyCollection<string> OutputExtensions { get; } = ["stl", "obj", "3mf"];

    public bool SupportsMultipleInputs => false;

    public bool CanConvert(string inputExtension, string outputExtension)
    {
        var input = ExtensionNormalizer.Normalize(inputExtension);
        var output = ExtensionNormalizer.Normalize(outputExtension);
        return InputExtensions.Contains(input) && OutputExtensions.Contains(output);
    }

    public async Task<ConversionResult> ConvertAsync(
        ConversionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (request.SourcePaths.Count != 1)
            {
                return ConversionResult.Fail("3D conversion accepts exactly one mesh file.");
            }

            var source = request.SourcePaths[0];
            var inputExt = ExtensionNormalizer.Normalize(Path.GetExtension(source));
            var target = ExtensionNormalizer.Normalize(request.TargetExtension);
            if (!CanConvert(inputExt, target))
            {
                return ConversionResult.Fail($"Cannot convert .{inputExt} to .{target}.");
            }

            var outDir = request.OutputDirectory
                         ?? Path.GetDirectoryName(source)
                         ?? throw new InvalidOperationException("Missing output directory.");
            var originalName = request.OriginalFileNames is { Count: > 0 }
                ? request.OriginalFileNames[0]
                : Path.GetFileName(source);
            var preferred = OutputPathSafety.SanitizeFileName(
                Path.GetFileNameWithoutExtension(originalName) + "." + target);
            var dest = ConversionOutputNamer.AllocateFile(outDir, preferred);

            request.Progress?.Report(new ConversionProgress
            {
                Message = $"Converting mesh to .{target}…",
                Current = 0,
                Total = 1
            });

            var notes = await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var mesh = ReadMesh(source, inputExt);
                WriteMesh(dest, target, mesh);
                var list = new List<string>(mesh.Notes)
                {
                    $"Triangles: {mesh.TriangleCount}; vertices: {mesh.Vertices.Count}."
                };
                return list;
            }, cancellationToken).ConfigureAwait(false);

            request.Progress?.Report(new ConversionProgress
            {
                Message = "Done.",
                Current = 1,
                Total = 1
            });

            return ConversionResult.Ok(dest, notes.ToArray());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or InvalidDataException or FormatException
                                       or ArgumentException or NotSupportedException)
        {
            return ConversionResult.Fail($"3D conversion failed: {ex.Message}");
        }
    }

    private static TriangleMesh ReadMesh(string path, string ext) =>
        ext switch
        {
            "stl" => StlMeshIO.Read(path),
            "obj" => ObjMeshIO.Read(path),
            "3mf" => ThreeMfMeshIO.Read(path),
            _ => throw new NotSupportedException($"Unsupported mesh input: .{ext}")
        };

    private static void WriteMesh(string path, string ext, TriangleMesh mesh)
    {
        switch (ext)
        {
            case "stl":
                // Prefer binary STL for compactness; ASCII remains available via round-trip tests.
                StlMeshIO.WriteBinary(path, mesh);
                break;
            case "obj":
                ObjMeshIO.Write(path, mesh);
                break;
            case "3mf":
                ThreeMfMeshIO.Write(path, mesh);
                break;
            default:
                throw new NotSupportedException($"Unsupported mesh output: .{ext}");
        }
    }
}
