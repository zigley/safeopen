using Microsoft.Win32;
using SafeOpen.Core.Abstractions;

namespace SafeOpen.App.Registry;

/// <summary>
/// HKCU registry access via Microsoft.Win32.Registry (Windows only).
/// </summary>
public sealed class WindowsRegistry : IRegistry
{
    public void SetStringValue(string relativeKeyPath, string? valueName, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeKeyPath);
        ArgumentNullException.ThrowIfNull(value);

        using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(relativeKeyPath, writable: true)
                        ?? throw new InvalidOperationException($"Could not open or create HKCU\\{relativeKeyPath}.");
        key.SetValue(valueName, value, RegistryValueKind.String);
    }

    public void DeleteKeyTree(string relativeKeyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeKeyPath);

        try
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(relativeKeyPath, throwOnMissingSubKey: false);
        }
        catch (ArgumentException)
        {
            // Missing key — already gone.
        }
    }

    public bool KeyExists(string relativeKeyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeKeyPath);

        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(relativeKeyPath, writable: false);
        return key is not null;
    }

    public string? GetStringValue(string relativeKeyPath, string? valueName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeKeyPath);

        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(relativeKeyPath, writable: false);
        if (key is null)
        {
            return null;
        }

        return key.GetValue(valueName) as string;
    }

    public void DeleteValue(string relativeKeyPath, string valueName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeKeyPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(valueName);

        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(relativeKeyPath, writable: true);
        if (key is null)
        {
            return;
        }

        try
        {
            key.DeleteValue(valueName, throwOnMissingValue: false);
        }
        catch (ArgumentException)
        {
            // Missing value — already gone.
        }
    }
}
