using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SafeOpen.Core.Conversion.Mesh;

public static class StlMeshIO
{
    public static TriangleMesh Read(string path)
    {
        using var stream = File.OpenRead(path);
        if (LooksLikeAscii(stream))
        {
            stream.Position = 0;
            using var reader = new StreamReader(stream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            return ReadAscii(reader);
        }

        stream.Position = 0;
        return ReadBinary(stream);
    }

    public static void WriteAscii(string path, TriangleMesh mesh)
    {
        using var writer = new StreamWriter(path, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.WriteLine("solid SafeOpen");
        foreach (var (a, b, c) in mesh.Triangles)
        {
            var va = mesh.Vertices[a];
            var vb = mesh.Vertices[b];
            var vc = mesh.Vertices[c];
            var n = ComputeNormal(va, vb, vc);
            writer.WriteLine(FormattableString.Invariant($"  facet normal {n.X} {n.Y} {n.Z}"));
            writer.WriteLine("    outer loop");
            WriteVertex(writer, va);
            WriteVertex(writer, vb);
            WriteVertex(writer, vc);
            writer.WriteLine("    endloop");
            writer.WriteLine("  endfacet");
        }

        writer.WriteLine("endsolid SafeOpen");
    }

    public static void WriteBinary(string path, TriangleMesh mesh)
    {
        using var stream = File.Create(path);
        var header = new byte[80];
        Encoding.ASCII.GetBytes("SafeOpen STL").CopyTo(header, 0);
        stream.Write(header);
        Span<byte> countBuf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(countBuf, (uint)mesh.Triangles.Count);
        stream.Write(countBuf);

        Span<byte> facet = stackalloc byte[50];
        foreach (var (a, b, c) in mesh.Triangles)
        {
            var va = mesh.Vertices[a];
            var vb = mesh.Vertices[b];
            var vc = mesh.Vertices[c];
            var n = ComputeNormal(va, vb, vc);
            WriteFloat3(facet, 0, n);
            WriteFloat3(facet, 12, va);
            WriteFloat3(facet, 24, vb);
            WriteFloat3(facet, 36, vc);
            facet[48] = 0;
            facet[49] = 0;
            stream.Write(facet);
        }
    }

    private static void WriteVertex(StreamWriter writer, (float X, float Y, float Z) v) =>
        writer.WriteLine(FormattableString.Invariant($"      vertex {v.X} {v.Y} {v.Z}"));

    private static void WriteFloat3(Span<byte> buffer, int offset, (float X, float Y, float Z) v)
    {
        BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(offset, 4), v.X);
        BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(offset + 4, 4), v.Y);
        BinaryPrimitives.WriteSingleLittleEndian(buffer.Slice(offset + 8, 4), v.Z);
    }

    private static bool LooksLikeAscii(Stream stream)
    {
        Span<byte> probe = stackalloc byte[128];
        var read = stream.Read(probe);
        if (read < 5)
        {
            return false;
        }

        var text = Encoding.ASCII.GetString(probe[..read]);
        return text.StartsWith("solid", StringComparison.OrdinalIgnoreCase)
               && !text.Contains('\0');
    }

    private static TriangleMesh ReadBinary(Stream stream)
    {
        Span<byte> header = stackalloc byte[80];
        if (stream.Read(header) != 80)
        {
            throw new InvalidDataException("Truncated binary STL header.");
        }

        Span<byte> countBuf = stackalloc byte[4];
        if (stream.Read(countBuf) != 4)
        {
            throw new InvalidDataException("Truncated binary STL triangle count.");
        }

        var count = BinaryPrimitives.ReadUInt32LittleEndian(countBuf);
        if (count > 50_000_000)
        {
            throw new InvalidDataException("Binary STL triangle count is unreasonably large.");
        }

        var vertices = new List<(float, float, float)>();
        var triangles = new List<(int, int, int)>();
        var index = new Dictionary<(float, float, float), int>();
        Span<byte> facet = stackalloc byte[50];

        for (uint i = 0; i < count; i++)
        {
            if (stream.Read(facet) != 50)
            {
                throw new InvalidDataException("Truncated binary STL facet.");
            }

            var v1 = ReadFloat3(facet, 12);
            var v2 = ReadFloat3(facet, 24);
            var v3 = ReadFloat3(facet, 36);
            triangles.Add((AddVertex(vertices, index, v1), AddVertex(vertices, index, v2), AddVertex(vertices, index, v3)));
        }

        return new TriangleMesh { Vertices = vertices, Triangles = triangles };
    }

    private static TriangleMesh ReadAscii(TextReader reader)
    {
        var vertices = new List<(float, float, float)>();
        var triangles = new List<(int, int, int)>();
        var index = new Dictionary<(float, float, float), int>();
        var vertexRegex = new Regex(
            @"vertex\s+([+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?)\s+([+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?)\s+([+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        string? line;
        var pending = new List<(float, float, float)>(3);
        while ((line = reader.ReadLine()) is not null)
        {
            var match = vertexRegex.Match(line);
            if (!match.Success)
            {
                continue;
            }

            var v = (
                float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                float.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture),
                float.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture));
            pending.Add(v);
            if (pending.Count == 3)
            {
                triangles.Add((
                    AddVertex(vertices, index, pending[0]),
                    AddVertex(vertices, index, pending[1]),
                    AddVertex(vertices, index, pending[2])));
                pending.Clear();
            }
        }

        if (pending.Count != 0)
        {
            throw new InvalidDataException("ASCII STL ended with an incomplete facet.");
        }

        return new TriangleMesh { Vertices = vertices, Triangles = triangles };
    }

    private static (float X, float Y, float Z) ReadFloat3(ReadOnlySpan<byte> buffer, int offset) =>
        (
            BinaryPrimitives.ReadSingleLittleEndian(buffer.Slice(offset, 4)),
            BinaryPrimitives.ReadSingleLittleEndian(buffer.Slice(offset + 4, 4)),
            BinaryPrimitives.ReadSingleLittleEndian(buffer.Slice(offset + 8, 4)));

    private static int AddVertex(
        List<(float, float, float)> vertices,
        Dictionary<(float, float, float), int> index,
        (float, float, float) v)
    {
        if (index.TryGetValue(v, out var existing))
        {
            return existing;
        }

        var i = vertices.Count;
        vertices.Add(v);
        index[v] = i;
        return i;
    }

    private static (float X, float Y, float Z) ComputeNormal(
        (float X, float Y, float Z) a,
        (float X, float Y, float Z) b,
        (float X, float Y, float Z) c)
    {
        var ux = b.X - a.X;
        var uy = b.Y - a.Y;
        var uz = b.Z - a.Z;
        var vx = c.X - a.X;
        var vy = c.Y - a.Y;
        var vz = c.Z - a.Z;
        var nx = (uy * vz) - (uz * vy);
        var ny = (uz * vx) - (ux * vz);
        var nz = (ux * vy) - (uy * vx);
        var len = MathF.Sqrt((nx * nx) + (ny * ny) + (nz * nz));
        if (len < 1e-12f)
        {
            return (0, 0, 0);
        }

        return (nx / len, ny / len, nz / len);
    }
}
