using SafeOpen.Core.Models;

namespace SafeOpen.Core.Abstractions;

/// <summary>
/// Reads magic bytes and compares them to the file extension.
/// </summary>
public interface IFileSignatureDetector
{
    Task<FileSignatureResult> DetectAsync(string filePath, CancellationToken cancellationToken = default);
}
