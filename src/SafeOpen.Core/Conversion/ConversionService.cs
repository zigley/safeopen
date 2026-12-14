using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Extensions;
using SafeOpen.Core.Hashing;

namespace SafeOpen.Core.Conversion;

/// <summary>
/// Orchestrates validated conversion from already-scanned, hash-verified snapshot paths.
/// Callers (App) must scan first and refuse flagged files before invoking this service.
/// </summary>
public sealed class ConversionService
{
    private readonly ConversionRegistry _registry;
    private readonly IFileHasher _hasher;

    public ConversionService(ConversionRegistry? registry = null, IFileHasher? hasher = null)
    {
        _registry = registry ?? ConversionRegistry.CreateDefault();
        _hasher = hasher ?? new Sha256FileHasher();
    }

    public ConversionRegistry Registry => _registry;

    /// <summary>
    /// Converts sources after creating a TOCTOU-safe snapshot using <paramref name="expectedSha256"/>.
    /// </summary>
    public async Task<ConversionResult> ConvertVerifiedAsync(
        IReadOnlyList<string> sourcePaths,
        IReadOnlyList<string> expectedSha256,
        string targetExtension,
        string? outputDirectory,
        bool keepMetadata = false,
        int imageQuality = ConversionDefaults.DefaultImageQuality,
        TimeSpan? timeout = null,
        long? maxInputBytes = null,
        IProgress<ConversionProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!ConversionPathValidator.TryValidateSources(sourcePaths, out var fullSources, out var pathError))
        {
            return ConversionResult.Fail(pathError ?? "Invalid source path.");
        }

        var target = ExtensionNormalizer.Normalize(targetExtension);
        if (string.IsNullOrEmpty(target))
        {
            return ConversionResult.Fail("Missing target extension (--to).");
        }

        var fallbackDir = Path.GetDirectoryName(fullSources[0])!;
        if (!ConversionPathValidator.TryValidateOutputDirectory(
                outputDirectory,
                fallbackDir,
                out var outDir,
                out var outError))
        {
            return ConversionResult.Fail(outError ?? "Invalid output directory.");
        }

        var effectiveTimeout = timeout ?? ConversionDefaults.DefaultTimeout;
        var maxBytes = maxInputBytes ?? ConversionDefaults.DefaultMaxInputBytes;

        foreach (var source in fullSources)
        {
            var len = new FileInfo(source).Length;
            if (len > maxBytes)
            {
                return ConversionResult.Fail(
                    $"File exceeds the {maxBytes} byte input limit: {Path.GetFileName(source)}");
            }
        }

        if (!_registry.CanConvertSources(fullSources, target))
        {
            var input = ExtensionNormalizer.Normalize(Path.GetExtension(fullSources[0]));
            var supported = string.Join(", ", _registry.GetOutputExtensions(input).Select(e => "." + e));
            return ConversionResult.Fail(
                supported.Length == 0
                    ? $"No conversions are available for .{input}."
                    : $"Cannot convert .{input} to .{target}. Supported: {supported}");
        }

        await using var snapshot = await ConversionSnapshot.CreateAsync(
                fullSources,
                expectedSha256,
                _hasher,
                maxBytes,
                cancellationToken)
            .ConfigureAwait(false);

        var snapPaths = snapshot.Files.Select(f => f.SnapshotPath).ToArray();
        var inputExt = ExtensionNormalizer.Normalize(Path.GetExtension(fullSources[0]));
        if (fullSources.Count > 1)
        {
            inputExt = ExtensionNormalizer.Normalize(Path.GetExtension(fullSources[0]));
        }

        if (!_registry.TryGetConverter(inputExt, target, out var converter) || converter is null)
        {
            // Multi image → pdf uses ImageMagickConverter with first image ext.
            if (fullSources.Count > 1 && target == "pdf"
                && _registry.TryGetConverter("png", "pdf", out converter)
                && converter is not null)
            {
                // ok
            }
            else
            {
                return ConversionResult.Fail($"No converter registered for .{inputExt} → .{target}.");
            }
        }

        var request = new ConversionRequest
        {
            SourcePaths = snapPaths,
            OriginalFileNames = fullSources.Select(Path.GetFileName).ToArray()!,
            TargetExtension = target,
            OutputDirectory = outDir,
            ImageQuality = imageQuality,
            KeepMetadata = keepMetadata,
            Timeout = effectiveTimeout,
            MaxInputBytes = maxBytes,
            Progress = progress
        };

        try
        {
            return await ConversionTimeout.RunAsync(
                    effectiveTimeout,
                    ct => converter.ConvertAsync(request, ct),
                    onTimeoutKill: () =>
                    {
                        if (converter is WordToPdfConverter)
                        {
                            // Word converter has its own timeout kill via exporter; nothing else.
                        }
                    },
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (TimeoutException ex)
        {
            return ConversionResult.Fail(ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ConversionResult.Fail($"Conversion failed: {ex.Message}");
        }
    }
}
