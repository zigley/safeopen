using SafeOpen.Core.Detection;
using SafeOpen.Core.Models;
using SafeOpen.Core.Paths;
using SafeOpen.Core.Routing;
using SafeOpen.Core.Rules;

namespace SafeOpen.Core.Tests;

public sealed class FileRouterTests
{
    [Fact]
    public void Pdf_uses_shell_default_and_pdfs_folder()
    {
        var rules = DefaultRulesFactory.Create();
        var signature = Signature("doc.pdf", "pdf", DetectedFileTypes.Pdf, DetectedFileTypes.Pdf);
        var decision = FileRouter.Decide(@"C:\Downloads\doc.pdf", signature, rules, _ => false);

        Assert.Equal(RouteKind.ShellDefault, decision.Kind);
        Assert.True(decision.AllowAutoOpen);
        Assert.True(decision.AllowAutoSort);
        Assert.NotNull(decision.TargetFolder);
        Assert.EndsWith(Path.Combine("PDFs"), decision.TargetFolder, StringComparison.Ordinal);
    }

    [Fact]
    public void Stl_opens_in_bambu_when_present()
    {
        var rules = DefaultRulesFactory.Create();
        var signature = Signature("part.stl", "stl", DetectedFileTypes.Stl, DetectedFileTypes.Stl);
        var decision = FileRouter.Decide(
            @"C:\Downloads\part.stl",
            signature,
            rules,
            path => string.Equals(path, SafeOpenPaths.DefaultBambuStudioPath, StringComparison.OrdinalIgnoreCase));

        Assert.Equal(RouteKind.ConfiguredApplication, decision.Kind);
        Assert.Equal(SafeOpenPaths.DefaultBambuStudioPath, decision.ApplicationPath);
        Assert.True(decision.AllowAutoOpen);
        Assert.NotNull(decision.TargetFolder);
        Assert.EndsWith(Path.Combine("3D Prints"), decision.TargetFolder, StringComparison.Ordinal);
    }

    [Fact]
    public void Bambu_missing_falls_back_to_shell_default()
    {
        var rules = DefaultRulesFactory.Create();
        var signature = Signature("part.3mf", "3mf", DetectedFileTypes.ThreeMf, DetectedFileTypes.ThreeMf);
        var decision = FileRouter.Decide(
            @"C:\Downloads\part.3mf",
            signature,
            rules,
            _ => false);

        Assert.Equal(RouteKind.ShellDefault, decision.Kind);
        Assert.Null(decision.ApplicationPath);
        Assert.True(decision.AllowAutoOpen);
        Assert.Contains("not found", decision.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(decision.TargetFolder);
    }

    [Fact]
    public void Bambu_token_resolves_from_rules_path()
    {
        var rules = new SafeOpenRules
        {
            BambuStudioPath = @"D:\Apps\bambu-studio.exe",
            Extensions =
            [
                new ExtensionRule
                {
                    Extension = "stl",
                    ApplicationPath = "bambu",
                    TargetFolder = @"D:\Prints"
                }
            ]
        };

        var signature = Signature("a.stl", "stl", DetectedFileTypes.Stl, DetectedFileTypes.Stl);
        var decision = FileRouter.Decide(
            "a.stl",
            signature,
            rules,
            path => path == @"D:\Apps\bambu-studio.exe");

        Assert.Equal(RouteKind.ConfiguredApplication, decision.Kind);
        Assert.Equal(@"D:\Apps\bambu-studio.exe", decision.ApplicationPath);
        Assert.Equal(@"D:\Prints", decision.TargetFolder);
    }

    [Fact]
    public void High_risk_mismatch_is_blocked()
    {
        var rules = DefaultRulesFactory.Create();
        var signature = new FileSignatureResult
        {
            FilePath = "evil.pdf",
            Extension = "pdf",
            ClaimedType = DetectedFileTypes.Pdf,
            DetectedType = DetectedFileTypes.Exe,
            IsMismatch = true,
            IsHighRiskMismatch = true,
            WarningMessage = "High-risk mismatch"
        };

        var decision = FileRouter.Decide("evil.pdf", signature, rules, _ => true);

        Assert.Equal(RouteKind.DoNotOpen, decision.Kind);
        Assert.False(decision.AllowAutoOpen);
        Assert.False(decision.AllowAutoSort);
        Assert.Null(decision.TargetFolder);
    }

    [Theory]
    [InlineData("run.bat", DetectedFileTypes.Bat)]
    [InlineData("run.ps1", DetectedFileTypes.Ps1)]
    [InlineData("run.vbe", DetectedFileTypes.Vbe)]
    [InlineData("run.exe", DetectedFileTypes.Exe)]
    [InlineData("run.com", DetectedFileTypes.Com)]
    [InlineData("setup.msi", DetectedFileTypes.Ole)]
    public void Executables_and_scripts_never_auto_open_or_sort(string fileName, string detected)
    {
        var rules = DefaultRulesFactory.Create();
        var extension = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        var signature = Signature(fileName, extension, detected, detected);
        var decision = FileRouter.Decide(fileName, signature, rules, _ => true);

        Assert.Equal(RouteKind.DoNotOpen, decision.Kind);
        Assert.False(decision.AllowAutoOpen);
        Assert.False(decision.AllowAutoSort);
    }

    [Theory]
    [InlineData("report.doc")]
    [InlineData("sheet.xls")]
    [InlineData("deck.ppt")]
    public void Legacy_ole_office_documents_can_auto_open(string fileName)
    {
        var rules = DefaultRulesFactory.Create();
        var extension = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        var signature = Signature(fileName, extension, DetectedFileTypes.Ole, DetectedFileTypes.Ole);
        var decision = FileRouter.Decide(fileName, signature, rules, _ => false);

        Assert.Equal(RouteKind.ShellDefault, decision.Kind);
        Assert.True(decision.AllowAutoOpen);
        Assert.True(decision.AllowAutoSort);
        Assert.NotNull(decision.TargetFolder);
        Assert.EndsWith(Path.Combine("Office"), decision.TargetFolder, StringComparison.Ordinal);
    }

    [Fact]
    public void Ole_named_pdf_is_still_blocked()
    {
        var rules = DefaultRulesFactory.Create();
        var signature = new FileSignatureResult
        {
            FilePath = "trick.pdf",
            Extension = "pdf",
            ClaimedType = DetectedFileTypes.Pdf,
            DetectedType = DetectedFileTypes.Ole,
            IsMismatch = true,
            IsHighRiskMismatch = true,
            WarningMessage = "High-risk mismatch"
        };

        var decision = FileRouter.Decide("trick.pdf", signature, rules, _ => true);
        Assert.Equal(RouteKind.DoNotOpen, decision.Kind);
        Assert.False(decision.AllowAutoOpen);
    }

    [Fact]
    public void Image_sorts_to_pictures_safeopen()
    {
        var rules = DefaultRulesFactory.Create();
        var signature = Signature("pic.png", "png", DetectedFileTypes.Png, DetectedFileTypes.Png);
        var decision = FileRouter.Decide("pic.png", signature, rules, _ => false);

        Assert.Equal(RouteKind.ShellDefault, decision.Kind);
        Assert.NotNull(decision.TargetFolder);
        Assert.EndsWith(Path.Combine("SafeOpen"), decision.TargetFolder, StringComparison.Ordinal);
    }

    private static FileSignatureResult Signature(
        string path,
        string extension,
        string claimed,
        string detected) =>
        new()
        {
            FilePath = path,
            Extension = extension,
            ClaimedType = claimed,
            DetectedType = detected,
            IsMismatch = !string.Equals(claimed, detected, StringComparison.OrdinalIgnoreCase),
            IsHighRiskMismatch = false,
            WarningMessage = null
        };
}
