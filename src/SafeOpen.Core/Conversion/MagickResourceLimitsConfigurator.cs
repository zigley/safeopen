using ImageMagick;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// Applies Magick.NET resource caps so malformed images cannot exhaust memory/CPU unbounded.
/// </summary>
public static class MagickResourceLimitsConfigurator
{
    private static readonly object Gate = new();
    private static bool _configured;

    public static void EnsureConfigured(
        int maxDimension = ConversionDefaults.DefaultMaxImageDimension,
        long maxPixels = ConversionDefaults.DefaultMaxImagePixels)
    {
        lock (Gate)
        {
            if (_configured)
            {
                return;
            }

            ResourceLimits.Width = (ulong)Math.Max(1, maxDimension);
            ResourceLimits.Height = (ulong)Math.Max(1, maxDimension);
            ResourceLimits.Area = (ulong)Math.Max(1, maxPixels);
            // Cap Magick disk/memory usage relatively tightly for a desktop helper.
            ResourceLimits.Memory = 512UL * 1024 * 1024;
            ResourceLimits.Disk = 2UL * 1024 * 1024 * 1024;
            _configured = true;
        }
    }
}
