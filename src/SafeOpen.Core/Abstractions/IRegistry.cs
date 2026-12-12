namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Minimal HKCU registry surface used by the context-menu installer.
/// Real Microsoft.Win32.Registry access lives in SafeOpen.App.
/// </summary>
public interface IRegistry
{
    /// <summary>
    /// Creates (or opens) a key under the current-user hive and sets a string value.
    /// Pass <paramref name="valueName"/> as null for the key's default value.
    /// </summary>
    void SetStringValue(string relativeKeyPath, string? valueName, string value);

    /// <summary>
    /// Deletes a key and all subkeys under the current-user hive when it exists.
    /// No-op when the key is missing.
    /// </summary>
    void DeleteKeyTree(string relativeKeyPath);

    /// <summary>True when the key exists under the current-user hive.</summary>
    bool KeyExists(string relativeKeyPath);

    /// <summary>
    /// Reads a string value under the current-user hive, or null when missing.
    /// Pass <paramref name="valueName"/> as null for the key's default value.
    /// </summary>
    string? GetStringValue(string relativeKeyPath, string? valueName);

    /// <summary>
    /// Deletes a named value under the current-user hive when it exists. No-op when missing.
    /// Does not delete the key itself (needed for shared keys such as Run).
    /// </summary>
    void DeleteValue(string relativeKeyPath, string valueName);
}
