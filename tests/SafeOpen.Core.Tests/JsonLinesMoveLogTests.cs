using SafeOpen.Core.Hashing;
using SafeOpen.Core.Models;
using SafeOpen.Core.Paths;
using SafeOpen.Core.Sorting;

namespace SafeOpen.Core.Tests;

public sealed class JsonLinesMoveLogTests
{
    [Fact]
    public void ParseLines_reads_json_lines_and_skips_junk()
    {
        var content =
            """
            {"timestamp":"2026-01-01T00:00:00Z","from":"C:\\a.pdf","to":"C:\\PDFs\\a.pdf","sha256":"abc","undone":false}
            not-json
            {"timestamp":"2026-01-02T00:00:00Z","from":"C:\\b.pdf","to":"C:\\PDFs\\b.pdf","sha256":"def","undone":true}

            """;

        var entries = MoveLogSelector.ParseLines(content);
        Assert.Equal(2, entries.Count);
        Assert.Equal(@"C:\a.pdf", entries[0].SourcePath);
        Assert.False(entries[0].Undone);
        Assert.True(entries[1].Undone);
    }

    [Fact]
    public void FindLastUndoableIndex_skips_already_undone()
    {
        var entries = new List<MoveRecord>
        {
            Rec("a", undone: true),
            Rec("b", undone: false),
            Rec("c", undone: true)
        };

        Assert.Equal(1, MoveLogSelector.FindLastUndoableIndex(entries));
        Assert.Equal(-1, MoveLogSelector.FindLastUndoableIndex(
        [
            Rec("a", undone: true),
            Rec("b", undone: true)
        ]));
    }

    [Fact]
    public async Task Append_list_and_undo_round_trip()
    {
        var root = CreateTempDir();
        try
        {
            var fromDir = Path.Combine(root, "Downloads");
            var toDir = Path.Combine(root, "PDFs");
            Directory.CreateDirectory(fromDir);
            Directory.CreateDirectory(toDir);

            var original = Path.Combine(fromDir, "note.pdf");
            var sorted = Path.Combine(toDir, "note.pdf");
            await File.WriteAllTextAsync(sorted, "contents");
            var hash = await new Sha256FileHasher().ComputeSha256Async(sorted);

            var log = new JsonLinesMoveLog(root);
            Assert.Equal(Path.Combine(root, SafeOpenPaths.MoveLogFileName), log.LogPath);

            await log.AppendAsync(new MoveRecord
            {
                SourcePath = original,
                DestinationPath = sorted,
                Sha256 = hash,
                MovedAtUtc = DateTimeOffset.UtcNow,
                Undone = false
            });

            var listed = await log.ListRecentAsync(20);
            Assert.Single(listed);
            Assert.False(listed[0].Undone);

            var undo = await log.UndoLastAsync();
            Assert.True(undo.Success);
            Assert.True(File.Exists(original));
            Assert.False(File.Exists(sorted));
            Assert.Equal("contents", await File.ReadAllTextAsync(original));

            listed = await log.ListRecentAsync(20);
            Assert.Single(listed);
            Assert.True(listed[0].Undone);

            var second = await log.UndoLastAsync();
            Assert.False(second.Success);
            Assert.Contains("No moves", second.Error, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            DeleteTempDir(root);
        }
    }

    [Fact]
    public async Task Undo_refuses_when_original_path_occupied()
    {
        var root = CreateTempDir();
        try
        {
            var fromDir = Path.Combine(root, "Downloads");
            var toDir = Path.Combine(root, "PDFs");
            Directory.CreateDirectory(fromDir);
            Directory.CreateDirectory(toDir);

            var original = Path.Combine(fromDir, "note.pdf");
            var sorted = Path.Combine(toDir, "note.pdf");
            await File.WriteAllTextAsync(sorted, "sorted");
            await File.WriteAllTextAsync(original, "someone-else");
            var hash = await new Sha256FileHasher().ComputeSha256Async(sorted);

            var log = new JsonLinesMoveLog(root);
            await log.AppendAsync(new MoveRecord
            {
                SourcePath = original,
                DestinationPath = sorted,
                Sha256 = hash,
                MovedAtUtc = DateTimeOffset.UtcNow,
                Undone = false
            });

            var undo = await log.UndoLastAsync();
            Assert.False(undo.Success);
            Assert.Contains("already exists", undo.Error, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(sorted));
        }
        finally
        {
            DeleteTempDir(root);
        }
    }

    [Fact]
    public async Task Undo_refuses_when_hash_changed()
    {
        var root = CreateTempDir();
        try
        {
            var fromDir = Path.Combine(root, "Downloads");
            var toDir = Path.Combine(root, "PDFs");
            Directory.CreateDirectory(fromDir);
            Directory.CreateDirectory(toDir);

            var original = Path.Combine(fromDir, "note.pdf");
            var sorted = Path.Combine(toDir, "note.pdf");
            await File.WriteAllTextAsync(sorted, "changed-later");

            var log = new JsonLinesMoveLog(root);
            await log.AppendAsync(new MoveRecord
            {
                SourcePath = original,
                DestinationPath = sorted,
                Sha256 = new string('a', 64),
                MovedAtUtc = DateTimeOffset.UtcNow,
                Undone = false
            });

            var undo = await log.UndoLastAsync();
            Assert.False(undo.Success);
            Assert.Contains("SHA-256", undo.Error, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(sorted));
            Assert.False(File.Exists(original));
        }
        finally
        {
            DeleteTempDir(root);
        }
    }

    private static MoveRecord Rec(string name, bool undone) =>
        new()
        {
            SourcePath = $@"C:\from\{name}",
            DestinationPath = $@"C:\to\{name}",
            Sha256 = "abc",
            MovedAtUtc = DateTimeOffset.UtcNow,
            Undone = undone
        };

    private static string CreateTempDir() =>
        Path.Combine(Path.GetTempPath(), "safeopen-movelog-" + Guid.NewGuid().ToString("N"));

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
