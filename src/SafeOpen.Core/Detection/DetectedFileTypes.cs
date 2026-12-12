namespace SafeOpen.Core.Detection;

/// <summary>
/// Canonical type identifiers returned by signature detection.
/// </summary>
public static class DetectedFileTypes
{
    public const string Pdf = "pdf";
    public const string Jpeg = "jpeg";
    public const string Png = "png";
    public const string Gif = "gif";
    public const string Webp = "webp";
    public const string Zip = "zip";
    public const string ThreeMf = "3mf";
    public const string Docx = "docx";
    public const string Xlsx = "xlsx";
    public const string Pptx = "pptx";
    public const string Stl = "stl";
    public const string Exe = "exe";
    public const string Ole = "ole";
    public const string Elf = "elf";
    public const string Lnk = "lnk";
    public const string Text = "text";
    public const string Unknown = "unknown";

    public const string Bat = "bat";
    public const string Cmd = "cmd";
    public const string Ps1 = "ps1";
    public const string Vbs = "vbs";
    public const string Vbe = "vbe";
    public const string Js = "js";
    public const string Jse = "jse";
    public const string Wsf = "wsf";
    public const string Hta = "hta";
    public const string Scr = "scr";
    public const string Com = "com";

    /// <summary>
    /// Content types that are high-risk when hiding behind a document/image/3D extension.
    /// Includes OLE (could be MSI or macro-era Office), but OLE alone does not block auto-open
    /// for matching legacy Office extensions — see <see cref="BlocksAutoOpenByContent"/>.
    /// </summary>
    private static readonly HashSet<string> DangerousTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        Exe, Ole, Elf, Lnk, Scr, Com,
        Bat, Cmd, Ps1, Vbs, Vbe, Js, Jse, Wsf, Hta
    };

    /// <summary>
    /// Content types that must never auto-open on their own (even when the extension matches).
    /// Legacy OLE Office documents (.doc/.xls/.ppt) are intentionally excluded; .msi is blocked by extension.
    /// </summary>
    private static readonly HashSet<string> AutoOpenBlockedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        Exe, Elf, Lnk, Scr, Com,
        Bat, Cmd, Ps1, Vbs, Vbe, Js, Jse, Wsf, Hta
    };

    private static readonly HashSet<string> DocumentImageOr3dExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "rtf", "odt", "ods", "odp",
        "jpg", "jpeg", "png", "gif", "webp", "bmp", "tif", "tiff", "heic", "svg",
        "stl", "3mf", "obj", "step", "stp", "iges", "igs"
    };

    private static readonly Dictionary<string, string> ExtensionToClaimedType = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pdf"] = Pdf,
        ["jpg"] = Jpeg,
        ["jpeg"] = Jpeg,
        ["png"] = Png,
        ["gif"] = Gif,
        ["webp"] = Webp,
        ["zip"] = Zip,
        ["3mf"] = ThreeMf,
        ["docx"] = Docx,
        ["xlsx"] = Xlsx,
        ["pptx"] = Pptx,
        ["stl"] = Stl,
        ["exe"] = Exe,
        ["dll"] = Exe,
        ["com"] = Com,
        ["msi"] = Ole,
        ["doc"] = Ole,
        ["xls"] = Ole,
        ["ppt"] = Ole,
        ["elf"] = Elf,
        ["lnk"] = Lnk,
        ["scr"] = Scr,
        ["bat"] = Bat,
        ["cmd"] = Cmd,
        ["ps1"] = Ps1,
        ["vbs"] = Vbs,
        ["vbe"] = Vbe,
        ["js"] = Js,
        ["jse"] = Jse,
        ["wsf"] = Wsf,
        ["hta"] = Hta,
        ["txt"] = Text,
        ["text"] = Text,
        ["log"] = Text,
        ["md"] = Text,
        ["csv"] = Text,
        ["json"] = Text,
        ["xml"] = Text,
    };

    private static readonly HashSet<string> ScriptExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "bat", "cmd", "ps1", "vbs", "vbe", "js", "jse", "wsf", "hta", "lnk", "scr"
    };

    private static readonly HashSet<string> ExecutableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "exe", "dll", "msi", "scr", "com"
    };

    public static bool IsDangerous(string? detectedType) =>
        !string.IsNullOrEmpty(detectedType) && DangerousTypes.Contains(detectedType);

    public static bool BlocksAutoOpenByContent(string? detectedType) =>
        !string.IsNullOrEmpty(detectedType) && AutoOpenBlockedContentTypes.Contains(detectedType);

    public static bool IsDocumentImageOr3dExtension(string extension) =>
        DocumentImageOr3dExtensions.Contains(extension);

    public static bool IsScriptExtension(string extension) =>
        ScriptExtensions.Contains(extension);

    public static bool IsExecutableExtension(string extension) =>
        ExecutableExtensions.Contains(extension);

    public static string ClaimedTypeFromExtension(string extension)
    {
        if (string.IsNullOrEmpty(extension))
        {
            return Unknown;
        }

        return ExtensionToClaimedType.TryGetValue(extension, out var claimed)
            ? claimed
            : extension;
    }

    public static string? ScriptTypeFromExtension(string extension) =>
        ExtensionToClaimedType.TryGetValue(extension, out var type) && ScriptExtensions.Contains(extension)
            ? type
            : null;

    /// <summary>
    /// Returns true when detected and claimed types are considered the same family.
    /// </summary>
    public static bool TypesMatch(string? detectedType, string claimedType, string extension)
    {
        if (string.IsNullOrEmpty(detectedType))
        {
            return false;
        }

        if (string.Equals(detectedType, claimedType, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // PE family: exe/dll/scr/com
        if (IsPeFamily(detectedType) && IsPeFamily(claimedType))
        {
            return true;
        }

        // OLE family: msi/doc/xls/ppt (legacy)
        if (string.Equals(detectedType, Ole, StringComparison.OrdinalIgnoreCase)
            && string.Equals(claimedType, Ole, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // ZIP-based containers: a real docx/xlsx/pptx/3mf is also a zip under the hood,
        // but the claimed type must match the specialized detection.
        if (string.Equals(detectedType, Zip, StringComparison.OrdinalIgnoreCase)
            && (string.Equals(extension, "zip", StringComparison.OrdinalIgnoreCase)
                || string.Equals(claimedType, Zip, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }

    private static bool IsPeFamily(string type) =>
        string.Equals(type, Exe, StringComparison.OrdinalIgnoreCase)
        || string.Equals(type, Scr, StringComparison.OrdinalIgnoreCase)
        || string.Equals(type, Com, StringComparison.OrdinalIgnoreCase)
        || string.Equals(type, "dll", StringComparison.OrdinalIgnoreCase);
}
