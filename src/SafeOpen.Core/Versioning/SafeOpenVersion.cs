using System.Reflection;

namespace SafeOpen.Core.Versioning;

/// <summary>
/// Assembly version helpers used by <c>SafeOpen.exe --version</c> and tests.
/// </summary>
public static class SafeOpenVersion
{
    /// <summary>
    /// Returns the informational version (for example <c>1.0.0</c>), falling back to
    /// Major.Minor.Build from the assembly that defines this type.
    /// </summary>
    public static string GetDisplayVersion(Assembly? assembly = null)
    {
        var asm = assembly ?? typeof(SafeOpenVersion).Assembly;
        var informational = asm
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        if (!string.IsNullOrWhiteSpace(informational))
        {
            var plus = informational.IndexOf('+', StringComparison.Ordinal);
            return plus >= 0 ? informational[..plus] : informational;
        }

        var version = asm.GetName().Version;
        if (version is null)
        {
            return "0.0.0";
        }

        return $"{version.Major}.{version.Minor}.{version.Build}";
    }

    /// <summary>
    /// True when <paramref name="arg"/> is a standalone version request flag.
    /// </summary>
    public static bool IsVersionFlag(string arg) =>
        string.Equals(arg, "--version", StringComparison.OrdinalIgnoreCase)
        || string.Equals(arg, "-V", StringComparison.Ordinal);
}
