namespace SafeOpen.Core.Models;

/// <summary>
/// Planned move of a file into its rule-configured sort folder.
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
    public required string Sha256 { get; init; }
    public DateTimeOffset MovedAtUtc { get; init; }
    public bool Undone { get; init; }
}

/// <summary>
/// Outcome of attempting to undo the most recent move.
/// </summary>
public sealed class UndoResult
{
    public bool Success { get; init; }
    public MoveRecord? Record { get; init; }
    public string? Error { get; init; }

    public static UndoResult Ok(MoveRecord record) =>
        new() { Success = true, Record = record };

    public static UndoResult Fail(string error, MoveRecord? record = null) =>
        new() { Success = false, Error = error, Record = record };
}
