using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Paths;
using Windows.ApplicationModel;

namespace SafeOpen.App.Packaging;

/// <summary>
/// Wraps <see cref="StartupTask"/> for the MSIX <c>windows.startupTask</c> extension.
/// WinRT work runs on the thread pool so sync-over-async from the [STAThread] CLI
/// entry point cannot deadlock waiting for STA-marshalled completions.
/// </summary>
internal sealed class WinRtStartupTaskController : IStartupTaskController
{
    private readonly string _taskId;

    public WinRtStartupTaskController(string? taskId = null)
    {
        _taskId = string.IsNullOrWhiteSpace(taskId) ? SafeOpenPaths.StartupTaskId : taskId;
    }

    public Task RequestEnableAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() => EnableCore(cancellationToken), cancellationToken);
    }

    public Task DisableAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() => DisableCore(cancellationToken), cancellationToken);
    }

    public Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() => IsEnabledCore(cancellationToken), cancellationToken);
    }

    private void EnableCore(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var task = GetStartupTask();

        switch (task.State)
        {
            case StartupTaskState.Enabled:
            case StartupTaskState.EnabledByPolicy:
                return;

            case StartupTaskState.Disabled:
            {
                var result = RequestEnable(task);
                if (result is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy)
                {
                    return;
                }

                throw new InvalidOperationException(
                    $"Could not enable startup task '{_taskId}' (state after request: {result}).");
            }

            case StartupTaskState.DisabledByUser:
                throw new InvalidOperationException(
                    "SafeOpen startup was turned off in Windows Settings or Task Manager. "
                    + "Re-enable it under Settings > Apps > Startup (the app cannot override that).");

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

    private void DisableCore(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var task = GetStartupTask();

        switch (task.State)
        {
            case StartupTaskState.Enabled:
                task.Disable();
                return;

            case StartupTaskState.EnabledByPolicy:
                throw new InvalidOperationException(
                    "SafeOpen startup is enabled by policy and cannot be disabled by the app.");

            case StartupTaskState.Disabled:
            case StartupTaskState.DisabledByUser:
            case StartupTaskState.DisabledByPolicy:
                return;

            default:
            {
                StartupTaskState unused = task.State;
                throw new InvalidOperationException($"Unexpected startup task state: {unused}.");
            }
        }
    }

    private bool IsEnabledCore(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = GetStartupTask().State;
        return state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
    }

    private StartupTask GetStartupTask() =>
        StartupTask.GetAsync(_taskId).AsTask().GetAwaiter().GetResult();

    private static StartupTaskState RequestEnable(StartupTask task) =>
        task.RequestEnableAsync().AsTask().GetAwaiter().GetResult();
}
