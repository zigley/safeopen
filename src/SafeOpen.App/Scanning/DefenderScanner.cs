using System.Diagnostics;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Models;
using SafeOpen.Core.Scanning;

namespace SafeOpen.App.Scanning;

/// <summary>
/// Runs Windows Defender MpCmdRun.exe against a single file (-ScanType 3, -DisableRemediation).
/// </summary>
public sealed class DefenderScanner : IDefenderScanner
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(120);

    private readonly TimeSpan _timeout;
    private readonly Func<string?> _resolveMpCmdRun;

    public DefenderScanner(TimeSpan? timeout = null, Func<string?>? resolveMpCmdRun = null)
    {
        _timeout = timeout ?? DefaultTimeout;
        _resolveMpCmdRun = resolveMpCmdRun ?? ResolveMpCmdRunPath;
    }

    public async Task<DefenderScanStatus> ScanFileAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            return DefenderScanStatus.Failed;
        }

        var mpCmdRun = _resolveMpCmdRun();
        if (string.IsNullOrWhiteSpace(mpCmdRun) || !File.Exists(mpCmdRun))
        {
            return DefenderScanStatus.Unavailable;
        }

        var fullPath = Path.GetFullPath(filePath);
        var startInfo = new ProcessStartInfo
        {
            FileName = mpCmdRun,
            ArgumentList =
            {
                "-Scan",
                "-ScanType",
                "3",
                "-File",
                fullPath,
                "-DisableRemediation"
            },
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        try
        {
            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                return DefenderScanStatus.Failed;
            }

            // Drain stdout/stderr so the process cannot block on full pipes.
            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(_timeout);

            try
            {
                await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                TryKill(process);
                return DefenderScanStatus.Failed;
            }

            await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
            return DefenderExitCodeMapper.FromExitCode(process.ExitCode);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return DefenderScanStatus.Failed;
        }
    }

    /// <summary>
    /// Prefer the newest Platform\* build, then the classic Program Files path.
    /// </summary>
    public static string? ResolveMpCmdRunPath()
    {
        var platform = FindNewestPlatformMpCmdRun();
        if (platform is not null)
        {
            return platform;
        }

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrWhiteSpace(programFiles))
        {
            var classic = Path.Combine(programFiles, "Windows Defender", "MpCmdRun.exe");
            if (File.Exists(classic))
            {
                return classic;
            }
        }

        return null;
    }

    private static string? FindNewestPlatformMpCmdRun()
    {
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        if (string.IsNullOrWhiteSpace(programData))
        {
            return null;
        }

        var platformRoot = Path.Combine(
            programData,
            "Microsoft",
            "Windows Defender",
            "Platform");

        if (!Directory.Exists(platformRoot))
        {
            return null;
        }

        try
        {
            return Directory.EnumerateDirectories(platformRoot)
                .Select(dir => new
                {
                    Directory = dir,
                    Exe = Path.Combine(dir, "MpCmdRun.exe")
                })
                .Where(x => File.Exists(x.Exe))
                .OrderByDescending(x => x.Directory, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.Exe)
                .FirstOrDefault();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Best-effort cleanup after timeout.
        }
    }
}
