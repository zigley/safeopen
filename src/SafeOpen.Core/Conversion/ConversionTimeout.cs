namespace SafeOpen.Core.Conversion;

/// <summary>
/// Runs a conversion work item under a linked timeout; on timeout invokes an optional kill callback
/// (e.g. Word / soffice process).
/// </summary>
public static class ConversionTimeout
{
    public static async Task<T> RunAsync<T>(
        TimeSpan timeout,
        Func<CancellationToken, Task<T>> work,
        Action? onTimeoutKill = null,
        CancellationToken cancellationToken = default)
    {
        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "Timeout must be positive.");
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            return await work(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                onTimeoutKill?.Invoke();
            }
            catch
            {
                // Kill is best-effort.
            }

            throw new TimeoutException($"Conversion timed out after {timeout.TotalSeconds:0} seconds.");
        }
    }
}
