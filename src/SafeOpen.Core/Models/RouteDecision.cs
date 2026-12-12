namespace SafeOpen.Core.Models;

/// <summary>
/// How a clean (or force-opened) file should be launched, plus optional sort target.
/// </summary>
public sealed class RouteDecision
{
    public required string FilePath { get; init; }
    public required RouteKind Kind { get; init; }
    public string? ApplicationPath { get; init; }

    /// <summary>
    /// Destination folder for Downloads sorting (milestone 4). Null means do not auto-sort.
    /// </summary>
    public string? TargetFolder { get; init; }

    public bool AllowAutoOpen { get; init; }
    public bool AllowAutoSort { get; init; }
    public string? Reason { get; init; }
}

public enum RouteKind
{
    /// <summary>Open with the Windows shell default handler.</summary>
    ShellDefault,

    /// <summary>Open with a configured application path (e.g. Bambu Studio).</summary>
    ConfiguredApplication,

    /// <summary>Do not auto-open (executables, scripts, high-risk mismatches).</summary>
    DoNotOpen
}
