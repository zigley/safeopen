namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Reports whether the process is running with MSIX package identity.
/// </summary>
public interface IRuntimeEnvironment
{
    bool IsPackaged { get; }
}
