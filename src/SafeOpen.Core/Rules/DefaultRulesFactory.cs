using SafeOpen.Core.Paths;
using SafeOpen.Core.Models;

namespace SafeOpen.Core.Rules;

/// <summary>
/// Builds the first-run rules.json defaults (opener + sort folders).
/// </summary>
public static class DefaultRulesFactory
{
    public const string ShellDefaultOpener = "default";

    public static SafeOpenRules Create(string? bambuStudioPath = null)
    {
        var bambu = string.IsNullOrWhiteSpace(bambuStudioPath)
            ? SafeOpenPaths.DefaultBambuStudioPath
            : bambuStudioPath;

        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var downloads = GetDownloadsFolder();

        var threeDPrints = Path.Combine(documents, "3D Prints");
        var pdfs = Path.Combine(documents, "PDFs");
        var office = Path.Combine(documents, "Office");
        var images = Path.Combine(pictures, "SafeOpen");
        var archives = Path.Combine(downloads, "Archives");

        var extensions = new List<ExtensionRule>
        {
            Rule("stl", bambu, threeDPrints),
            Rule("3mf", bambu, threeDPrints),
            Rule("pdf", ShellDefaultOpener, pdfs),
            Rule("jpg", ShellDefaultOpener, images),
            Rule("jpeg", ShellDefaultOpener, images),
            Rule("png", ShellDefaultOpener, images),
            Rule("gif", ShellDefaultOpener, images),
            Rule("webp", ShellDefaultOpener, images),
            Rule("bmp", ShellDefaultOpener, images),
            Rule("doc", ShellDefaultOpener, office),
            Rule("docx", ShellDefaultOpener, office),
            Rule("xls", ShellDefaultOpener, office),
            Rule("xlsx", ShellDefaultOpener, office),
            Rule("ppt", ShellDefaultOpener, office),
            Rule("pptx", ShellDefaultOpener, office),
            Rule("zip", ShellDefaultOpener, archives),
            Rule("7z", ShellDefaultOpener, archives),
            Rule("rar", ShellDefaultOpener, archives),
            Rule("tar", ShellDefaultOpener, archives),
            Rule("gz", ShellDefaultOpener, archives),
        };

        return new SafeOpenRules
        {
            BambuStudioPath = bambu,
            AutoSort = true, // explicit in freshly written defaults
            Extensions = extensions
        };
    }

    private static ExtensionRule Rule(string extension, string? applicationPath, string? targetFolder) =>
        new()
        {
            Extension = extension,
            ApplicationPath = applicationPath,
            TargetFolder = targetFolder
        };

    private static string GetDownloadsFolder()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(profile))
        {
            return "Downloads";
        }

        return Path.Combine(profile, "Downloads");
    }
}
