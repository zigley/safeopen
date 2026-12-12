using SafeOpen.Core.Abstractions;

namespace SafeOpen.Core.Tests.Fakes;

internal sealed class FakeStartupTaskController : IStartupTaskController
{
    public bool Enabled { get; private set; }

    public int EnableCalls { get; private set; }

    public int DisableCalls { get; private set; }

    public Task RequestEnableAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnableCalls++;
        Enabled = true;
        return Task.CompletedTask;
    }

    public Task DisableAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DisableCalls++;
        Enabled = false;
        return Task.CompletedTask;
    }

    public Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Enabled);
    }
}
