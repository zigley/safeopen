namespace SafeOpen.Core.Models;

/// <summary>
/// Maps an extension to an optional app path and sort destination (rules.json).
/// </summary>
public sealed class ExtensionRule
{
    /// <summary>Extension without leading dot, lowercase (e.g. "pdf").</summary>
    public required string Extension { get; init; }

    /// <summary>
    /// Absolute path to an application, or null to use the shell default.
    /// </summary>
    public string? ApplicationPath { get; init; }

    /// <summary>
    /// Destination folder for Downloads sorting, or null to leave in place.
    /// May use known folder tokens resolved by the Windows layer.
    /// </summary>
    public string? TargetFolder { get; init; }
}

/// <summary>
/// Root document for %AppData%\SafeOpen\rules.json.
/// </summary>
public sealed class SafeOpenRules
{
    public string? BambuStudioPath { get; init; }
    public IReadOnlyList<ExtensionRule> Extensions { get; init; } = Array.Empty<ExtensionRule>();
}
