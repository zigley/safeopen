using SafeOpen.App.Conversion;
using SafeOpen.App.Ui;
using SafeOpen.Core.Conversion;
using SafeOpen.Core.Extensions;

namespace SafeOpen.App.Cli;

/// <summary>
/// CLI: SafeOpen.exe --convert &lt;file&gt; [--convert &lt;file2&gt;...] --to &lt;ext&gt; [--out &lt;dir&gt;] [--keep-metadata]
/// When --to is omitted, shows a format picker dialog.
/// </summary>
internal static class ConvertCli
{
    public static async Task<int> RunAsync(ConvertOptions options, CancellationToken cancellationToken = default)
    {
        var pipeline = new ConversionPipeline();
        var keepMetadata = options.KeepMetadata;
        var target = options.TargetExtension;

        if (string.IsNullOrWhiteSpace(target))
        {
            var inputExt = ExtensionNormalizer.Normalize(Path.GetExtension(options.SourcePaths[0]));
            var outputs = options.SourcePaths.Count > 1
                ? (IReadOnlyList<string>)["pdf"]
                : pipeline.Registry.GetOutputExtensions(inputExt);

            if (outputs.Count == 0)
            {
                Console.Error.WriteLine($"No conversions are available for .{inputExt}.");
                return 2;
            }

            ApplicationConfiguration.Initialize();
            var (picked, keep, ok) = ConvertDialog.Prompt(owner: null, outputs);
            if (!ok || string.IsNullOrWhiteSpace(picked))
            {
                Console.WriteLine("Convert canceled.");
                return 4;
            }

            target = picked;
            keepMetadata = keep;
        }

        var progress = new Progress<ConversionProgress>(p =>
        {
            var pct = p.Total <= 0 ? 0 : (int)(p.Fraction * 100);
            Console.WriteLine($"[{pct,3}%] {p.Message}");
        });

        var result = await pipeline.ConvertAsync(
                options.SourcePaths,
                target!,
                options.OutputDirectory,
                keepMetadata,
                options.ImageQuality,
                owner: null,
                promptForSubscription: true,
                progress,
                cancellationToken)
            .ConfigureAwait(false);

        if (!result.Success)
        {
            Console.Error.WriteLine(result.ErrorMessage ?? "Conversion failed.");
            return result.ExitCode == 0 ? 1 : result.ExitCode;
        }

        foreach (var path in result.OutputPaths)
        {
            Console.WriteLine($"Wrote: {path}");
        }

        foreach (var note in result.Notes)
        {
            Console.WriteLine($"Note:  {note}");
        }

        return 0;
    }

    internal sealed class ConvertOptions
    {
        public List<string> SourcePaths { get; } = [];
        public string? TargetExtension { get; set; }
        public string? OutputDirectory { get; set; }
        public bool KeepMetadata { get; set; }
        public int ImageQuality { get; set; } = ConversionDefaults.DefaultImageQuality;
    }
}
