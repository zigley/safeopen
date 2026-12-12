namespace SafeOpen.Core.Models;

/// <summary>
/// How a clean (or force-opened) file should be launched (milestone 2).
/// </summary>
public sealed class RouteDecision
{
    public required string FilePath { get; init; }
    public required RouteKind Kind { get; init; }
    public string? ApplicationPath { get; init; }
}

public enum RouteKind
{
    /// <summary>Open with the Windows shell default handler.</summary>
    ShellDefault,

    /// <summary>Open with a configured application path (e.g. Bambu Studio).</summary>
    ConfiguredApplication
}
