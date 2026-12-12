using SafeOpen.Core.Paths;
using SafeOpen.Core.Rules;

namespace SafeOpen.Core.Tests;

public sealed class JsonRulesStoreTests
{
    [Fact]
    public async Task First_run_writes_defaults()
    {
        var dir = CreateTempDir();
        try
        {
            var store = new JsonRulesStore(dir);
            Assert.False(File.Exists(store.RulesPath));

            var result = await store.LoadAsync();

            Assert.True(result.WroteDefaults);
            Assert.True(result.UsedDefaults);
            Assert.Null(result.Error);
            Assert.True(File.Exists(store.RulesPath));
            Assert.Equal(SafeOpenPaths.DefaultBambuStudioPath, result.Rules.BambuStudioPath);

            var stl = Assert.Single(result.Rules.Extensions, r => r.Extension == "stl");
            Assert.Equal(SafeOpenPaths.DefaultBambuStudioPath, stl.ApplicationPath);
            Assert.EndsWith(Path.Combine("3D Prints"), stl.TargetFolder, StringComparison.Ordinal);

            var pdf = Assert.Single(result.Rules.Extensions, r => r.Extension == "pdf");
            Assert.Equal(DefaultRulesFactory.ShellDefaultOpener, pdf.ApplicationPath);
            Assert.EndsWith(Path.Combine("PDFs"), pdf.TargetFolder, StringComparison.Ordinal);

            Assert.Contains(result.Rules.Extensions, r => r.Extension == "png"
                && r.TargetFolder is not null
                && r.TargetFolder.EndsWith(Path.Combine("SafeOpen"), StringComparison.Ordinal));
            Assert.Contains(result.Rules.Extensions, r => r.Extension == "docx"
                && r.TargetFolder is not null
                && r.TargetFolder.EndsWith(Path.Combine("Office"), StringComparison.Ordinal));
            Assert.Contains(result.Rules.Extensions, r => r.Extension == "zip"
                && r.TargetFolder is not null
                && r.TargetFolder.EndsWith(Path.Combine("Archives"), StringComparison.Ordinal));
            Assert.True(result.Rules.AutoSortEnabled);
            Assert.True(result.Rules.AutoSort);
        }
        finally
        {
            DeleteTempDir(dir);
        }
    }

    [Fact]
    public async Task Missing_autoSort_defaults_to_enabled()
    {
        var dir = CreateTempDir();
        try
        {
            var store = new JsonRulesStore(dir);
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(
                store.RulesPath,
                """{"bambuStudioPath":null,"extensions":[{"extension":"pdf","applicationPath":"default","targetFolder":"D:\\PDFs"}]}""");

            var result = await store.LoadAsync();

            Assert.Null(result.Error);
            Assert.Null(result.Rules.AutoSort);
            Assert.True(result.Rules.AutoSortEnabled);
        }
        finally
        {
            DeleteTempDir(dir);
        }
    }

    [Fact]
    public async Task AutoSort_false_is_honored()
    {
        var dir = CreateTempDir();
        try
        {
            var store = new JsonRulesStore(dir);
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(
                store.RulesPath,
                """{"autoSort":false,"extensions":[]}""");

            var result = await store.LoadAsync();

            Assert.False(result.Rules.AutoSort);
            Assert.False(result.Rules.AutoSortEnabled);
        }
        finally
        {
            DeleteTempDir(dir);
        }
    }

    [Fact]
    public async Task Invalid_json_falls_back_to_defaults_with_error()
    {
        var dir = CreateTempDir();
        try
        {
            var store = new JsonRulesStore(dir);
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(store.RulesPath, "{ this is not json");

            var result = await store.LoadAsync();

            Assert.True(result.UsedDefaults);
            Assert.False(result.WroteDefaults);
            Assert.NotNull(result.Error);
            Assert.Contains("Invalid JSON", result.Error, StringComparison.OrdinalIgnoreCase);
            Assert.NotEmpty(result.Rules.Extensions);
        }
        finally
        {
            DeleteTempDir(dir);
        }
    }

    [Fact]
    public async Task Invalid_shape_falls_back_to_defaults()
    {
        var dir = CreateTempDir();
        try
        {
            var store = new JsonRulesStore(dir);
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(store.RulesPath, """{"extensions":"nope"}""");

            var result = await store.LoadAsync();

            Assert.True(result.UsedDefaults);
            Assert.NotNull(result.Error);
            Assert.Contains("extensions", result.Error, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            DeleteTempDir(dir);
        }
    }

    [Fact]
    public async Task Null_extensions_loads_as_empty_without_crash()
    {
        var dir = CreateTempDir();
        try
        {
            var store = new JsonRulesStore(dir);
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(store.RulesPath, """{"bambuStudioPath":null,"extensions":null}""");

            var result = await store.LoadAsync();

            Assert.False(result.UsedDefaults);
            Assert.Null(result.Error);
            Assert.Empty(result.Rules.Extensions);
        }
        finally
        {
            DeleteTempDir(dir);
        }
    }

    [Fact]
    public async Task Valid_custom_rules_load()
    {
        var dir = CreateTempDir();
        try
        {
            var store = new JsonRulesStore(dir);
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(store.RulesPath,
                """
                {
                  "bambuStudioPath": "C:\\Custom\\bambu-studio.exe",
                  "extensions": [
                    { "extension": "STL", "applicationPath": "bambu", "targetFolder": "D:\\Prints" }
                  ]
                }
                """);

            var result = await store.LoadAsync();

            Assert.False(result.UsedDefaults);
            Assert.Null(result.Error);
            Assert.Equal(@"C:\Custom\bambu-studio.exe", result.Rules.BambuStudioPath);
            var stl = Assert.Single(result.Rules.Extensions);
            Assert.Equal("stl", stl.Extension);
            Assert.Equal("bambu", stl.ApplicationPath);
            Assert.Equal(@"D:\Prints", stl.TargetFolder);
        }
        finally
        {
            DeleteTempDir(dir);
        }
    }

    private static string CreateTempDir() =>
        Path.Combine(Path.GetTempPath(), "safeopen-rules-" + Guid.NewGuid().ToString("N"));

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
