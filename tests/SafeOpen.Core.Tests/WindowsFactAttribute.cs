namespace SafeOpen.Core.Tests;

/// <summary>
/// xUnit fact that is skipped on non-Windows hosts (DPAPI / Win32-only coverage).
/// </summary>
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Windows-only.";
        }
    }
}
