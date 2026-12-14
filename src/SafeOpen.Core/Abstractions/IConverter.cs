using SafeOpen.Core.Conversion;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Converts one or more source files into a target format.
/// Implementations never overwrite or delete the original source files.
/// </summary>
public interface IConverter
{
    /// <summary>Stable converter id (for logging/tests).</summary>
    string Id { get; }

    /// <summary>Normalized input extensions this converter accepts (no leading dot).</summary>
    IReadOnlyCollection<string> InputExtensions { get; }

    /// <summary>Normalized output extensions this converter can write (no leading dot).</summary>
    IReadOnlyCollection<string> OutputExtensions { get; }

    /// <summary>True when the converter accepts multiple source files in one request (e.g. images → PDF).</summary>
    bool SupportsMultipleInputs { get; }

    bool CanConvert(string inputExtension, string outputExtension);

    Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken cancellationToken = default);
}
