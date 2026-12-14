namespace SafeOpen.Core.Conversion;

public sealed class ConversionProgress
{
    public required string Message { get; init; }
    public int Current { get; init; }
    public int Total { get; init; }
    public double Fraction => Total <= 0 ? 0 : Math.Clamp((double)Current / Total, 0, 1);
}
