using SafeOpen.Core.Sorting;

namespace SafeOpen.Core.Tests;

public sealed class CollisionNamerTests
{
    [Fact]
    public void Prefers_original_name_when_free()
    {
        var path = CollisionNamer.AllocatePath(
            @"C:\PDFs",
            "report.pdf",
            _ => false);

        Assert.Equal(Path.Combine(@"C:\PDFs", "report.pdf"), path);
    }

    [Fact]
    public void Appends_numeric_suffix_on_collision()
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Path.Combine(@"C:\PDFs", "report.pdf"),
            Path.Combine(@"C:\PDFs", "report (1).pdf")
        };

        var path = CollisionNamer.AllocatePath(
            @"C:\PDFs",
            "report.pdf",
            existing.Contains);

        Assert.Equal(Path.Combine(@"C:\PDFs", "report (2).pdf"), path);
    }

    [Fact]
    public void Handles_files_without_extension()
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Path.Combine(@"C:\Docs", "README")
        };

        var path = CollisionNamer.AllocatePath(
            @"C:\Docs",
            "README",
            existing.Contains);

        Assert.Equal(Path.Combine(@"C:\Docs", "README (1)"), path);
    }
}
