using SafeOpen.Core.Models;
using SafeOpen.Core.Rules;
using SafeOpen.Core.Sorting;

namespace SafeOpen.Core.Tests;

public sealed class SortEligibilityTests
{
    [Fact]
    public void Eligible_when_auto_sort_and_target_differ()
    {
        var dir = CreateTempDir();
        var target = Path.Combine(dir, "PDFs");
        Directory.CreateDirectory(target);
        var file = Path.Combine(dir, "Downloads", "a.pdf");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "x");

        try
        {
            var reason = SortEligibility.GetSkipReason(
                file,
                Route(file, target, allowSort: true),
                Rules(autoSort: true),
                sortEnabled: true);

            Assert.Null(reason);
        }
        finally
        {
            DeleteTempDir(dir);
        }
    }

    [Fact]
    public void Skips_when_already_in_target_folder()
    {
        var dir = CreateTempDir();
        var target = Path.Combine(dir, "PDFs");
        Directory.CreateDirectory(target);
        var file = Path.Combine(target, "a.pdf");
        File.WriteAllText(file, "x");

        try
        {
            var reason = SortEligibility.GetSkipReason(
                file,
                Route(file, target, allowSort: true),
                Rules(autoSort: true),
                sortEnabled: true);

            Assert.Contains("already", reason, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            DeleteTempDir(dir);
        }
    }

    [Fact]
    public void Skips_executables_via_allow_auto_sort_false()
    {
        var reason = SortEligibility.GetSkipReason(
            @"C:\Downloads\run.exe",
            Route(@"C:\Downloads\run.exe", @"C:\Apps", allowSort: false),
            Rules(autoSort: true),
            sortEnabled: true);

        Assert.NotNull(reason);
    }

    [Fact]
    public void Skips_when_no_sort_flag_or_rules_disabled()
    {
        var route = Route(@"C:\Downloads\a.pdf", @"C:\PDFs", allowSort: true);

        Assert.Contains(
            "--no-sort",
            SortEligibility.GetSkipReason(@"C:\Downloads\a.pdf", route, Rules(true), sortEnabled: false),
            StringComparison.OrdinalIgnoreCase);

        Assert.Contains(
            "autoSort=false",
            SortEligibility.GetSkipReason(@"C:\Downloads\a.pdf", route, Rules(false), sortEnabled: true),
            StringComparison.OrdinalIgnoreCase);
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
        new()
        {
            AutoSort = autoSort,
            Extensions = Array.Empty<ExtensionRule>()
        };

    private static string CreateTempDir() =>
        Path.Combine(Path.GetTempPath(), "safeopen-elig-" + Guid.NewGuid().ToString("N"));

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
