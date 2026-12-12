using SafeOpen.Core.Hashing;
using SafeOpen.Core.Models;
using SafeOpen.Core.Sorting;

namespace SafeOpen.Core.Tests;

public sealed class FileSorterTests
{
    [Fact]
    public async Task Execute_moves_file_and_records_hash()
    {
        var root = CreateTempDir();
        try
        {
            var sourceDir = Path.Combine(root, "Downloads");
            var targetDir = Path.Combine(root, "PDFs");
            Directory.CreateDirectory(sourceDir);
            var source = Path.Combine(sourceDir, "invoice.pdf");
            await File.WriteAllTextAsync(source, "hello-pdf");

            var sorter = new FileSorter();
            var route = Route(source, targetDir, allowSort: true);
            var plan = sorter.PlanMove(source, route, Rules(true), sortEnabled: true);

            Assert.True(plan.ShouldMove);
            Assert.Equal(Path.Combine(targetDir, "invoice.pdf"), plan.DestinationPath);

            var move = await sorter.ExecuteMoveAsync(plan);

            Assert.NotNull(move);
            Assert.False(File.Exists(source));
            Assert.True(File.Exists(plan.DestinationPath));
            Assert.Equal(await new Sha256FileHasher().ComputeSha256Async(plan.DestinationPath), move!.Sha256);
            Assert.False(move.Undone);
        }
        finally
        {
            DeleteTempDir(root);
        }
    }

    [Fact]
    public async Task Execute_uses_collision_name_when_target_exists()
    {
        var root = CreateTempDir();
        try
        {
            var sourceDir = Path.Combine(root, "Downloads");
            var targetDir = Path.Combine(root, "PDFs");
            Directory.CreateDirectory(sourceDir);
            Directory.CreateDirectory(targetDir);
            await File.WriteAllTextAsync(Path.Combine(targetDir, "invoice.pdf"), "existing");
            var source = Path.Combine(sourceDir, "invoice.pdf");
            await File.WriteAllTextAsync(source, "new");

            var sorter = new FileSorter();
            var plan = sorter.PlanMove(
                source,
                Route(source, targetDir, allowSort: true),
                Rules(true));

            Assert.Equal(Path.Combine(targetDir, "invoice (1).pdf"), plan.DestinationPath);

            var move = await sorter.ExecuteMoveAsync(plan);
            Assert.NotNull(move);
            Assert.True(File.Exists(Path.Combine(targetDir, "invoice.pdf")));
            Assert.True(File.Exists(Path.Combine(targetDir, "invoice (1).pdf")));
            Assert.Equal("new", await File.ReadAllTextAsync(Path.Combine(targetDir, "invoice (1).pdf")));
        }
        finally
        {
            DeleteTempDir(root);
        }
    }

    [Fact]
    public async Task Copy_delete_fallback_when_move_fails()
    {
        var root = CreateTempDir();
        try
        {
            var sourceDir = Path.Combine(root, "Downloads");
            var targetDir = Path.Combine(root, "PDFs");
            Directory.CreateDirectory(sourceDir);
            var source = Path.Combine(sourceDir, "doc.pdf");
            await File.WriteAllTextAsync(source, "payload");

            var moveAttempts = 0;
            var sorter = new FileSorter(
                new Sha256FileHasher(),
                File.Exists,
                path => Directory.CreateDirectory(path),
                (src, dest) =>
                {
                    moveAttempts++;
                    throw new IOException("cross-volume simulated");
                },
                (src, dest) => File.Copy(src, dest, overwrite: false),
                File.Delete,
                path => new FileInfo(path).Length);

            var plan = sorter.PlanMove(
                source,
                Route(source, targetDir, allowSort: true),
                Rules(true));

            var move = await sorter.ExecuteMoveAsync(plan);

            Assert.Equal(1, moveAttempts);
            Assert.NotNull(move);
            Assert.False(File.Exists(source));
            Assert.True(File.Exists(plan.DestinationPath));
            Assert.Equal("payload", await File.ReadAllTextAsync(plan.DestinationPath));
        }
        finally
        {
            DeleteTempDir(root);
        }
    }

    [Fact]
    public async Task Copy_fallback_aborts_when_hash_mismatches()
    {
        var root = CreateTempDir();
        try
        {
            var sourceDir = Path.Combine(root, "Downloads");
            var targetDir = Path.Combine(root, "PDFs");
            Directory.CreateDirectory(sourceDir);
            var source = Path.Combine(sourceDir, "doc.pdf");
            await File.WriteAllTextAsync(source, "payload");

            var hasher = new Sha256FileHasher();
            var sorter = new FileSorter(
                hasher,
                File.Exists,
                path => Directory.CreateDirectory(path),
                (_, _) => throw new IOException("move failed"),
                (src, dest) => File.WriteAllText(dest, "CORRUPTED"),
                File.Delete,
                path => new FileInfo(path).Length);

            var plan = sorter.PlanMove(
                source,
                Route(source, targetDir, allowSort: true),
                Rules(true));

            var ex = await Assert.ThrowsAsync<IOException>(() => sorter.ExecuteMoveAsync(plan));
            Assert.Contains("verification", ex.Message, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(source));
            Assert.False(File.Exists(plan.DestinationPath));
        }
        finally
        {
            DeleteTempDir(root);
        }
    }

    [Fact]
    public void Plan_skips_when_no_sort()
    {
        var sorter = new FileSorter();
        var plan = sorter.PlanMove(
            @"C:\Downloads\a.pdf",
            Route(@"C:\Downloads\a.pdf", @"C:\PDFs", allowSort: true),
            Rules(true),
            sortEnabled: false);

        Assert.False(plan.ShouldMove);
        Assert.Contains("--no-sort", plan.ReasonSkipped, StringComparison.OrdinalIgnoreCase);
    }

    private static RouteDecision Route(string file, string? target, bool allowSort) =>
        new()
        {
            FilePath = file,
            Kind = RouteKind.ShellDefault,
            TargetFolder = target,
            AllowAutoOpen = true,
            AllowAutoSort = allowSort
        };

    private static SafeOpenRules Rules(bool autoSort) =>
        new() { AutoSort = autoSort, Extensions = Array.Empty<ExtensionRule>() };

    private static string CreateTempDir() =>
        Path.Combine(Path.GetTempPath(), "safeopen-sort-" + Guid.NewGuid().ToString("N"));

    private static void DeleteTempDir(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }
}
