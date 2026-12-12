using System.Text.Json.Serialization;

namespace SafeOpen.Core.Models;

/// <summary>
/// Maps an extension to an optional app path and sort destination (rules.json).
/// </summary>
public sealed class ExtensionRule
{
    /// <summary>Extension without leading dot, lowercase (e.g. "pdf").</summary>
    [JsonPropertyName("extension")]
    public required string Extension { get; init; }

    /// <summary>
    /// Absolute path to an application, the sentinel "default" for the shell association,
    /// or null to use the shell default.
    /// </summary>
    [JsonPropertyName("applicationPath")]
    public string? ApplicationPath { get; init; }

    /// <summary>
    /// Destination folder for Downloads sorting, or null to leave in place.
    /// </summary>
    [JsonPropertyName("targetFolder")]
    public string? TargetFolder { get; init; }
}

/// <summary>
/// Root document for %AppData%\SafeOpen\rules.json.
/// </summary>
public sealed class SafeOpenRules
{
    [JsonPropertyName("bambuStudioPath")]
    public string? BambuStudioPath { get; init; }

    /// <summary>
    /// When true (default), move opened files into their rule target folders.
    /// Override per invocation with CLI <c>--no-sort</c>.
    /// Null in JSON means "use default true" (older rules.json files omit the key).
    /// </summary>
    [JsonPropertyName("autoSort")]
    public bool? AutoSort { get; init; }

    /// <summary>Effective auto-sort flag (defaults to true when unset).</summary>
    [JsonIgnore]
    public bool AutoSortEnabled => AutoSort ?? true;

    [JsonPropertyName("extensions")]
    public IReadOnlyList<ExtensionRule> Extensions { get; init; } = Array.Empty<ExtensionRule>();
}

/// <summary>
/// Outcome of loading rules.json (defaults used when the file is missing or invalid).
/// </summary>
public sealed class RulesLoadResult
{
    public required SafeOpenRules Rules { get; init; }
    public bool UsedDefaults { get; init; }
    public bool WroteDefaults { get; init; }
    public string? Error { get; init; }
}
