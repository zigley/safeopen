using System.Globalization;
using System.Text;

namespace SafeOpen.Core.Conversion.Mesh;

public static class ObjMeshIO
{
    public static TriangleMesh Read(string path)
    {
        var vertices = new List<(float, float, float)>();
        var triangles = new List<(int, int, int)>();
        var notes = new List<string>();
        var sawMaterials = false;

        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("mtllib", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("usemtl", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("vn ", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("vt ", StringComparison.OrdinalIgnoreCase))
            {
                sawMaterials = true;
                continue;
            }

            if (line.StartsWith("v ", StringComparison.OrdinalIgnoreCase))
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 4)
                {
                    throw new InvalidDataException($"Invalid OBJ vertex: {line}");
                }

                vertices.Add((
                    float.Parse(parts[1], CultureInfo.InvariantCulture),
                    float.Parse(parts[2], CultureInfo.InvariantCulture),
                    float.Parse(parts[3], CultureInfo.InvariantCulture)));
                continue;
            }

            if (line.StartsWith("f ", StringComparison.OrdinalIgnoreCase))
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 4)
                {
                    throw new InvalidDataException($"Invalid OBJ face: {line}");
                }

                var indices = new int[parts.Length - 1];
                for (var i = 1; i < parts.Length; i++)
                {
                    var token = parts[i].Split('/')[0];
                    var idx = int.Parse(token, CultureInfo.InvariantCulture);
                    if (idx < 0)
                    {
                        idx = vertices.Count + idx + 1;
                    }

                    indices[i - 1] = idx - 1;
                }

                for (var i = 1; i < indices.Length - 1; i++)
                {
                    triangles.Add((indices[0], indices[i], indices[i + 1]));
                }
            }
        }

        if (sawMaterials)
        {
            notes.Add("OBJ materials/normals/UVs were ignored; mesh geometry only.");
        }

        return new TriangleMesh
        {
            Vertices = vertices,
            Triangles = triangles,
            Notes = notes
        };
    }

    public static void Write(string path, TriangleMesh mesh)
    {
        using var writer = new StreamWriter(path, false, new UTF8Encoding(false));
        writer.WriteLine("# SafeOpen OBJ");
        foreach (var (x, y, z) in mesh.Vertices)
        {
            writer.WriteLine(FormattableString.Invariant($"v {x} {y} {z}"));
        }

        foreach (var (a, b, c) in mesh.Triangles)
        {
            writer.WriteLine(FormattableString.Invariant($"f {a + 1} {b + 1} {c + 1}"));
        }
    }
}
