using SafeOpen.Core.Abstractions;

namespace SafeOpen.Core.Packaging;

/// <summary>
/// Test double / override for <see cref="IRuntimeEnvironment"/>.
/// </summary>
public sealed class FixedRuntimeEnvironment : IRuntimeEnvironment
{
    public FixedRuntimeEnvironment(bool isPackaged)
    {
        IsPackaged = isPackaged;
    }

    public bool IsPackaged { get; }
}
