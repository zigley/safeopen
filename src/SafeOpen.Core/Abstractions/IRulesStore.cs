using SafeOpen.Core.Models;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Loads and saves %AppData%\SafeOpen\rules.json, writing sane defaults on first run.
/// </summary>
public interface IRulesStore
{
    Task<RulesLoadResult> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(SafeOpenRules rules, CancellationToken cancellationToken = default);
}
