using SafeOpen.App.Licensing;
using SafeOpen.App.Scanning;
using SafeOpen.App.Ui;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Conversion;
using SafeOpen.Core.Detection;
using SafeOpen.Core.Hashing;
using SafeOpen.Core.Licensing;
using SafeOpen.Core.Models;
using SafeOpen.Core.Scanning;
using SafeOpen.Core.Security;
using SafeOpen.Core.VirusTotal;

namespace SafeOpen.App.Conversion;

/// <summary>
/// License → hash → scan → refuse if flagged → TOCTOU snapshot convert.
/// </summary>
internal sealed class ConversionPipeline
{
    private readonly ILicenseService _license;
    private readonly IFileHasher _hasher;
    private readonly IApiKeyStore _keyStore;
    private readonly IDefenderScanner _defender;
    private readonly Func<IVirusTotalClient> _virusTotalFactory;
    private readonly ConversionService _conversion;

    public ConversionPipeline(
        ILicenseService? license = null,
        IFileHasher? hasher = null,
        IApiKeyStore? keyStore = null,
        IDefenderScanner? defender = null,
        Func<IVirusTotalClient>? virusTotalFactory = null,
        ConversionService? conversion = null)
    {
        _license = license ?? LicenseServices.Current;
        _hasher = hasher ?? new Sha256FileHasher();
        _keyStore = keyStore ?? new DpapiApiKeyStore();
        _defender = defender ?? new DefenderScanner();
        _virusTotalFactory = virusTotalFactory
                             ?? (() => VirusTotalClient.Create(_keyStore.GetVirusTotalApiKeyAsync));
        _conversion = conversion ?? new ConversionService(hasher: _hasher);
    }

    public ConversionRegistry Registry => _conversion.Registry;

    public async Task<ConversionPipelineResult> ConvertAsync(
        IReadOnlyList<string> sourcePaths,
        string targetExtension,
        string? outputDirectory = null,
        bool keepMetadata = false,
        int imageQuality = ConversionDefaults.DefaultImageQuality,
        IWin32Window? owner = null,
        bool promptForSubscription = true,
        IProgress<ConversionProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!ConversionPathValidator.TryValidateSources(sourcePaths, out var sources, out var pathError))
        {
            return ConversionPipelineResult.Fail(pathError ?? "Invalid source path.");
        }

        var evaluation = await _license.EvaluateAsync(cancellationToken).ConfigureAwait(false);
        if (!evaluation.AllowsFeatures)
        {
            if (promptForSubscription)
            {
                var granted = await SubscriptionRequiredForm.EnsureAccessAsync(owner, _license, cancellationToken)
                    .ConfigureAwait(false);
                if (!granted)
                {
                    return ConversionPipelineResult.Fail(
                        evaluation.Summary,
                        exitCode: SafeOpen.App.Pipeline.SafeOpenFileProcessor.LicenseDeniedExitCode);
                }
            }
            else
            {
                return ConversionPipelineResult.Fail(
                    evaluation.Summary,
                    exitCode: SafeOpen.App.Pipeline.SafeOpenFileProcessor.LicenseDeniedExitCode);
            }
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
        var inner = _virusTotalFactory();
        try
        {
            var scanner = new FileScanner(_hasher, _defender, inner);
            return await scanner.ScanAsync(filePath, isHighRiskMismatch, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            if (inner is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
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
