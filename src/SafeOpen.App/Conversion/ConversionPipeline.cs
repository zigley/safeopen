using SafeOpen.App.Scanning;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Conversion;
using SafeOpen.Core.Detection;
using SafeOpen.Core.Hashing;
using SafeOpen.Core.Models;
using SafeOpen.Core.Scanning;

namespace SafeOpen.App.Conversion;

/// <summary>
/// Hash → scan → refuse if flagged → TOCTOU snapshot convert.
/// </summary>
internal sealed class ConversionPipeline
{
    private readonly IFileHasher _hasher;
    private readonly IDefenderScanner _defender;
    private readonly ConversionService _conversion;
    private readonly Action? _onSuccessfulConvert;

    public ConversionPipeline(
        IFileHasher? hasher = null,
        IDefenderScanner? defender = null,
        ConversionService? conversion = null,
        Action? onSuccessfulConvert = null)
    {
        _hasher = hasher ?? new Sha256FileHasher();
        _defender = defender ?? new DefenderScanner();
        _conversion = conversion ?? new ConversionService(hasher: _hasher);
        _onSuccessfulConvert = onSuccessfulConvert;
    }

    public ConversionRegistry Registry => _conversion.Registry;

    public async Task<ConversionPipelineResult> ConvertAsync(
        IReadOnlyList<string> sourcePaths,
        string targetExtension,
        string? outputDirectory = null,
        bool keepMetadata = false,
        int imageQuality = ConversionDefaults.DefaultImageQuality,
        IWin32Window? owner = null,
        IProgress<ConversionProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        _ = owner;

        if (!ConversionPathValidator.TryValidateSources(sourcePaths, out var sources, out var pathError))
        {
            return ConversionPipelineResult.Fail(pathError ?? "Invalid source path.");
        }

        var hashes = new List<string>(sources.Count);
        var detector = new FileSignatureDetector();

        for (var i = 0; i < sources.Count; i++)
        {
            var path = sources[i];
            progress?.Report(new ConversionProgress
            {
                Message = $"Scanning {Path.GetFileName(path)}…",
                Current = i,
                Total = sources.Count + 1
            });

            var hash = await ConversionSnapshot.HashWithShareReadAsync(path, cancellationToken)
                .ConfigureAwait(false);
            hashes.Add(hash);

            var signature = await detector.DetectAsync(path, cancellationToken).ConfigureAwait(false);
            var scan = await ScanAsync(path, signature.IsHighRiskMismatch, cancellationToken)
                .ConfigureAwait(false);

            if (ConversionScanGate.ShouldRefuse(scan))
            {
                return ConversionPipelineResult.Fail(
                    ConversionScanGate.RefusalMessage(scan),
                    exitCode: 5,
                    blockedByScan: true);
            }
        }

        progress?.Report(new ConversionProgress
        {
            Message = "Converting…",
            Current = sources.Count,
            Total = sources.Count + 1
        });

        var result = await _conversion.ConvertVerifiedAsync(
                sources,
                hashes,
                targetExtension,
                outputDirectory,
                keepMetadata,
                imageQuality,
                progress: progress,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (!result.Success)
        {
            return ConversionPipelineResult.Fail(result.ErrorMessage ?? "Conversion failed.");
        }

        _onSuccessfulConvert?.Invoke();
        return new ConversionPipelineResult
        {
            Success = true,
            OutputPaths = result.OutputPaths,
            Notes = result.Notes,
            ExitCode = 0
        };
    }

    private async Task<ScanResult> ScanAsync(
        string filePath,
        bool isHighRiskMismatch,
        CancellationToken cancellationToken)
    {
        var scanner = new FileScanner(_hasher, _defender);
        return await scanner.ScanAsync(filePath, isHighRiskMismatch, cancellationToken)
            .ConfigureAwait(false);
    }
}

internal sealed class ConversionPipelineResult
{
    public required bool Success { get; init; }
    public IReadOnlyList<string> OutputPaths { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
    public string? ErrorMessage { get; init; }
    public int ExitCode { get; init; }
    public bool BlockedByScan { get; init; }

    public static ConversionPipelineResult Fail(
        string error,
        int exitCode = 1,
        bool blockedByScan = false) =>
        new()
        {
            Success = false,
            ErrorMessage = error,
            ExitCode = exitCode,
            BlockedByScan = blockedByScan
        };
}
