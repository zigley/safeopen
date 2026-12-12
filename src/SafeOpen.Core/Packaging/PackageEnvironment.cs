using System.Runtime.InteropServices;
using System.Text;
using SafeOpen.Core.Abstractions;

namespace SafeOpen.Core.Packaging;

/// <summary>
/// Detects MSIX package identity via <c>GetCurrentPackageFullName</c>.
/// Returns false on non-Windows and for unpackaged processes.
/// </summary>
public sealed class PackageEnvironment : IRuntimeEnvironment
{
    private const int AppModelErrorNoPackage = 15700;
    private const int ErrorInsufficientBuffer = 122;

    public static PackageEnvironment Instance { get; } = new();

    public bool IsPackaged { get; } = DetectPackaged();

    private static bool DetectPackaged()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            uint length = 0;
            var hr = GetCurrentPackageFullName(ref length, null);
            if (hr == AppModelErrorNoPackage)
            {
                return false;
            }

            if (hr == ErrorInsufficientBuffer && length > 0)
            {
                var buffer = new StringBuilder(checked((int)length));
                hr = GetCurrentPackageFullName(ref length, buffer);
                return hr == 0 && buffer.Length > 0;
            }

            return hr == 0;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetCurrentPackageFullName(ref uint packageFullNameLength, StringBuilder? packageFullName);
}
