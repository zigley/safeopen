using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Paths;
using Windows.ApplicationModel;

namespace SafeOpen.App.Packaging;

/// <summary>
/// Wraps <see cref="StartupTask"/> for the MSIX <c>windows.startupTask</c> extension.
/// </summary>
internal sealed class WinRtStartupTaskController : IStartupTaskController
{
    private readonly string _taskId;

    public WinRtStartupTaskController(string? taskId = null)
    {
        _taskId = string.IsNullOrWhiteSpace(taskId) ? SafeOpenPaths.StartupTaskId : taskId;
    }

    public async Task RequestEnableAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var task = await StartupTask.GetAsync(_taskId);
        cancellationToken.ThrowIfCancellationRequested();

        switch (task.State)
        {
            case StartupTaskState.Enabled:
            case StartupTaskState.EnabledByPolicy:
                return;
            case StartupTaskState.Disabled:
            case StartupTaskState.DisabledByUser:
                await task.RequestEnableAsync();
                return;
            case StartupTaskState.DisabledByPolicy:
                throw new InvalidOperationException(
                    "SafeOpen startup is disabled by policy and cannot be enabled.");
            default:
            {
                StartupTaskState unused = task.State;
                throw new InvalidOperationException($"Unexpected startup task state: {unused}.");
            }
        }
    }

    public async Task DisableAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var task = await StartupTask.GetAsync(_taskId);
        cancellationToken.ThrowIfCancellationRequested();

        if (task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy)
        {
            task.Disable();
        }
    }

    public async Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var task = await StartupTask.GetAsync(_taskId);
        return task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
    }
}
