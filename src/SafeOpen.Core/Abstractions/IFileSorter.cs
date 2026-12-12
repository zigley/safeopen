using SafeOpen.Core.Models;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Plans and performs sorting into rule target folders without overwriting existing files.
/// </summary>
public interface IFileSorter
{
    /// <summary>
    /// Decides whether <paramref name="filePath"/> should move, and to where.
    /// Does not touch the filesystem beyond existence checks for collision naming.
    /// </summary>
    SortPlan PlanMove(
        string filePath,
        RouteDecision route,
        SafeOpenRules rules,
        bool sortEnabled = true);

    /// <summary>
    /// Moves (or copy+delete with verification) according to <paramref name="plan"/>.
    /// Returns null when nothing was moved.
    /// </summary>
    Task<MoveRecord?> ExecuteMoveAsync(
        SortPlan plan,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Persists move history so the last move can be undone.
/// </summary>
public interface IMoveLog
{
    Task AppendAsync(MoveRecord record, CancellationToken cancellationToken = default);

    /// <summary>Most recent entries, newest first (including undone ones).</summary>
    Task<IReadOnlyList<MoveRecord>> ListRecentAsync(
        int count = 20,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Undoes the most recent move that has not already been undone.
    /// Refuses when the original path is occupied or the hash no longer matches.
    /// </summary>
    Task<UndoResult> UndoLastAsync(CancellationToken cancellationToken = default);
}
