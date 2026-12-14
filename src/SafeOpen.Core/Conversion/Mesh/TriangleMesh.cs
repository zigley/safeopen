namespace SafeOpen.Core.Conversion.Mesh;

/// <summary>
/// Simple triangle mesh (vertices + triangle indices). Colors/materials are dropped.
/// </summary>
public sealed class TriangleMesh
{
    public required IReadOnlyList<(float X, float Y, float Z)> Vertices { get; init; }
    public required IReadOnlyList<(int A, int B, int C)> Triangles { get; init; }
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    public int TriangleCount => Triangles.Count;
}
