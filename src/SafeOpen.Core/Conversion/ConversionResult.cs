namespace SafeOpen.Core.Conversion;

public sealed class ConversionResult
{
    public required bool Success { get; init; }
    public IReadOnlyList<string> OutputPaths { get; init; } = Array.Empty<string>();
    public string? ErrorMessage { get; init; }
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    public static ConversionResult Ok(IReadOnlyList<string> outputs, params string[] notes) =>
        new()
        {
            Success = true,
            OutputPaths = outputs,
            Notes = notes
        };

    public static ConversionResult Ok(string output, params string[] notes) =>
        Ok(new[] { output }, notes);

    public static ConversionResult Fail(string error) =>
        new()
        {
            Success = false,
            ErrorMessage = error
        };
}
