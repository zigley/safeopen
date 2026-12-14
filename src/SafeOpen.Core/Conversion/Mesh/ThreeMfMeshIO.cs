using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace SafeOpen.Core.Conversion.Mesh;

/// <summary>
/// Minimal 3MF reader/writer (core mesh only) per the 3MF core spec layout:
/// [Content_Types].xml, _rels/.rels, 3D/3dmodel.model.
/// </summary>
public static class ThreeMfMeshIO
{
    private static readonly XNamespace ModelNs = "http://schemas.microsoft.com/3dmanufacturing/core/2015/02";
    private static readonly XNamespace RelsNs = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static TriangleMesh Read(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        var modelEntry = archive.GetEntry("3D/3dmodel.model")
                         ?? throw new InvalidDataException("3MF missing 3D/3dmodel.model");
        using var stream = modelEntry.Open();
        var doc = XDocument.Load(stream);
        var vertices = new List<(float, float, float)>();
        var triangles = new List<(int, int, int)>();
        var notes = new List<string>();

        if (doc.Descendants(ModelNs + "basematerials").Any()
            || doc.Descendants(ModelNs + "colorgroup").Any())
        {
            notes.Add("3MF colors/materials were ignored; mesh geometry only.");
        }

        foreach (var v in doc.Descendants(ModelNs + "vertex"))
        {
            vertices.Add((
                float.Parse((string?)v.Attribute("x") ?? "0", CultureInfo.InvariantCulture),
                float.Parse((string?)v.Attribute("y") ?? "0", CultureInfo.InvariantCulture),
                float.Parse((string?)v.Attribute("z") ?? "0", CultureInfo.InvariantCulture)));
        }

        foreach (var t in doc.Descendants(ModelNs + "triangle"))
        {
            triangles.Add((
                int.Parse((string?)t.Attribute("v1") ?? "0", CultureInfo.InvariantCulture),
                int.Parse((string?)t.Attribute("v2") ?? "0", CultureInfo.InvariantCulture),
                int.Parse((string?)t.Attribute("v3") ?? "0", CultureInfo.InvariantCulture)));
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
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);

        WriteEntry(archive, "[Content_Types].xml",
            """
            <?xml version="1.0" encoding="UTF-8"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
              <Default Extension="model" ContentType="application/vnd.ms-package.3dmanufacturing-3dmodel+xml"/>
            </Types>
            """);

        WriteEntry(archive, "_rels/.rels",
            """
            <?xml version="1.0" encoding="UTF-8"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Target="/3D/3dmodel.model" Id="rel0" Type="http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel"/>
            </Relationships>
            """);

        var sb = new StringBuilder();
        sb.AppendLine("""<?xml version="1.0" encoding="UTF-8"?>""");
        sb.AppendLine($"""<model unit="millimeter" xml:lang="en-US" xmlns="{ModelNs}">""");
        sb.AppendLine("  <resources>");
        sb.AppendLine("""    <object id="1" type="model">""");
        sb.AppendLine("      <mesh>");
        sb.AppendLine("        <vertices>");
        foreach (var (x, y, z) in mesh.Vertices)
        {
            sb.AppendLine(FormattableString.Invariant($"""          <vertex x="{x}" y="{y}" z="{z}" />"""));
        }

        sb.AppendLine("        </vertices>");
        sb.AppendLine("        <triangles>");
        foreach (var (a, b, c) in mesh.Triangles)
        {
            sb.AppendLine(FormattableString.Invariant($"""          <triangle v1="{a}" v2="{b}" v3="{c}" />"""));
        }

        sb.AppendLine("        </triangles>");
        sb.AppendLine("      </mesh>");
        sb.AppendLine("    </object>");
        sb.AppendLine("  </resources>");
        sb.AppendLine("  <build>");
        sb.AppendLine("""    <item objectid="1" />""");
        sb.AppendLine("  </build>");
        sb.AppendLine("</model>");

        WriteEntry(archive, "3D/3dmodel.model", sb.ToString());
    }

    private static void WriteEntry(ZipArchive archive, string entryName, string content)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(content);
    }
}
