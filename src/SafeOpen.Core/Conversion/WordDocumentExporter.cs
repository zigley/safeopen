using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// Late-bound Word COM when available; otherwise LibreOffice <c>soffice</c> headless.
/// Never bundles LibreOffice. Always Quits/releases Word; kills on timeout.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WordDocumentExporter : IWordDocumentExporter
{
    // msoAutomationSecurityForceDisable = 3
    private const int AutomationSecurityForceDisable = 3;
    // wdFormatPDF = 17
    private const int WdFormatPdf = 17;
    private const int WdDoNotSaveChanges = 0;

    private readonly object _gate = new();
    private Process? _libreProcess;
    private int? _wordProcessId;

    public bool IsAvailable => FindWordProgId() is not null || FindSofficePath() is not null;

    public string UnavailableMessage =>
        "Word to PDF needs Microsoft Word or the free LibreOffice (soffice.exe). Neither was found.";

    public async Task ExportToPdfAsync(
        string sourcePath,
        string destinationPdfPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPdfPath);

        if (FindWordProgId() is not null)
        {
            await Task.Run(() => ExportWithWord(sourcePath, destinationPdfPath, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        var soffice = FindSofficePath();
        if (soffice is null)
        {
            throw new InvalidOperationException(UnavailableMessage);
        }

        await ExportWithLibreOfficeAsync(soffice, sourcePath, destinationPdfPath, cancellationToken)
            .ConfigureAwait(false);
    }

    public void KillRunningExport()
    {
        lock (_gate)
        {
            try
            {
                if (_libreProcess is { HasExited: false })
                {
                    _libreProcess.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // best-effort
            }

            try
            {
                if (_wordProcessId is int pid)
                {
                    using var proc = Process.GetProcessById(pid);
                    if (!proc.HasExited)
                    {
                        proc.Kill(entireProcessTree: true);
                    }
                }
            }
            catch
            {
                // best-effort
            }
        }
    }

    private void ExportWithWord(string sourcePath, string destinationPdfPath, CancellationToken cancellationToken)
    {
        var wordType = FindWordProgId()
                       ?? throw new InvalidOperationException(UnavailableMessage);

        object? word = null;
        object? docs = null;
        object? doc = null;
        try
        {
            word = Activator.CreateInstance(wordType)
                   ?? throw new InvalidOperationException("Could not create Word.Application.");
            TryTrackWordPid(word);

            // Visible = false
            wordType.InvokeMember(
                "Visible",
                System.Reflection.BindingFlags.SetProperty,
                null,
                word,
                [false]);

            // Disable macros for automation.
            wordType.InvokeMember(
                "AutomationSecurity",
                System.Reflection.BindingFlags.SetProperty,
                null,
                word,
                [AutomationSecurityForceDisable]);

            docs = wordType.InvokeMember(
                "Documents",
                System.Reflection.BindingFlags.GetProperty,
                null,
                word,
                null);

            // Documents.Open(FileName, ConfirmConversions, ReadOnly, ...)
            doc = docs!.GetType().InvokeMember(
                "Open",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                docs,
                [
                    sourcePath,
                    false, // ConfirmConversions
                    true   // ReadOnly
                ]);

            cancellationToken.ThrowIfCancellationRequested();

            // Document.SaveAs2(FileName, FileFormat)
            doc!.GetType().InvokeMember(
                "SaveAs2",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                doc,
                [destinationPdfPath, WdFormatPdf]);
        }
        finally
        {
            TryClose(doc);
            TryQuit(word, wordType);
            ReleaseCom(doc);
            ReleaseCom(docs);
            ReleaseCom(word);
            lock (_gate)
            {
                _wordProcessId = null;
            }
        }

        if (!File.Exists(destinationPdfPath))
        {
            throw new InvalidOperationException("Word finished but the PDF was not created.");
        }
    }

    private async Task ExportWithLibreOfficeAsync(
        string soffice,
        string sourcePath,
        string destinationPdfPath,
        CancellationToken cancellationToken)
    {
        var outDir = Path.GetDirectoryName(destinationPdfPath)
                     ?? throw new InvalidOperationException("Missing PDF directory.");
        Directory.CreateDirectory(outDir);

        // LibreOffice writes <stem>.pdf into --outdir; we rename/move into the allocated path.
        var expected = Path.Combine(
            outDir,
            Path.GetFileNameWithoutExtension(sourcePath) + ".pdf");

        var psi = new ProcessStartInfo
        {
            FileName = soffice,
            ArgumentList =
            {
                "--headless",
                "--nologo",
                "--nofirststartwizard",
                "--convert-to",
                "pdf",
                "--outdir",
                outDir,
                sourcePath
            },
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = new Process { StartInfo = psi };
        if (!process.Start())
        {
            throw new InvalidOperationException("Failed to start LibreOffice soffice.");
        }

        lock (_gate)
        {
            _libreProcess = process;
        }

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            if (process.ExitCode != 0)
            {
                var err = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
                throw new InvalidOperationException(
                    $"LibreOffice failed (exit {process.ExitCode}): {err}");
            }

            if (!File.Exists(expected))
            {
                throw new InvalidOperationException("LibreOffice finished but the PDF was not created.");
            }

            if (!string.Equals(expected, destinationPdfPath, StringComparison.OrdinalIgnoreCase))
            {
                File.Move(expected, destinationPdfPath, overwrite: false);
            }
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_libreProcess, process))
                {
                    _libreProcess = null;
                }
            }
        }
    }

    private void TryTrackWordPid(object word)
    {
        try
        {
            // Application.Hwnd → GetWindowThreadProcessId
            var hwndObj = word.GetType().InvokeMember(
                "Hwnd",
                System.Reflection.BindingFlags.GetProperty,
                null,
                word,
                null);
            if (hwndObj is int hwnd && hwnd != 0)
            {
                _ = GetWindowThreadProcessId((IntPtr)hwnd, out var pid);
                lock (_gate)
                {
                    _wordProcessId = (int)pid;
                }
            }
        }
        catch
        {
            // optional
        }
    }

    private static Type? FindWordProgId()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            return Type.GetTypeFromProgID("Word.Application");
        }
        catch
        {
            return null;
        }
    }

    internal static string? FindSofficePath()
    {
        var candidates = new List<string>();
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrWhiteSpace(programFiles))
        {
            candidates.Add(Path.Combine(programFiles, "LibreOffice", "program", "soffice.exe"));
        }

        if (!string.IsNullOrWhiteSpace(programFilesX86))
        {
            candidates.Add(Path.Combine(programFilesX86, "LibreOffice", "program", "soffice.exe"));
        }

        foreach (var path in candidates)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        // PATH lookup
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim('"'), "soffice.exe");
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                candidate = Path.Combine(dir.Trim('"'), "soffice");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch
            {
                // ignore bad PATH entries
            }
        }

        return null;
    }

    private static void TryClose(object? doc)
    {
        if (doc is null)
        {
            return;
        }

        try
        {
            doc.GetType().InvokeMember(
                "Close",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                doc,
                [WdDoNotSaveChanges]);
        }
        catch
        {
            // ignore
        }
    }

    private static void TryQuit(object? word, Type wordType)
    {
        if (word is null)
        {
            return;
        }

        try
        {
            wordType.InvokeMember(
                "Quit",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                word,
                [WdDoNotSaveChanges]);
        }
        catch
        {
            // ignore
        }
    }

    private static void ReleaseCom(object? com)
    {
        if (com is null || !OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            if (Marshal.IsComObject(com))
            {
                Marshal.FinalReleaseComObject(com);
            }
        }
        catch
        {
            // ignore
        }
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
}
