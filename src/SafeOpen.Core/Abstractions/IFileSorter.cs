using SafeOpen.Core.Models;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Plans and performs Downloads-folder sorting without overwriting existing files.
/// </summary>
public interface IFileSorter
{
    Task<SortPlan> PlanMoveAsync(string filePath, SafeOpenRules rules, CancellationToken cancellationToken = default);

    Task<MoveRecord?> ExecuteMoveAsync(SortPlan plan, CancellationToken cancellationToken = default);
}

/// <summary>
/// Persists move history so the last move can be undone.
/// </summary>
public interface IMoveLog
{
    Task AppendAsync(MoveRecord record, CancellationToken cancellationToken = default);

    Task<MoveRecord?> GetLastAsync(CancellationToken cancellationToken = default);

    Task<MoveRecord?> UndoLastAsync(CancellationToken cancellationToken = default);
}
