namespace SafeOpen.Core.Conversion;

/// <summary>
/// Abstraction for Word/LibreOffice document→PDF export (testable without Office installed).
/// </summary>
public interface IWordDocumentExporter
{
    /// <summary>True when Microsoft Word or LibreOffice is available.</summary>
    bool IsAvailable { get; }

    string UnavailableMessage { get; }

    /// <summary>
    /// Exports <paramref name="sourcePath"/> to <paramref name="destinationPdfPath"/>.
    /// Implementations must disable macros and open read-only when using Word.
    /// </summary>
    Task ExportToPdfAsync(
        string sourcePath,
        string destinationPdfPath,
        CancellationToken cancellationToken = default);

    /// <summary>Best-effort kill of any Word/LibreOffice process started by this exporter.</summary>
    void KillRunningExport();
}
