namespace SafeOpen.Core.Models;

/// <summary>
/// Planned move of a Downloads file into a destination folder (milestone 4).
/// </summary>
public sealed class SortPlan
{
    public required string SourcePath { get; init; }
    public required string DestinationPath { get; init; }
    public bool ShouldMove { get; init; }
    public string? ReasonSkipped { get; init; }
}

/// <summary>
/// A recorded move that can be undone from the move log.
/// </summary>
public sealed class MoveRecord
{
    public required string SourcePath { get; init; }
    public required string DestinationPath { get; init; }
    public DateTimeOffset MovedAtUtc { get; init; }
}
